using System.Text.Json;
using System.Threading;

namespace QQMusicLyricGlow;

// Soda Music (汽水音乐) publishes plaintext QRC-style KRC rows. Its detail document
// is parsed through the same KRC adapter as encrypted Kugou lyrics.
internal static class SodaLyrics
{
    private const string Web="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

    internal static async Task<Line[]> Search(Track track,CancellationToken token)
    {
        string query=Uri.EscapeDataString(track.Title+" "+track.Artist);
        string body=await SourceHttp.GetStringAsync(
            "https://api-vehicle.volcengine.com/v2/search/type?keyword="+query+
            "&search_source=qishui&search_type=music&limit=20",token,accept:"application/json").ConfigureAwait(false);
        using var doc=JsonDocument.Parse(body);
        if(!doc.RootElement.TryGetProperty("data",out var data) ||
           !data.TryGetProperty("list",out var items) || items.ValueKind!=JsonValueKind.Array ||
           !doc.RootElement.TryGetProperty("errno",out var errno) || errno.GetInt32()!=0) return [];
        var matches=new List<(string Id,int Distance,bool SameAlbum)>();
        int serial=0;
        foreach(var item in items.EnumerateArray())
        {
            string id=Text(item,"item_id"), title=Text(item,"title");
            string artist=item.TryGetProperty("author_info",out var author) ? Text(author,"name") : "";
            string album=Text(item,"collection_name");
            int seconds=Int(item,"duration");
            if(id.Length==0 || title.Length==0) continue;
            if(WordSync.Match(track,++serial,title,[artist],album,seconds*1000,allowUnknownDuration:true) is WordSync.Candidate c)
                matches.Add((id,(int)Math.Min(int.MaxValue,c.Distance),c.SameAlbum));
        }
        foreach(var match in matches.OrderBy(x=>x.Distance>100).ThenByDescending(x=>x.SameAlbum)
            .ThenBy(x=>x.Distance).DistinctBy(x=>x.Id).Take(2))
        {
            token.ThrowIfCancellationRequested();
            string detail=await SourceHttp.GetStringAsync(
                "https://beta-luna.douyin.com/luna/h5/seo_track?track_id="+Uri.EscapeDataString(match.Id)+"&device_platform=web",
                token,accept:"application/json",userAgent:Web).ConfigureAwait(false);
            using var document=JsonDocument.Parse(detail);
            JsonElement root=document.RootElement,lyric;
            if(!root.TryGetProperty("lyric",out lyric) || lyric.ValueKind!=JsonValueKind.Object)
            {
                if(!root.TryGetProperty("seo_track",out var seo) || !seo.TryGetProperty("lyric",out lyric)) continue;
            }
            if(lyric.ValueKind!=JsonValueKind.Object || !lyric.TryGetProperty("content",out var content) ||
               content.ValueKind!=JsonValueKind.String) continue;
            string raw=content.GetString()!.Trim();
            if(raw.Length==0) continue;
            Line[] lines=Lyrics.Parse(raw);
            if(lines.Length==0) continue;
            var translations=new List<Line>();
            if(lyric.TryGetProperty("translations",out var trans) && trans.ValueKind==JsonValueKind.Object &&
               trans.TryGetProperty("cn",out var cn) && cn.ValueKind==JsonValueKind.String)
                translations.AddRange(Lyrics.Parse(cn.GetString() ?? ""));
            if(lyric.TryGetProperty("lang_translations",out var langs) && langs.ValueKind==JsonValueKind.Object)
                foreach(var pair in langs.EnumerateObject())
                    if(pair.Name.StartsWith("zh",StringComparison.OrdinalIgnoreCase) && pair.Value.ValueKind==JsonValueKind.Object &&
                       pair.Value.TryGetProperty("content",out var translated) && translated.ValueKind==JsonValueKind.String)
                        translations.AddRange(Lyrics.Parse(translated.GetString() ?? ""));
            return translations.Count>0 ? Bilingual.Attach(lines,translations.ToArray()) : lines;
        }
        return [];
    }

    private static string Text(JsonElement item,string name) =>
        item.ValueKind==JsonValueKind.Object && item.TryGetProperty(name,out var value) &&
        value.ValueKind==JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static int Int(JsonElement item,string name)
    {
        if(!item.TryGetProperty(name,out var value)) return 0;
        if(value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out int number)) return number;
        return value.ValueKind==JsonValueKind.String && int.TryParse(value.GetString(),out number) ? number : 0;
    }
}
