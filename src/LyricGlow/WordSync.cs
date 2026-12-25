using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace QQMusicLyricGlow;

// Take timing only from a closely matched recording. Keep the original QQ display text.
internal static class WordSync
{
    internal readonly record struct Candidate(long Id, double Distance, bool SameAlbum, int DurationMs=0);
    private static readonly HttpClient Client = new() { MaxResponseContentBufferSize = 2_000_000 };
    private static string Key(string text) => Regex.Replace(
        WebUtility.HtmlDecode(text).Normalize(NormalizationForm.FormKC),@"[^\p{L}\p{M}\p{Nd}]","").ToLowerInvariant();
    private static string[] People(IEnumerable<string> artists) => artists
        .SelectMany(s=>Regex.Split(s,@"\s*/\s*|[、,，;；]")).Select(Key).Where(s=>s.Length!=0)
        .Distinct().OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    private static string Versions(string title) => string.Join("|",
        Regex.Matches(title.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),
        @"\blive\b|现场|翻唱|伴奏|纯音乐|remix|混音|加速|慢速|降调|升调|dj|demo|cover|acoustic|instrumental|remaster")
        .Select(m=>m.Value).OrderBy(s=>s,StringComparer.Ordinal));

    internal static Candidate? Match(Track track,long id,string title,string[] artists,string album,int durationMs,
        bool allowUnknownDuration=false)
    {
        if(id<=0 || (track.Length<=0 && !allowUnknownDuration) || track.Artist.Length==0 ||
           Key(title).Length==0 || Key(title)!=Key(track.Title)) return null;
        double diff=Math.Abs(durationMs-track.Length*1000);
        // Some players (notably NetEase's Windows client) publish no timeline at all.
        // For finding that player's own lyrics, artist/title/version still have to match;
        // only the duration comparison is skipped. Word timing transfer remains strict.
        if((track.Length>0 && diff>1000) || Versions(track.Title)!=Versions(title)) return null;
        var expected=People([track.Artist]);
        if(expected.Length==0 || !expected.SequenceEqual(People(artists))) return null;
        if(track.Album.Length>0 && album.Length>0 && Versions(track.Album)!=Versions(album)) return null;
        bool same=track.Album.Length>0 && Key(track.Album)==Key(album);
        return new Candidate(id,track.Length>0?diff:500,same,durationMs);
    }

    internal static async Task<Candidate[]> Search(Track track,CancellationToken token,bool allowUnknownDuration=false)
    {
        var query=Uri.EscapeDataString(track.Title+" "+Regex.Replace(track.Artist,@"\s*/\s*"," "));
        var raw=await Client.GetStringAsync("https://music.163.com/api/search/get?s="+query+"&type=1&limit=20",token).ConfigureAwait(false);
        using var doc=JsonDocument.Parse(raw);
        var candidates=new List<Candidate>();
        if(!doc.RootElement.TryGetProperty("result",out var result) ||
           !result.TryGetProperty("songs",out var items) || items.ValueKind!=JsonValueKind.Array) return [];
        foreach(var item in items.EnumerateArray())
        {
            if(!item.TryGetProperty("duration",out var duration) || !duration.TryGetInt32(out int ms) ||
               !item.TryGetProperty("id",out var id) || !id.TryGetInt64(out long number) ||
               !item.TryGetProperty("name",out var name) || !item.TryGetProperty("artists",out var artistList)) continue;
            var singers=artistList.EnumerateArray().Select(x=>x.GetProperty("name").GetString()??"").ToArray();
            string album=item.TryGetProperty("album",out var a) && a.TryGetProperty("name",out var label)? label.GetString()??"" : "";
            if(Match(track,number,name.GetString()??"",singers,album,ms,allowUnknownDuration) is Candidate candidate)
                candidates.Add(candidate);
        }
        return candidates.OrderBy(c=>c.Distance>100).ThenByDescending(c=>c.SameAlbum)
            .ThenBy(c=>c.Distance).DistinctBy(c=>c.Id).Take(2).ToArray();
    }

    internal sealed record Tracks(Line[] Words,Line[] Text);
    internal static Tracks ReadTracks(JsonElement response)
    {
        Line[] Field(string name)
        {
            if(!response.TryGetProperty(name,out var field) || field.ValueKind!=JsonValueKind.Object ||
               !field.TryGetProperty("lyric",out var lyric) || lyric.ValueKind!=JsonValueKind.String) return [];
            return Lyrics.Parse(WebUtility.HtmlDecode(lyric.GetString()??""));
        }
        var timed=Field("yrc").Where(l=>l.Exact).ToArray();
        return new(Bilingual.Attach(timed,Field("ytlrc")), Bilingual.Attach(Field("lrc"),Field("tlyric")));
    }

    internal static async Task<Tracks> Download(long id,CancellationToken token)
    {
        var uri=$"https://music.163.com/api/song/lyric/v1?id={id}&lv=-1&kv=-1&tv=-1&yv=-1&rv=-1&ytv=-1&yrv=-1&cp=false";
        using var doc=JsonDocument.Parse(await Client.GetStringAsync(uri,token).ConfigureAwait(false));
        return ReadTracks(doc.RootElement);
    }

    internal static async Task<Line[]> Improve(Track song,Line[] baseline,CancellationToken token,
        Func<Track,CancellationToken,Task<Candidate[]>>? search=null,
        Func<long,CancellationToken,Task<Tracks>>? download=null)
    {
        token.ThrowIfCancellationRequested();
        if(song.Length<=0 || string.IsNullOrWhiteSpace(song.Artist) || baseline.Length<3) return baseline;
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(6));
        var best=baseline;
        try
        {
            var choices=await (search??((track,token)=>Search(track,token)))(song,budget.Token).ConfigureAwait(false);
            foreach(var choice in choices)
            {
                budget.Token.ThrowIfCancellationRequested();
                try
                {
                    var tracks=await (download??Download)(choice.Id,budget.Token).ConfigureAwait(false);
                    var merged=Merge(baseline,tracks.Words,song.Length);
                    if(merged.Count(l=>l.Exact)>best.Count(l=>l.Exact)) best=Bilingual.Copy(merged,best);
                    best=Bilingual.Copy(Bilingual.Copy(best,tracks.Text),tracks.Words);
                    if(best!=baseline && choice.SameAlbum && choice.Distance<=100 && !best.Any(Bilingual.Missing)) break;
                }
                catch(Exception e) when(e is JsonException or HttpRequestException or InvalidOperationException or FormatException) { }
            }
        }
        catch(Exception e) when(e is OperationCanceledException or JsonException or HttpRequestException or
            InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException) { }
        token.ThrowIfCancellationRequested();
        return best;
    }

    // Preserve spacing and punctuation; unmatched separators occupy no singing time.
    private static Line? Transfer(Line target,Line source)
    {
        var timed=source.Timings!.Where(c=>Key(c.Glyph).Length>0).ToArray();
        if(timed.Length==0 || timed.Any(c=>c.End<=c.Start)) return null;
        var cues=new List<Cue>();
        int i=0;
        foreach(var glyph in Timing.Elements(target.Text))
        {
            string key=Key(glyph);
            if(key.Length==0)
            {
                double t=i>0?timed[i-1].End:timed[0].Start;
                cues.Add(new(glyph,t,t));
            }
            else
            {
                if(i>=timed.Length || key!=Key(timed[i].Glyph)) return null;
                cues.Add(timed[i++] with {Glyph=glyph});
            }
        }
        if(i!=timed.Length) return null;
        return target with {At=timed[0].Start,Timings=cues.ToArray()};
    }

    internal static Line[] Merge(Line[] original,Line[] words,double duration)
    {
        if(words.Length<3 || original.Length<3 || words.Length>4096 || original.Length>4096) return original;
        var byText=original.Select((line,i)=>(i,key:Key(line.Text))).Where(pair=>pair.key.Length>0)
            .ToLookup(pair=>pair.key,pair=>pair.i);
        var pairs=new List<(int index,Line source)>();
        int last=-1;
        foreach(var row in words)
        {
            if(!row.Exact || row.At<0 || row.At>=duration) continue;
            int index=byText[Key(row.Text)].Where(i=>i>last && Math.Abs(original[i].At-row.At)<=1.2)
                .OrderBy(i=>Math.Abs(original[i].At-row.At)).FirstOrDefault(-1);
            if(index<0) continue;
            last=index;
            pairs.Add((index,row));
        }
        // A repeated chorus alone is insufficient. Require agreement across the recording.
        if(pairs.Count<3 || pairs.Count<.65*words.Length ||
           pairs[^1].source.At-pairs[0].source.At<duration*.30 ||
           pairs.Count(pair=>Math.Abs(original[pair.index].At-pair.source.At)<=.55)<pairs.Count*.70)
            return original;
        var result=(Line[])original.Clone();
        int changed=0;
        foreach(var (i,source) in pairs)
        {
            if(original[i].Exact || (i>0 && source.At<=original[i-1].At)) continue;
            double limit=i+1<original.Length?original[i+1].At:duration;
            var timed=Transfer(original[i],source);
            if(timed==null || timed.At>=limit || timed.Timings![^1].End>limit+.35) continue;
            if(i>0 && result[i-1].Exact && result[i-1].Timings![^1].End>timed.At+.35) continue;
            result[i]=timed;
            changed++;
        }
        return changed>0?result:original;
    }
}
