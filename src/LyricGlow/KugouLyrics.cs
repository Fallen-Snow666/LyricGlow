using System.Globalization;
using System.Text.Json;
using System.Threading;

namespace QQMusicLyricGlow;

// Kugou's public lyrics flow: song search -> audio hash -> lyrics candidate ->
// encrypted KRC. Lyricify.Lyrics.Helper decrypts (XOR + Inflate) and parses it.
internal static class KugouLyrics
{
    private const string Mobile="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

    private sealed record Song(string Hash,string Title,string Artist,string Album,int DurationMs,double Distance,bool SameAlbum);

    internal static async Task<Line[]> Search(Track track,CancellationToken token)
    {
        string query=Uri.EscapeDataString((track.Title+" "+track.Artist).Trim());
        // The mobile CDN serves its public search API over HTTP; HTTPS presents a
        // certificate for a different host. Only public catalog metadata is read.
        string body=await SourceHttp.GetStringAsync(
            "http://mobilecdn.kugou.com/api/v3/search/song?format=json&keyword="+query+"&page=1&pagesize=20&showtype=1",
            token,"https://www.kugou.com/",Mobile).ConfigureAwait(false);
        using var songs=JsonDocument.Parse(body);
        if(!songs.RootElement.TryGetProperty("data",out var data) ||
           !data.TryGetProperty("info",out var info) || info.ValueKind!=JsonValueKind.Array) return [];
        var matches=new List<Song>();
        int serial=0;
        foreach(var item in info.EnumerateArray())
        {
            Add(item);
            if(item.TryGetProperty("group",out var group) && group.ValueKind==JsonValueKind.Array)
                foreach(var variant in group.EnumerateArray()) Add(variant);
        }
        void Add(JsonElement item)
        {
            string hash=Text(item,"hash"), title=Text(item,"songname"), artist=Text(item,"singername");
            if(hash.Length==0 || title.Length==0) return;
            int seconds=Int(item,"duration");
            string album=Text(item,"album_name");
            if(WordSync.Match(track,++serial,title,[artist],album,seconds*1000,allowUnknownDuration:true) is WordSync.Candidate c)
                matches.Add(new(hash,title,artist,album,seconds*1000,c.Distance,c.SameAlbum));
        }
        foreach(var song in matches.OrderBy(x=>x.Distance>100).ThenByDescending(x=>x.SameAlbum)
            .ThenBy(x=>x.Distance).DistinctBy(x=>x.Hash).Take(3))
        {
            token.ThrowIfCancellationRequested();
            var lines=await FromHash(track,song.Hash,token).ConfigureAwait(false);
            if(lines.Length>0) return lines;
        }
        return [];
    }

    private static async Task<Line[]> FromHash(Track track,string hash,CancellationToken token)
    {
        string keyword=Uri.EscapeDataString((track.Title+" "+track.Artist).Trim());
        string duration=((int)Math.Round(track.Length*1000)).ToString(CultureInfo.InvariantCulture);
        string body=await SourceHttp.GetStringAsync(
            "https://lyrics.kugou.com/search?ver=1&man=yes&client=pc&keyword="+keyword+"&hash="+
            Uri.EscapeDataString(hash)+"&duration="+duration,token,"https://www.kugou.com/",Mobile).ConfigureAwait(false);
        using var doc=JsonDocument.Parse(body);
        if(!doc.RootElement.TryGetProperty("candidates",out var candidates) || candidates.ValueKind!=JsonValueKind.Array) return [];
        var choices=new List<(long Id,string Key,int Distance)>();
        int serial=0;
        foreach(var item in candidates.EnumerateArray())
        {
            string id=Text(item,"id"), key=Text(item,"accesskey"), title=Text(item,"song"), artist=Text(item,"singer");
            int ms=Int(item,"duration");
            if(id.Length==0 || key.Length==0 || !long.TryParse(id,out long number)) continue;
            if(WordSync.Match(track,++serial,title,[artist],"",ms,allowUnknownDuration:true) is WordSync.Candidate c)
                choices.Add((number,key,(int)Math.Min(int.MaxValue,c.Distance)));
        }
        foreach(var choice in choices.OrderBy(x=>x.Distance).Take(2))
        {
            token.ThrowIfCancellationRequested();
            string payload=await SourceHttp.GetStringAsync(
                "https://lyrics.kugou.com/download?ver=1&client=pc&id="+choice.Id+
                "&accesskey="+Uri.EscapeDataString(choice.Key)+"&fmt=krc&charset=utf8",
                token,"https://www.kugou.com/",Mobile).ConfigureAwait(false);
            using var download=JsonDocument.Parse(payload);
            if(!download.RootElement.TryGetProperty("content",out var content) || content.ValueKind!=JsonValueKind.String) continue;
            string? encrypted=content.GetString();
            if(string.IsNullOrWhiteSpace(encrypted)) continue;
            try
            {
                string? plain=Lyricify.Lyrics.Decrypter.Krc.Decrypter.DecryptLyrics(encrypted);
                if(string.IsNullOrWhiteSpace(plain) || plain.Contains('\0')) continue;
                Line[] lines=LyricifyCodec.ParseKrc(plain.Trim('\uFEFF'));
                if(lines.Any(l=>l.Exact)) return lines;
            }
            catch(Exception) { }
        }
        return [];
    }

    private static string Text(JsonElement item,string name) =>
        item.TryGetProperty(name,out var value) && value.ValueKind==JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static int Int(JsonElement item,string name)
    {
        if(!item.TryGetProperty(name,out var value)) return 0;
        if(value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out int number)) return number;
        return value.ValueKind==JsonValueKind.String && int.TryParse(value.GetString(),out number) ? number : 0;
    }
}
