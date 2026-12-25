using System.Net.Http;
using System.Threading;

namespace QQMusicLyricGlow;

// NetEase is both a playback source and a lyrics service. When NetEase is the running
// player its own YRC/LRC is the baseline; the same endpoint is also used by WordSync
// when another provider lacks word timing or translations.
internal static class NeteaseLyrics
{
    internal static async Task<Line[]> Search(Track track,CancellationToken token,Action<double>? duration=null)
    {
        WordSync.Candidate[] choices;
        try { choices=await WordSync.Search(track,token,allowUnknownDuration:true).ConfigureAwait(false); }
        catch(Exception ex) when(!token.IsCancellationRequested &&
            ex is HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        { return []; }
        Line[] plain=[];
        foreach(var choice in choices.Take(3))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var tracks=await WordSync.Download(choice.Id,token).ConfigureAwait(false);
                if(tracks.Words.Length>0)
                {
                    if(choice.DurationMs>0) duration?.Invoke(choice.DurationMs/1000d);
                    return tracks.Words;
                }
                if(plain.Length==0)
                {
                    plain=tracks.Text;
                    if(plain.Length>0 && choice.DurationMs>0) duration?.Invoke(choice.DurationMs/1000d);
                }
            }
            catch(Exception ex) when(!token.IsCancellationRequested &&
                ex is HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
            { }
        }
        return plain;
    }
}
