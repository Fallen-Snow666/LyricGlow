using System.Security.Cryptography;
using System.Windows.Markup;
using System.Windows.Media;
namespace QQMusicLyricGlow;

internal record Lettering(string Key, string Label, FontFamily Family, string Group)
{
    public string SearchText => Label+" "+string.Join(" ",Family.FamilyNames.Values);
}

internal sealed class FontLibrary
{
    private static readonly XmlLanguage Chinese=XmlLanguage.GetLanguage("zh-cn");
    private static readonly Uri Pack=new("pack://application:,,,/");
    private readonly string directory;
    public readonly List<Lettering> Items = new();
    public Lettering Find(string key) => Items.FirstOrDefault(f=>f.Key==key)??Items[0];

    public FontLibrary(string? folder=null)
    {
        directory=folder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LyricGlow","Fonts");
        Items.Add(new("default","微软雅黑",new("Microsoft YaHei UI"),"精选"));
        Items.Add(new("xiaowei","站酷小薇",Fonts.GetFontFamilies(Pack,"./Assets/ZCOOLXiaoWei/").First(),"内置"));
        Items.Add(new("mashan","马善政毛笔楷书",Fonts.GetFontFamilies(Pack,"./Assets/MaShanZheng/").First(),"内置"));
        string[] preferred=["DengXian","KaiTi","SimSun","SimHei","YouYuan","FangSong","STXingkai","STKaiti","Noto Serif SC","Noto Sans SC","Microsoft JhengHei UI","Yu Gothic UI","Malgun Gothic","Segoe UI"];
        var system=Fonts.SystemFontFamilies.Where(f=>f.Source!="Microsoft YaHei UI")
            .Select(f=>new Lettering("system:"+f.Source,Name(f),f,"系统")).ToList();
        foreach(var key in preferred)
        {
            var item=system.Find(f=>f.Family.FamilyNames.Values.Contains(key,StringComparer.OrdinalIgnoreCase));
            if(item==null) continue;
            Items.Add(item); system.Remove(item);
        }
        Items.AddRange(system.OrderBy(f=>f.Label));
        try
        {
            if(Directory.Exists(directory))
                foreach(var file in Directory.EnumerateDirectories(directory)
                        .Where(d=>Path.GetFileName(d).Length==64)
                        .SelectMany(d=>Directory.EnumerateFiles(d).Where(Supports)))
                    try { Add(file); } catch { /* Ignore unreadable fonts on startup. */ }
        }
        catch(IOException) { }
        catch(UnauthorizedAccessException) { }
    }
    private static string Name(FontFamily family) =>
        family.FamilyNames.TryGetValue(Chinese,out var name) ? name : family.FamilyNames.Values.FirstOrDefault()??family.Source;

    public static bool Supports(string file) => Path.GetExtension(file).ToLowerInvariant() is ".ttf" or ".otf" or ".ttc";
    public Lettering Import(string file)
    {
        if(!Supports(file)) throw new InvalidDataException("请选择 TTF、OTF 或 TTC 字体。");
        if(new FileInfo(file).Length is 0 or > 100_000_000) throw new InvalidDataException("请选择不超过 100 MB 的有效字体。");
        using var stream=File.OpenRead(file);
        var id=Convert.ToHexString(SHA256.HashData(stream));
        // WPF caches all fonts that share a directory. Isolate each file so later imports
        // are immediately available and duplicate family names cannot shadow one another.
        string folder=Path.Combine(directory,id);
        string dest=Path.Combine(folder,id+Path.GetExtension(file).ToLowerInvariant());
        Directory.CreateDirectory(folder);
        if(File.Exists(dest)) return Add(dest);
        stream.Position=0;
        using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)) stream.CopyTo(output);
        try { return Add(dest); }
        catch { try { File.Delete(dest); } catch(IOException) { } throw; }
    }
    private Lettering Add(string path)
    {
        var fonts=Fonts.GetFontFamilies(new Uri(path,UriKind.Absolute));
        Lettering? first=null;
        foreach(var family in fonts)
        {
            var face=family.GetTypefaces().FirstOrDefault();
            if(face==null || !face.TryGetGlyphTypeface(out var glyph) ||
                !string.Equals(glyph.FontUri.LocalPath,path,StringComparison.OrdinalIgnoreCase)) continue;
            string label=Name(family);
            string key="file:"+Path.GetFileName(path)+":"+label;
            var found=Items.FirstOrDefault(f=>f.Key==key);
            if(found==null)
            {
                found=new(key,label,family,"导入");
                Items.Insert(0,found);
            }
            first??=found;
        }
        return first??throw new InvalidDataException("无法读取该字体，请确认文件完整且可供 Windows 使用。");
    }
}
