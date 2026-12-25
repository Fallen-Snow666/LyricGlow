using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace QQMusicLyricGlow;

internal sealed class Player
{
    private Manager? manager;
    private Session? session;
    private DateTimeOffset updated;
    private double position, speed;
    private long sample;
    private string selectedSource="";
    public Track? Song { get; private set; }
    public string SourceAppId { get; private set; }="";
    public PlayerProfile Profile => PlatformCatalog.Detect(SourceAppId);
    public bool Running => speed > 0;
    public double Position => Math.Clamp(position + speed*(Environment.TickCount64-sample)/1000.0,
        0, Song is {Length:>0} song ? song.Length : double.MaxValue);

    public async Task Poll()
    {
        try
        {
            manager ??= await Manager.RequestAsync();
            // Follow any player that publishes a Windows media session. The playing
            // session wins; ties keep the current app so two players do not flap.
            var candidates=new List<(Session session,GlobalSystemMediaTransportControlsSessionPlaybackInfo info,string id)>();
            foreach(var item in manager.GetSessions())
            {
                try { candidates.Add((item,item.GetPlaybackInfo(),item.SourceAppUserModelId??"")); }
                catch { }
            }
            Session? next=null;
            GlobalSystemMediaTransportControlsSessionPlaybackInfo? info=null;
            Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties? props=null;
            foreach(var candidate in candidates
                .OrderByDescending(x=>x.info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                .ThenByDescending(x=>x.id==selectedSource))
            {
                try
                {
                    var media=await candidate.session.TryGetMediaPropertiesAsync();
                    if(string.IsNullOrWhiteSpace(media.Title)) continue;
                    next=candidate.session; info=candidate.info; props=media; break;
                }
                catch { }
            }
            if (next == null || info == null || props == null) { Reset(); return; }
            var timeline = next.GetTimelineProperties();
            var title = props.Title.Trim();
            var track = new Track(title,props.Artist.Trim(),Math.Round(timeline.EndTime.TotalSeconds,3),props.AlbumTitle?.Trim()??"",next.SourceAppUserModelId??"");
            double rate = info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? info.PlaybackRate ?? 1 : 0;
            var stamp = timeline.LastUpdatedTime;
            double pos = timeline.Position.TotalSeconds;
            if (track!=Song || rate!=speed || stamp!=updated || Math.Abs(pos-lastReported)>.05)
            {
                double age = (DateTimeOffset.UtcNow-stamp).TotalSeconds;
                // QQ Music may publish only a single anchor between seeks.
                if (rate>0 && age>0 && age<track.Length && pos+age*rate<=track.Length
                    && !(Song == track && speed==0 && stamp==updated)) pos += age*rate;
                sample = Environment.TickCount64;
                lastReported = timeline.Position.TotalSeconds;
                updated = stamp;
                position = pos;
                speed = rate;
            }
            Song = track;
            session = next;
            SourceAppId = track.Source;
            selectedSource = track.Source;
        }
        catch { Reset(); manager = null; }
    }
    private double lastReported;
    private void Reset() { Song = null; session = null; SourceAppId = selectedSource = ""; position = speed = 0; }

    public async Task Toggle()
    {
        try { if (session!=null) await session.TryTogglePlayPauseAsync(); }
        catch { Reset(); }
    }
}
