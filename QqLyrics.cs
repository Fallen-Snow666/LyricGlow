using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Net.Http;
using System.Threading;

namespace QQMusicLyricGlow;

internal static class QqLyrics
{
    private static readonly Regex CompactRow=new(@"(?<=[\]\)])\s*(?=\[[0-9]{1,9},[0-9]{1,9}\])");
    private static readonly Regex BareAmpersand=new(@"&(?!(?:amp|quot|apos|lt|gt|#[0-9]+|#x[0-9a-fA-F]+);)");
    private static readonly Regex HexText=new(@"^[0-9a-fA-F\s]+$",RegexOptions.Compiled);
    private static readonly Regex ContainerField=new(
        @"<(?<tag>content|contentts)\b[^>]*>(?:<!\[CDATA\[)?(?<data>[0-9A-Fa-f\s]+?)(?:\]\]>)?</\k<tag>>",
        RegexOptions.IgnoreCase|RegexOptions.Compiled);
    private static readonly HttpClient DownloadClient=new() { Timeout=TimeSpan.FromSeconds(9), MaxResponseContentBufferSize=2_000_000 };

    static QqLyrics()
    {
        DownloadClient.DefaultRequestHeaders.Referrer=new Uri("https://c.y.qq.com/");
        DownloadClient.DefaultRequestHeaders.UserAgent.ParseAdd("LyricGlow/1.0");
    }

    // QQMusicDecoder's format: hex TripleDES blocks containing a zlib-compressed UTF-8
    // document (sometimes with a BOM and an XML wrapper). It is used for both QQ's
    // lyric_download.fcg response and encrypted .qrc files dropped onto the window.
    internal static bool TryDecrypt(string raw,out string plain)
    {
        plain="";
        raw=raw.Trim('\uFEFF','\0').Trim();
        if(raw.Length is < 32 or > 4_000_000 || !HexText.IsMatch(raw)) return false;
        string compact=Regex.Replace(raw,@"\s+","");
        if(compact.Length%16!=0) return false;
        try
        {
            string? decoded=QQMusicDecoder.Decrypter.DecryptLyrics(compact);
            if(string.IsNullOrWhiteSpace(decoded)) return false;
            decoded=decoded.Trim('\uFEFF','\0').Trim();
            if(decoded.Length>2_000_000 || decoded.Contains('\0')) return false;
            // Do not mistake arbitrary decryptable bytes for lyrics.
            if(!decoded.Contains('[') && !decoded.Contains("LyricContent",StringComparison.OrdinalIgnoreCase)) return false;
            plain=decoded;
            return true;
        }
        catch(Exception) { return false; }
    }

    internal static Line[] ParseEncryptedPayload(string xml)
    {
        string? original=null, translated=null;
        foreach(Match field in ContainerField.Matches(xml))
        {
            if(!TryDecrypt(field.Groups["data"].Value,out string plain)) continue;
            if(field.Groups["tag"].Value.Equals("content",StringComparison.OrdinalIgnoreCase)) original??=plain;
            else translated??=plain;
        }
        if(original==null) return [];
        Line[] lines=Lyrics.Parse(original);
        return translated==null ? lines : Bilingual.Attach(lines,Lyrics.Parse(translated));
    }

    internal static async Task<Line[]> GetEncryptedAsync(string songId,CancellationToken token)
    {
        if(!Regex.IsMatch(songId,@"^[0-9]{1,20}$")) return [];
        using var body=new FormUrlEncodedContent(new Dictionary<string,string> {
            ["version"]="15",["miniversion"]="82",["lrctype"]="4",["musicid"]=songId
        });
        using var response=await DownloadClient.PostAsync(
            "https://c.y.qq.com/qqmusic/fcgi-bin/lyric_download.fcg",body,token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        string xml=await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        return ParseEncryptedPayload(xml);
    }

    internal static string Unwrap(string raw)
    {
        raw=raw.Trim('\uFEFF','\0').Trim();
        if(raw.StartsWith('<') && raw.Contains("LyricContent",StringComparison.OrdinalIgnoreCase))
        {
            // XmlReader normally replaces literal attribute newlines with spaces.
            using var reader=new XmlTextReader(new StringReader(BareAmpersand.Replace(raw,"&amp;")))
            {
                DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, Normalization=false
            };
            try
            {
                string? first=null;
                while(reader.Read())
                {
                    if(reader.NodeType!=XmlNodeType.Element ||
                       reader.GetAttribute("LyricContent") is not string content ||
                       string.IsNullOrWhiteSpace(content)) continue;
                    first??=content;
                    if(reader.LocalName=="Lyric_1") { first=content; break; }
                }
                raw=first??"";
            }
            catch(XmlException) { return ""; }
        }
        // Some exports put all rows on one physical line.
        return raw.Contains(',') ? CompactRow.Replace(raw,"\n") : raw;
    }

    internal static Line[] ParseResponse(JsonElement response)
    {
        if(response.ValueKind!=JsonValueKind.Object) return [];
        Line[] Read(string field)
        {
            if(!response.TryGetProperty(field,out var value) || value.ValueKind!=JsonValueKind.String) return [];
            var text=value.GetString()!.Trim();
            if(text.Length==0) return [];
            if(!text.Contains('[') && !text.Contains('<') && !text.Contains('&'))
            {
                try { text=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(text)).Trim(); }
                catch(FormatException) { return []; }
                catch(DecoderFallbackException) { return []; }
            }
            if(!text.StartsWith('<')) text=WebUtility.HtmlDecode(text);
            return Lyrics.Parse(text);
        }
        var precise=Read("qrc");
        var plain=Read("lyric");
        var main=precise.Any(l=>l.Exact) || plain.Length==0 ? precise : plain;
        if(!main.Any(Bilingual.Missing)) return main;
        var translated=Read("trans");
        var result=Bilingual.Attach(main,translated);
        return main==precise ? Bilingual.Copy(result,Bilingual.Attach(plain,translated)) : result;
    }

    internal static Line[] FromFolder(string directory,Track track)
    {
        if(string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(track.Artist)) return [];
        // Probe only exact filenames inside the selected directory. Never use a path supplied by SMTC.
        string artist=track.Artist.Replace(" / ","、");
        foreach(string name in new[]{artist+" - "+track.Title,track.Title+" - "+artist})
        {
            if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0) continue;
            foreach(string extension in new[]{".qrc",".qrc.xml",".qrc.txt"})
            {
                string path=Path.Combine(directory,name+extension);
                if(!File.Exists(path)) continue;
                try
                {
                    var lines=Lyrics.Load(path);
                    if(lines.Any(l=>l.Exact) && (track.Length<=0 ||
                        lines.All(l=>(l.Timings?[^1].End??l.At)<=track.Length+1))) return lines;
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or FormatException) { }
            }
        }
        return [];
    }
}
