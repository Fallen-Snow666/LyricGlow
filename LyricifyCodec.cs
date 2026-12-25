using System.Text.RegularExpressions;
using Lyricify.Lyrics.Models;
using Lyricify.Lyrics.Parsers;

namespace QQMusicLyricGlow;

// Adapters around Lyricify.Lyrics.Helper. The helper owns KRC decryption and parsing;
// QQMusicDecoder (merged upstream) owns QQ's encrypted QRC container.
internal static class LyricifyCodec
{
    private static readonly Regex KrcRow = new(@"^\s*\[\d{1,9},\d{1,9}\]\s*<", RegexOptions.Multiline);
    private static readonly Regex Base64 = new(@"^[A-Za-z0-9+/]+={0,2}$", RegexOptions.Compiled);

    internal static bool LooksLikeKrc(string raw) => KrcRow.IsMatch(raw);

    internal static bool TryDecryptKrc(string raw, out string plain)
    {
        plain = "";
        string compact = Regex.Replace(raw.Trim(), @"\s+", "");
        if (compact.Length < 24 || compact.Length % 4 != 0 || !Base64.IsMatch(compact)) return false;
        try
        {
            string? decoded = Lyricify.Lyrics.Decrypter.Krc.Decrypter.DecryptLyrics(compact);
            if (string.IsNullOrWhiteSpace(decoded) || decoded.Contains('\0') ||
                decoded.Length > 2_000_000 || !LooksLikeKrc(decoded)) return false;
            plain = decoded.Trim('\uFEFF');
            return true;
        }
        catch (Exception) { return false; }
    }

    internal static Line[] ParseKrc(string krc)
    {
        return Convert(KrcParser.ParseLyrics(krc));
    }

    private static Line[] Convert(List<ILineInfo> items)
    {
        var lines = new List<Line>();
        foreach (ILineInfo item in items)
        {
            string? translation = Translation(item);
            if (item is SyllableLineInfo { Syllables.Count: > 0 } syllables)
            {
                var cues = new List<Cue>();
                bool valid = true;
                foreach (ISyllableInfo syllable in syllables.Syllables)
                {
                    if (syllable.EndTime < syllable.StartTime || syllable.Text.Length > 1024) { valid = false; break; }
                    Timing.Append(cues, syllable.Text, syllable.StartTime / 1000d, syllable.EndTime / 1000d);
                }
                Line? built = valid ? Timing.Build(cues) : null;
                if (built != null) lines.Add(built with { Translation = translation });
            }
            else if (item.StartTime is int start && start >= 0 && !string.IsNullOrWhiteSpace(item.Text) &&
                     item.Text.Length <= 1024)
            {
                lines.Add(new(start / 1000d, item.Text.Trim()) { Translation = translation });
            }
        }
        return lines.OrderBy(l => l.At).ThenByDescending(l => l.Exact).GroupBy(l => l.At)
            .Select(Bilingual.Combine).ToArray();
    }

    private static string? Translation(ILineInfo item)
    {
        string? value = null;
        if (item is FullSyllableLineInfo full && full.Translations != null)
            full.Translations.TryGetValue("zh", out value);
        else if (item is FullLineInfo plain && plain.Translations != null)
            plain.Translations.TryGetValue("zh", out value);
        value = value?.Trim();
        return string.IsNullOrWhiteSpace(value) || value == "//" ? null : value;
    }
}
