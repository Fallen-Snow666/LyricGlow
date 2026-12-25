namespace QQMusicLyricGlow;

// The folder feature is deliberately limited to exact, user-visible filenames. It
// never follows a path supplied by a media session. Format is detected by content,
// so encrypted QRC/KRC files and plaintext variants can share one directory.
internal static class LocalLyrics
{
    private static readonly string[] Extensions=[".qrc",".qrc.xml",".qrc.txt",".krc",".yrc",".lrc"];

    internal static Line[] FromFolder(string directory,Track track)
    {
        if(string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(track.Artist)) return [];
        string artist=track.Artist.Replace(" / ","、");
        Line[] fallback=[];
        foreach(string name in new[]{artist+" - "+track.Title,track.Title+" - "+artist})
        {
            if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0) continue;
            foreach(string extension in Extensions)
            {
                string path=Path.Combine(directory,name+extension);
                if(!File.Exists(path)) continue;
                try
                {
                    Line[] lines=Lyrics.Load(path);
                    if(lines.Length==0) continue;
                    Line last=lines[^1];
                    double end=last.Timings is {Length:>0} cues ? cues[^1].End : last.At;
                    if(track.Length>0 && end>track.Length+1) continue;
                    if(lines.Any(l=>l.Exact)) return lines;
                    if(fallback.Length==0) fallback=lines;
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or FormatException) { }
            }
        }
        return fallback;
    }
}
