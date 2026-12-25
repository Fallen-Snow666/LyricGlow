using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace QQMusicLyricGlow;

internal record Track(string Title, string Artist, double Length, string Album="", string Source="")
{
    public string Label => string.IsNullOrEmpty(Artist) ? Title : Title + "  /  " + Artist;
    public PlayerProfile Profile => PlatformCatalog.Detect(Source);
}



internal static class Lyrics
{
    private static readonly Regex Stamp = new(@"\[(\d{1,4}):([0-5]?\d)(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
    public static Line[] Parse(string raw)
    {
        raw=QqLyrics.Unwrap(raw);
        if(QqLyrics.TryDecrypt(raw,out string decrypted)) raw=QqLyrics.Unwrap(decrypted);
        if(LyricifyCodec.TryDecryptKrc(raw,out string krc)) raw=krc;
        if(LyricifyCodec.LooksLikeKrc(raw))
        {
            try { return LyricifyCodec.ParseKrc(raw); }
            catch(Exception) { return []; }
        }
        var offset = Regex.Match(raw, @"(?i)\[offset:\s*([+-]?\d+)\]");
        int.TryParse(offset.Groups[1].Value, out int ms);
        var lines = new List<Line>();
        foreach (var row in raw.Split(new[]{'\r','\n'}, StringSplitOptions.RemoveEmptyEntries))
        {
            if(row.Length>8192) continue;
            var timed=Timing.ParseRow(row,ms/1000d);
            if (timed!=null) { lines.Add(timed); continue; }
            var stamps = Stamp.Matches(row);
            if (stamps.Count == 0) continue;
            var words=Stamp.Replace(row,"").Trim();
            var text = Regex.Replace(words,@"<\d+:\d+(?:\.\d+)?>","").Trim();
            if (text.Length == 0 || text.Length > 1024 || text == "//") continue;
            foreach (Match match in stamps)
            {
                var g = match.Groups;
                double time = int.Parse(g[1].Value)*60 + int.Parse(g[2].Value) +
                    (int.Parse(g[3].Value.PadRight(3,'0')) - (double)ms) / 1000;
                lines.Add(Timing.ParseEnhanced(words,time,ms/1000d) ?? new(time,text));
            }
        }
        return lines.OrderBy(l => l.At).ThenByDescending(l=>l.Exact).GroupBy(l=>l.At).Select(Bilingual.Combine).ToArray();
    }

    public static Line[] Load(string path)
    {
        if (new FileInfo(path).Length > 2_000_000) throw new InvalidDataException("歌词文件超过 2 MB");
        string raw;
        try { raw = File.ReadAllText(path,new UTF8Encoding(false,true)); }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            raw = File.ReadAllText(path, Encoding.GetEncoding(936));
        }
        if(raw.Contains('\0')) throw new InvalidDataException("无法读取二进制歌词，请选择明文 QRC、LRC 或 YRC。");
        var lines = Parse(raw);
        if (lines.Length == 0) throw new InvalidDataException("没有识别到时间轴，请选择文本 LRC、YRC 或明文 QRC 文件");
        return lines;
    }

    public static int Find(Line[] lines, double time)
    {
        int lo = 0, hi = lines.Length;
        while (lo < hi)
        {
            int mid = lo + (hi-lo)/2;
            if (lines[mid].At <= time) lo = mid+1;
            else hi = mid;
        }
        return lo-1;
    }

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(9), MaxResponseContentBufferSize = 2_000_000 };
    static Lyrics()
    {
        Http.DefaultRequestHeaders.Referrer = new Uri("https://y.qq.com/");
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("LyricGlow/1.0");
    }

    private static string Norm(string text) => Regex.Replace(WebUtility.HtmlDecode(text.Normalize(NormalizationForm.FormKC)),@"[\s·\-_/&、,，]","").ToLowerInvariant();

    private static readonly HttpClient Words = new() { Timeout=TimeSpan.FromSeconds(3), MaxResponseContentBufferSize=2_000_000 };
    internal static async Task<Line[]> GetWords(string mid,CancellationToken token)
    {
        try
        {
            var raw=await Words.GetStringAsync("https://raw.githubusercontent.com/amll-dev/amll-ttml-db/main/qq-lyrics/"+mid+".yrc",token);
            var lines=Parse(raw);
            if (lines.Count(l=>l.Exact)>=2) return lines;
        }
        catch(Exception) when(!token.IsCancellationRequested) { }
        return [];
    }
    public static async Task<Line[]> Search(Track track, CancellationToken token, Action<Line[]>? first=null,bool crossPlatform=true)
    {
        // Request metadata and plain timed text only. No audio requests or account access.
        string query = Uri.EscapeDataString((track.Title+" "+track.Artist).Trim());
        var json = await Http.GetStringAsync("https://c.y.qq.com/soso/fcgi-bin/client_search_cp?format=json&n=15&p=1&w="+query, token);
        using var search = JsonDocument.Parse(json);
        var songs = search.RootElement.GetProperty("data").GetProperty("song").GetProperty("list");
        string title = Norm(track.Title), artist = Norm(track.Artist);
        var candidates = new List<(double score,string mid,string songId)>();
        foreach (var song in songs.EnumerateArray())
        {
            string name = Norm(song.GetProperty("songname").GetString() ?? "");
            string[] singers = song.GetProperty("singer").EnumerateArray()
                .Select(x => Norm(x.GetProperty("name").GetString() ?? "")).Where(s=>s.Length>0).ToArray();
            int length = song.GetProperty("interval").GetInt32();
            double delta = track.Length > 0 && length > 0 ? Math.Abs(length-track.Length) : 0;
            bool exact = name == title;
            bool singer = artist.Length>0 && singers.Any(s=>artist==s || artist.Contains(s) || s.Contains(artist));
            if (delta>7 || (!singer && artist.Length>0) || (!exact && !(singer && delta<2 && name.StartsWith(title+"(")))) continue;
            string mid = song.GetProperty("songmid").GetString() ?? "";
            long numeric=0;
            string songId = song.TryGetProperty("songid",out var id) &&
                (id.TryGetInt64(out numeric) || id.ValueKind==JsonValueKind.String && long.TryParse(id.GetString(),out numeric))
                ? numeric.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            if (Regex.IsMatch(mid,@"^[a-zA-Z0-9]+$")) candidates.Add((delta+(exact ? 0 : 3), mid, songId));
        }
        foreach (var match in candidates.OrderBy(x=>x.score).Take(2))
        {
            token.ThrowIfCancellationRequested();
            Line[] lines=[];
            // Prefer QQ's encrypted word-by-word document; QQMusicDecoder performs its
            // TripleDES + Inflate decoding. Fall back to the legacy plaintext endpoint
            // when this particular song/region does not expose the encrypted container.
            try
            {
                if(match.songId.Length>0) lines=await QqLyrics.GetEncryptedAsync(match.songId,token);
            }
            catch(Exception ex) when(!token.IsCancellationRequested &&
                ex is HttpRequestException or JsonException or InvalidOperationException or FormatException or OperationCanceledException) { }
            try
            {
                if(lines.Length==0)
                {
                    var body = await Http.GetStringAsync("https://c.y.qq.com/lyric/fcgi-bin/fcg_query_lyric_new.fcg?format=json&nobase64=1&songmid="+match.mid, token);
                    using var doc = JsonDocument.Parse(body);
                    lines=QqLyrics.ParseResponse(doc.RootElement);
                }
            }
            catch(Exception) when(!token.IsCancellationRequested) { }
            token.ThrowIfCancellationRequested();
            if(lines.Length>0)
            {
                if(lines.Any(l=>l.Exact))
                {
                    first?.Invoke(lines);
                    if(!crossPlatform || !lines.Any(Bilingual.Missing)) return lines;
                    return await WordSync.Improve(track,lines,token);
                }
                first?.Invoke(lines);
            }
            var timed=await GetWords(match.mid,token);
            token.ThrowIfCancellationRequested();
            if(timed.Length>0 && (track.Length<=0 || timed[^1].At<track.Length+1))
            {
                timed=Bilingual.Copy(timed,lines);
                first?.Invoke(timed);
                if(!crossPlatform || !timed.Any(Bilingual.Missing)) return timed;
                lines=timed;
            }
            if(lines.Length>0)
                return crossPlatform ? await WordSync.Improve(track,lines,token) : lines;
        }
        return [];
    }
}
