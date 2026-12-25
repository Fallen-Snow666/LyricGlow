using System.Text.Json;
using System.Threading;

namespace QQMusicLyricGlow;

// LRCLIB is provider-neutral and works for players whose own service does not expose
// public word-synced lyrics (for example Apple Music / Spotify). Its LRC is line-level;
// LyricsHub can borrow verified word timing from another source when enabled.
internal static class LrclibSource
{
    internal static async Task<Line[]> Search(Track track,CancellationToken token)
    {
        string url="https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(track.Title)+
            "&artist_name="+Uri.EscapeDataString(track.Artist);
        string body=await SourceHttp.GetStringAsync(url,token,
            userAgent:"LyricGlow/1.0 (Windows desktop lyrics)").ConfigureAwait(false);
        using var doc=JsonDocument.Parse(body);
        if(doc.RootElement.ValueKind!=JsonValueKind.Array) return [];
        var matches=new List<(int Id,int Distance,bool SameAlbum,string? Synced)>();
        foreach(var item in doc.RootElement.EnumerateArray())
        {
            if(item.ValueKind!=JsonValueKind.Object) continue;
            if(!item.TryGetProperty("id",out var idValue) || !idValue.TryGetInt32(out int id)) continue;
            string title=Text(item,"trackName"), artist=Text(item,"artistName"), album=Text(item,"albumName");
            if(!item.TryGetProperty("duration",out var duration) || duration.ValueKind!=JsonValueKind.Number ||
               !duration.TryGetDouble(out double seconds) || seconds<=0) continue;
            string? synced=item.TryGetProperty("syncedLyrics",out var s) && s.ValueKind==JsonValueKind.String ? s.GetString() : null;
            if(string.IsNullOrWhiteSpace(synced)) continue;
            if(WordSync.Match(track,id,title,[artist],album,(int)Math.Round(seconds*1000),allowUnknownDuration:true) is WordSync.Candidate c)
                matches.Add((id,(int)Math.Min(int.MaxValue,c.Distance),c.SameAlbum,synced));
        }
        foreach(var match in matches.OrderBy(x=>x.Distance>100).ThenByDescending(x=>x.SameAlbum)
            .ThenBy(x=>x.Distance).Take(1))
        {
            token.ThrowIfCancellationRequested();
            Line[] lines=Lyrics.Parse(match.Synced!);
            if(lines.Length>0) return lines;
        }
        return [];
    }

    private static string Text(JsonElement item,string name) =>
        item.TryGetProperty(name,out var value) && value.ValueKind==JsonValueKind.String ? value.GetString()!.Trim() : "";
}
