using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace QQMusicLyricGlow;

internal enum WritingSystem
{
    Default,
    Chinese,
    Japanese,
    Korean,
    Arabic,
    Hebrew,
    Thai,
    Indic,
    Myanmar,
    Tibetan
}

// WPF does not automatically pick a Korean/Japanese/Indic face when the selected
// lyric font lacks a glyph. Build explicit Windows font chains and, for the default
// selection, start with the face native to the line's writing system.
internal static class Typography
{
    private static readonly string[] Common =
    [
        "Microsoft YaHei UI",
        "Microsoft JhengHei UI",
        "Yu Gothic UI",
        "Malgun Gothic",
        "Segoe UI",
        "Tahoma",
        "Arial",
        "Leelawadee UI",
        "Nirmala UI",
        "Ebrima",
        "Gadugi",
        "Myanmar Text",
        "Javanese Text",
        "Microsoft Himalaya",
        "Mongolian Baiti",
        "Microsoft Yi Baiti",
        "Microsoft PhagsPa",
        "Microsoft Tai Le",
        "Microsoft New Tai Lue",
        "Sylfaen",
        "MV Boli",
        "SimSun-ExtB",
        "Segoe UI Symbol",
        "Segoe UI Emoji",
        "Global User Interface"
    ];

    private static readonly FontFamily CommonFamily=new(string.Join(", ",Common));
    private static readonly Dictionary<WritingSystem,FontFamily> Families=new();
    private static readonly Dictionary<(WritingSystem System,bool Bold),Typeface> Faces=new();
    private static readonly CultureInfo Arabic=CultureInfo.GetCultureInfo("ar-SA");
    private static readonly CultureInfo Hebrew=CultureInfo.GetCultureInfo("he-IL");
    private static readonly CultureInfo Japanese=CultureInfo.GetCultureInfo("ja-JP");
    private static readonly CultureInfo Korean=CultureInfo.GetCultureInfo("ko-KR");
    private static readonly CultureInfo Chinese=CultureInfo.GetCultureInfo("zh-CN");
    private static readonly CultureInfo Thai=CultureInfo.GetCultureInfo("th-TH");
    private static readonly CultureInfo Hindi=CultureInfo.GetCultureInfo("hi-IN");
    private static readonly CultureInfo Myanmar=CultureInfo.GetCultureInfo("my-MM");
    private static readonly CultureInfo Tibetan=CultureInfo.GetCultureInfo("bo-CN");

    internal static FontFamily FallbackForCustomFont => CommonFamily;

    internal static WritingSystem Classify(string text)
    {
        if(string.IsNullOrEmpty(text)) return WritingSystem.Default;
        bool japanese=false,korean=false,han=false,arabic=false,hebrew=false;
        bool thai=false,indic=false,myanmar=false,tibetan=false;
        foreach(Rune item in text.EnumerateRunes())
        {
            int c=item.Value;
            if(c is >= 0x0590 and <= 0x05FF or >= 0xFB1D and <= 0xFB4F) hebrew=true;
            else if(c is >= 0x0600 and <= 0x06FF or >= 0x0750 and <= 0x077F or
                >= 0x0700 and <= 0x074F or >= 0x0780 and <= 0x07BF or
                >= 0x08A0 and <= 0x08FF or >= 0xFB50 and <= 0xFDFF or >= 0xFE70 and <= 0xFEFF) arabic=true;
            else if(c is >= 0xAC00 and <= 0xD7AF or >= 0x1100 and <= 0x11FF or
                >= 0x3130 and <= 0x318F or >= 0xA960 and <= 0xA97F or >= 0xD7B0 and <= 0xD7FF) korean=true;
            else if(c is >= 0x3040 and <= 0x30FF or >= 0x31F0 and <= 0x31FF or >= 0xFF66 and <= 0xFF9F) japanese=true;
            else if(c is >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or
                >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x323AF) han=true;
            else if(c is >= 0x0E00 and <= 0x0E7F) thai=true;
            else if(c is >= 0x0900 and <= 0x0DFF) indic=true;
            else if(c is >= 0x1000 and <= 0x109F) myanmar=true;
            else if(c is >= 0x0F00 and <= 0x0FFF) tibetan=true;
        }
        if(arabic) return WritingSystem.Arabic;
        if(hebrew) return WritingSystem.Hebrew;
        if(thai) return WritingSystem.Thai;
        if(indic) return WritingSystem.Indic;
        if(myanmar) return WritingSystem.Myanmar;
        if(tibetan) return WritingSystem.Tibetan;
        if(korean) return WritingSystem.Korean;
        if(japanese) return WritingSystem.Japanese;
        return han ? WritingSystem.Chinese : WritingSystem.Default;
    }

    internal static CultureInfo CultureFor(WritingSystem system) => system switch
    {
        WritingSystem.Arabic=>Arabic,
        WritingSystem.Hebrew=>Hebrew,
        WritingSystem.Japanese=>Japanese,
        WritingSystem.Korean=>Korean,
        WritingSystem.Chinese=>Chinese,
        WritingSystem.Thai=>Thai,
        WritingSystem.Indic=>Hindi,
        WritingSystem.Myanmar=>Myanmar,
        WritingSystem.Tibetan=>Tibetan,
        _=>CultureInfo.CurrentUICulture
    };

    internal static bool IsRightToLeft(WritingSystem system) =>
        system is WritingSystem.Arabic or WritingSystem.Hebrew;

    internal static bool RequiresShaping(WritingSystem system) =>
        system is WritingSystem.Arabic or WritingSystem.Hebrew or WritingSystem.Thai or
            WritingSystem.Indic or WritingSystem.Myanmar or WritingSystem.Tibetan;

    internal static Typeface DefaultFace(WritingSystem system,bool bold)
    {
        if(Faces.TryGetValue((system,bold),out var face)) return face;
        if(!Families.TryGetValue(system,out var family))
        {
            string[] primary=system switch
            {
                WritingSystem.Korean=>["Malgun Gothic","Microsoft YaHei UI","Yu Gothic UI"],
                WritingSystem.Japanese=>["Yu Gothic UI","Microsoft YaHei UI","Malgun Gothic"],
                WritingSystem.Arabic or WritingSystem.Hebrew=>["Segoe UI","Tahoma","Arial"],
                WritingSystem.Thai=>["Leelawadee UI","Nirmala UI","Segoe UI"],
                WritingSystem.Indic=>["Nirmala UI","Segoe UI","Arial"],
                WritingSystem.Myanmar=>["Myanmar Text","Nirmala UI","Segoe UI"],
                WritingSystem.Tibetan=>["Microsoft Himalaya","Nirmala UI","Segoe UI"],
                _=>["Microsoft YaHei UI"]
            };
            family=new FontFamily(string.Join(", ",primary.Concat(Common).Distinct(StringComparer.OrdinalIgnoreCase)));
            Families[system]=family;
        }
        return Faces[(system,bold)]=new Typeface(family,FontStyles.Normal,
            bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
    }
}
