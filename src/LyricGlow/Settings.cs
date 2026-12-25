using System.Text.Json;
namespace QQMusicLyricGlow;

internal sealed class Settings
{
    public double X {get;set;} = -1;
    public double Y {get;set;} = -1;
    public double Width {get;set;} = 596;
    public double Zoom {get;set;} = 1;
    public int Theme {get;set;}
    public bool Online {get;set;} = true;
    public bool CrossPlatform {get;set;} = true;
    public bool Topmost {get;set;} = true;
    public LyricsPlatform Platform {get;set;} = LyricsPlatform.Auto;
    public string QrcFolder {get;set;} = "";
    public bool Bare {get;set;}
    public bool Motion {get;set;} = true;
    public bool ShowTitle {get;set;} = true;
    public bool Bilingual {get;set;} = true;
    public bool ShowArtist {get;set;} = true;
    public bool ShowBars {get;set;} = true;
    public bool ShowProgress {get;set;} = true;
    public bool EntryWave {get;set;}
    public bool Bold {get;set;} = true;
    public string FontKey {get;set;} = "default";
    public int Highlight {get;set;} = 1;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasHeader => ShowTitle || ShowArtist || ShowBars;
    public Dictionary<string,string> Imports {get;set;} = new();
    public Dictionary<string,int> Shifts {get;set;} = new();
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LyricGlow","settings.json");
    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath,JsonSerializer.Serialize(this));
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
    }
}
