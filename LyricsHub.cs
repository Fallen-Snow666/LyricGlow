using System.Net.Http;
using System.Text.Json;
using System.Threading;

namespace QQMusicLyricGlow;

internal sealed record LyricsAnswer(Line[] Lines,LyricsPlatform Source,bool Supplemented=false,double Duration=0);

internal delegate Task<Line[]> LyricsFetcher(LyricsPlatform platform,Track track,CancellationToken token,
    Action<Line[]>? early,bool crossPlatform);

// Chooses a provider from the running player, then lets other services add missing
// word timing or translations without replacing the preferred provider's lines.
internal static class LyricsHub
{
    internal static async Task<LyricsAnswer> Search(Track track,CancellationToken token,
        Action<LyricsAnswer>? first=null,bool crossPlatform=true,LyricsPlatform selected=LyricsPlatform.Auto,
        LyricsFetcher? fetch=null)
    {
        token.ThrowIfCancellationRequested();
        LyricsPlatform[] order=PlatformCatalog.Order(track.Profile.Kind,PlatformCatalog.Normalize(selected));
        Line[] baseline=[];
        LyricsPlatform source=LyricsPlatform.Auto;
        bool supplemented=false;
        double baselineDuration=0;

        for(int index=0;index<order.Length;index++)
        {
            token.ThrowIfCancellationRequested();
            if(baseline.Length>0 && (!crossPlatform ||
                (baseline.Any(l=>l.Exact) && !baseline.Any(Bilingual.Missing)))) break;
            LyricsPlatform platform=order[index];
            Line[]? preview=null;
            void Early(Line[] value)
            {
                if(value.Length==0) return;
                preview=value;
                if(baseline.Length==0) first?.Invoke(new(value,platform));
            }

            Line[] lines=[];
            double durationHint=0;
            using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
            budget.CancelAfter(TimeSpan.FromSeconds(platform==LyricsPlatform.QQMusic && index==0 ? 15 : 8));
            try
            {
                bool ownEnhancement=crossPlatform && index==0 && baseline.Length==0;
                if(fetch!=null) lines=await fetch(platform,track,budget.Token,Early,ownEnhancement);
                else
                {
                    var fetched=await Fetch(platform,track,budget.Token,Early,ownEnhancement);
                    lines=fetched.Lines;
                    durationHint=fetched.Duration;
                }
            }
            catch(OperationCanceledException) when(!token.IsCancellationRequested) { lines=preview??[]; }
            catch(Exception ex) when(IsRecoverable(ex)) { lines=preview??[]; }
            token.ThrowIfCancellationRequested();
            if(lines.Length==0) lines=preview??[];
            if(lines.Length==0) continue;

            if(baseline.Length==0)
            {
                baseline=lines;
                source=platform;
                baselineDuration=durationHint;
                if(preview==null) first?.Invoke(new(baseline,source,false,baselineDuration));
                continue;
            }

            if(baselineDuration<=0 && durationHint>0) baselineDuration=durationHint;
            bool changed=false;
            if(!baseline.Any(l=>l.Exact))
            {
                Line[] words=lines.Where(l=>l.Exact).ToArray();
                if(words.Length>0)
                {
                    Line[] merged=WordSync.Merge(baseline,words,track.Length);
                    if(merged.Any(l=>l.Exact))
                    {
                        baseline=merged;
                        changed=true;
                        supplemented=true;
                    }
                }
            }
            Line[] translated=Bilingual.Copy(baseline,lines);
            if(!ReferenceEquals(translated,baseline))
            {
                baseline=translated;
                changed=true;
            }
            if(changed) first?.Invoke(new(baseline,source,supplemented,baselineDuration));
        }
        return baseline.Length==0 ? new([],LyricsPlatform.Auto) : new(baseline,source,supplemented,baselineDuration);
    }

    private static async Task<(Line[] Lines,double Duration)> Fetch(LyricsPlatform platform,Track track,CancellationToken token,
        Action<Line[]>? early,bool crossPlatform)
    {
        double duration=0;
        Line[] lines=platform switch
        {
            LyricsPlatform.QQMusic => await Lyrics.Search(track,token,early,crossPlatform),
            LyricsPlatform.NetEase => await NeteaseLyrics.Search(track,token,d=>duration=d),
            LyricsPlatform.Kugou => await KugouLyrics.Search(track,token),
            LyricsPlatform.SodaMusic => await SodaLyrics.Search(track,token),
            LyricsPlatform.Lrclib => await LrclibSource.Search(track,token),
            _ => []
        };
        return (lines,duration);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is HttpRequestException or JsonException or InvalidOperationException or FormatException or
            ArgumentException or KeyNotFoundException or IOException;
}
