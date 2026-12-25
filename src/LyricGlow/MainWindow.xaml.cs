using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Microsoft.Win32;

namespace QQMusicLyricGlow;

public partial class MainWindow : Window
{
    private readonly Player player = new();
    private readonly Settings cfg;
    private readonly FontLibrary fonts;
    private readonly bool checking;
    private readonly DispatcherTimer monitor = new() {Interval=TimeSpan.FromMilliseconds(360)};
    private readonly DispatcherTimer frame = new(DispatcherPriority.Render);
    private readonly EventWaitHandle wake = new(false,EventResetMode.AutoReset,@"Local\LyricGlow.Show");
    private bool? pinShown;
    private int pinTheme=-1;
    private RegisteredWaitHandle? listener;
    private Forms.NotifyIcon? tray;
    private CancellationTokenSource request = new();
    private bool polling, locked, local, paused, closed;
    private bool stable,hasTranslations;
    private double offlinePosition;
    private long anchor, noticeUntil;
    private Track? active;
    private Line[] lines=[];
    private double durationHint;
    private int index = int.MinValue;
    private string status = "正在连接播放器";
    private nint handle;
    private const int ExStyle=-20, Transparent=0x20, Hotkey=1237;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetStyle(nint hwnd,int key);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetStyle(nint hwnd,int key,int value);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint hwnd,int id);

    public MainWindow(bool preview=false)
    {
        InitializeComponent();
        checking=preview;
        cfg = preview ? new Settings() : Settings.Load();
        fonts=new FontLibrary();
        cfg.FontKey=fonts.Find(cfg.FontKey).Key;
        cfg.Highlight=Math.Clamp(cfg.Highlight,0,2);
        cfg.Platform=PlatformCatalog.Normalize(cfg.Platform);
        Art.Options=cfg;
        Art.SetFont(fonts.Find(cfg.FontKey),cfg.Bold);
        var area = SystemParameters.WorkArea;
        Width=Math.Clamp(cfg.Width,380,Math.Max(380,area.Width));
        Art.Theme=cfg.Theme=Math.Clamp(cfg.Theme,0,2);
        Topmost=cfg.Topmost;
        SyncPin();
        SetZoom(cfg.Zoom);
        if(cfg.Y>=area.Top && cfg.Y<area.Bottom && cfg.X>=area.Left-10 && cfg.X+Width<=area.Right+10)
        { Left=cfg.X; Top=Math.Min(area.Bottom-Height,cfg.Y); }
        else Center();
        if (preview && Environment.GetCommandLineArgs().Contains("--ui-check"))
        {
            Opacity=0;
            Loaded+=(_,_)=> { try { TestWindow(); } catch(Exception e) { File.WriteAllText("ui-check.txt",e.ToString()); Environment.ExitCode=1; } Close(); };
            return;
        }
        if (preview)
        {
            Opacity=0;
            Loaded+=(_,_)=> { Checks.Preview(Panel,Art,Checks.Sample); Close(); };
            return;
        }
        Loaded+=Start;
        Closed+=End;
    }
    private void TestWindow()
    {
        handle=new WindowInteropHelper(this).Handle;
        local=true; paused=true; offlinePosition=1.48;
        localTitle="玻璃夜色";
        SetContent(Lyrics.Parse("[1000,2100]甲(1200,200)乙(1800,1300)"),"","本地 QRC");
        if(Art.Current!="甲乙" || Art.Cues.Length!=2 || Art.Cues[1].Start!=1.8 ||
           Timing.Lift(Art.Cues[1],Art.SongTime)!=0) throw new Exception("QRC pause or display failure");
        offlinePosition=2.1;
        Update();
        if(Timing.Lift(Art.Cues[1],Art.SongTime)!=1) throw new Exception("QRC seek failure");
        offlinePosition=1.48;
        SetContent(Checks.Sample,"","手动导入");
        SetHover(true);
        if(!Controls.IsVisible || !Grip.IsVisible) throw new Exception("Toolbar not visible");
        Checks.CaptureAfterLayout(Panel,"hover.png");
        var testPopup=CreateMenu();
        var view=(Flyout)testPopup.Child;
        Checks.TestSettings(view,cfg,fonts);
        SetHover(false);
        offlinePosition=3.8;
        SetContent(Checks.EnglishSample,"","手动导入");
        if(!Art.Translated || Art.Subtitle!=lines[0].Translation) throw new Exception("Missing subtitle");
        Art.Title="Window Lights"; Art.Artist="浮光"; Art.Position=25; Art.Duration=213; Art.Playing=true; Art.Theme=2;
        Checks.CaptureAfterLayout(Panel,"bilingual.png");
        Width=380; SetZoom(1.2); Update();
        Checks.CaptureAfterLayout(Panel,"narrow.png");
        view.Command!("bilingual");
        if(Art.Translated || Art.Subtitle!=lines[1].Text) throw new Exception("Subtitle toggle failure");
        view.Command!("bilingual");
        offlinePosition=7; Update();
        if(Art.Subtitle!=lines[1].Translation) throw new Exception("Subtitle seek failure");
        offlinePosition=11; Update();
        if(Art.Translated || Art.Subtitle!="") throw new Exception("Stale translation");
        Width=596; SetZoom(1); offlinePosition=1.48; Art.Theme=cfg.Theme; SetContent(Checks.Sample,"","手动导入");
        SetHover(false);
        foreach(var key in new[]{"xiaowei","mashan"})
        {
            view.Command!("font:"+key);
            view.Command!(key=="mashan"?"fx2":"fx0");
            Checks.CaptureAfterLayout(Panel,key+".png");
        }
        view.Command!("font:default");view.Command!("fx1");
        localTitle="Blooming";
        foreach((string language,double at) in new[]{("ko",0d),("ja",4d),("ru",8d),("ar",12d),("he",16d),("th",20d),("hi",24d)})
        {
            offlinePosition=at+1.5;
            SetContent(Checks.MultilingualSample,"","多语言预览");
            Checks.CaptureAfterLayout(Panel,"language-"+language+".png");
        }
        view.Command!("font:xiaowei");
        offlinePosition=1.5;
        SetContent(Checks.MultilingualSample,"","多语言预览");
        Checks.CaptureAfterLayout(Panel,"language-ko-custom.png");
        view.Command!("font:default");
        localTitle="玻璃夜色";
        offlinePosition=1.48;
        SetContent(Checks.Sample,"","手动导入");
        active=new Track("Blooming","IU",0,"","cloudmusic.exe");
        local=false;
        SetContent(Checks.MultilingualSample,"","网易云 · YRC",29);
        if(!Art.EstimatedTime || Art.Duration!=29) throw new Exception("Estimated timeline missing");
        Checks.CaptureAfterLayout(Panel,"estimated.png");
        active=null;
        local=true;
        SetContent(Checks.Sample,"","手动导入");
        if(!cfg.Topmost || !Topmost || !(PinButton.ToolTip?.ToString()?.Contains("取消置顶")??false))
            throw new Exception("Pinned window state missing");
        SetHover(true);
        Checks.CaptureAfterLayout(Panel,"pin-on.png");
        Pin(null,new());
        if(cfg.Topmost || Topmost || PinGlyph.Text!="\uE840" || PinGlyph.RenderTransform is not System.Windows.Media.RotateTransform {Angle:0} ||
           !(PinButton.ToolTip?.ToString()?.Contains("点击置顶")??false))
            throw new Exception("Unpin toolbar action failed");
        Checks.CaptureAfterLayout(Panel,"pin-off.png");
        Pin(null,new());
        if(!cfg.Topmost || !Topmost || PinGlyph.Text!="\uE840" || PinGlyph.RenderTransform is not System.Windows.Media.RotateTransform {Angle:-45})
            throw new Exception("Restore pinned state failed");
        SetHover(false);
        Pin(null,new());
        if(cfg.Topmost || Topmost) throw new Exception("Pre-lock unpin failed");
        Lock(null,new());
        if((GetStyle(handle,ExStyle)&Transparent)==0 || Controls.IsVisible || !cfg.Topmost || !Topmost ||
           PinGlyph.RenderTransform is not System.Windows.Media.RotateTransform {Angle:-45})
            throw new Exception("Lock auto-topmost or click-through failed");
        var shortcut=Art.Notice;
        Lock(null,new());
        if((GetStyle(handle,ExStyle)&Transparent)!=0) throw new Exception("Unlock failed");
        if(!cfg.Topmost || !Topmost) throw new Exception("Locked auto-topmost did not persist after unlock");
        Play(null,new());
        if(!Playing) throw new Exception("Local resume failed");
        Play(null,new());
        if(Playing) throw new Exception("Local pause failed");
        Theme(null,new());
        SetHover(false);
        Art.Notice=null;
        Update();
        Checks.CaptureAfterLayout(Panel,"theme.png");
        File.WriteAllText("ui-check.txt","Pinned-window toggle, multilingual shaping, estimated timeline, bilingual display, toggle, seek, fonts, settings, hover, lock, local pause & resume, theme OK. "+shortcut);
    }

    private void Center()
    {
        var area=SystemParameters.WorkArea;
        Left=area.Left+(area.Width-Width)/2;
        Top=area.Bottom-Height-36;
    }
    private void Start(object sender,RoutedEventArgs args)
    {
        handle=new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(Hook);
        tray = new Forms.NotifyIcon {
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
            Text="浮光 · 双击显示并解锁，右键设置",Visible=true
        };
        tray.MouseDoubleClick+=(_,_)=>ShowAgain();
        tray.MouseClick+=(_,e)=> {if(e.Button==Forms.MouseButtons.Right) Menu();};
        listener=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>Dispatcher.BeginInvoke(ShowAgain),null,-1,false);
        monitor.Tick+=Poll;
        frame.Tick+=(_,_)=> { if (!stable || Art.Notice!=null) Update(); };
        monitor.Start();
        frame.Interval=TimeSpan.FromMilliseconds(32);
        frame.Start();
        SetContent([],status);
        if(Environment.GetCommandLineArgs().Contains("--locked")) Lock(null,new());
        Poll(null,EventArgs.Empty);
    }

    private void End(object? sender,EventArgs args)
    {
        closed=true;
        if(popup!=null) popup.IsOpen=false;
        monitor.Stop(); frame.Stop();
        request.Cancel(); request.Dispose();
        UnregisterHotKey(handle,Hotkey);
        listener?.Unregister(null); wake.Dispose();
        tray?.Dispose();
        Save();
    }
    private void Save()
    {
        if(checking) return;
        cfg.X=Left; cfg.Y=Top; cfg.Width=Width;
        cfg.Save();
    }

    private async void Poll(object? sender,EventArgs e)
    {
        if(polling || local || closed) return;
        polling=true;
        try
        {
            await player.Poll();
            if(closed || local) return;
            if(active!=player.Song || (active==null && status=="正在连接播放器"))
                _=Follow();
            else if (stable && (Playing || Math.Abs(player.Position+Offset/1000d-Art.SongTime)>.05)) Update();
        }
        finally { polling=false; }
    }

    private async Task Follow(bool forceNetwork=false)
    {
        request.Cancel(); request.Dispose();
        request = new CancellationTokenSource();
        var token = request.Token;
        local=false;
        active=player.Song;
        if(active is not Track song)
        {
            SetContent([],"等待播放器播放");
            return;
        }
        if(!forceNetwork && cfg.Imports.TryGetValue(song.Label,out var file))
        {
            try { SetContent(Lyrics.Load(file),"","手动导入"); return; }
            catch { cfg.Imports.Remove(song.Label); }
        }
        var directory=cfg.QrcFolder;
        if(!forceNetwork && !string.IsNullOrWhiteSpace(directory))
        {
            SetContent([],"正在匹配本地歌词…");
            var data=await Task.Run(()=>LocalLyrics.FromFolder(directory,song));
            if(token.IsCancellationRequested || active!=song) return;
            if(data.Length>0) { SetContent(data,"","本地歌词"); return; }
        }
        if(!cfg.Online) { SetContent([],"已关闭联网匹配"); return; }
        SetContent([],$"正在通过 {PlatformLabel(cfg.Platform, song)} 匹配歌词…");
        try
        {
            var result=await LyricsHub.Search(song,token,early=>{
                if (!token.IsCancellationRequested && active==song)
                    SetContent(early.Lines,"",SourceLabel(early),early.Duration);
            },cfg.CrossPlatform,cfg.Platform);
            if(!token.IsCancellationRequested && active==song)
            {
                if(result.Lines.Length>0 && !ReferenceEquals(result.Lines,lines))
                    SetContent(result.Lines,"",SourceLabel(result),result.Duration);
                else if(result.Lines.Length==0) SetContent([],"未找到匹配的歌词");
            }
        }
        catch (Exception)
        {
            if(!token.IsCancellationRequested && lines.Length==0) SetContent([],"暂时无法获取歌词");
        }
    }

    private static string PlatformLabel(LyricsPlatform selected,Track song) =>
        selected==LyricsPlatform.Auto
            ? song.Profile.Preferred is LyricsPlatform preferred ? PlatformCatalog.Name(preferred)
                : song.Profile.Kind is PlayerKind.AppleMusic or PlayerKind.Spotify ? "LRCLIB" : "歌词服务"
            : PlatformCatalog.Name(selected);

    private static string SourceLabel(LyricsAnswer answer)
    {
        var info=PlatformCatalog.Info(answer.Source);
        return info.ShortName+" · "+info.Format+(answer.Supplemented?" · 跨平台补全":"");
    }

    private string timingInfo="等待歌词";
    private void SetContent(Line[] value,string message,string source="在线匹配",double duration=0)
    {
        durationHint=duration;
        lines=value;
        hasTranslations=lines.Any(l=>l.Translation!=null);
        SetZoom(cfg.Zoom);
        status=message;
        int exact=lines.Count(l=>l.Exact);
        timingInfo=lines.Length==0 ? status : source+"  ·  "+
            (exact==0 ? "逐行歌词，字速为估算" : $"逐字时间 {exact} / {lines.Length} 行");
        if(!local && durationHint>0 && active is {Length:<=0}) timingInfo+=" · 时长/进度为估算";
        if(popup is {IsOpen:true,Child:Flyout fly}) fly.TimingInfo.Text=timingInfo;
        index=int.MinValue;
        Art.Old="";
        Update();
    }

    private double Duration => local ? Math.Max(lines[^1].At+5, (lines[^1].Timings?[^1].End ?? 0)+.5)
        : active is {Length:>0} ? active.Length : durationHint;
    private bool Playing => local ? !paused : player.Running;
    private double Position => local ? offlinePosition+(paused?0:(Environment.TickCount64-anchor)/1000d) : player.Position;
    private int Offset => !local && active!=null ? cfg.Shifts.GetValueOrDefault(active.Label) : 0;
    private readonly System.Windows.Media.Effects.DropShadowEffect captionShadow=new() { BlurRadius=6, ShadowDepth=1.5, Opacity=.94 };
    private void Update()
    {
        long now=Environment.TickCount64;
        SyncPin();
        if(Art.Notice!=null && now>=noticeUntil) Art.Notice=null;
        double current=Position;
        if(!local && durationHint>0 && current>durationHint) current=durationHint;
        if(local && current>=Duration)
        {
            offlinePosition=current=0; anchor=now;
            paused=true;
        }
        Art.Motion=cfg.Motion;
        Art.Bare=cfg.Bare;
        Shadow.Visibility=cfg.Bare?Visibility.Collapsed:Visibility.Visible;
        Art.Effect=cfg.Bare ? captionShadow : null;
        Art.Title=local?localTitle:active?.Title ?? "浮光";
        Art.Artist=local?"":active?.Artist ?? "";
        Art.Playing=Playing;
        Art.Position=current;
        Art.Duration=Duration;
        Art.EstimatedTime=!local && active is {Length:<=0} && durationHint>0;
        PlayButton.IsEnabled=local || active!=null;
        PlayButton.Content=Playing?"\uE769":"\uE768";
        PlayButton.ToolTip=Playing?"暂停":"播放";
        var time=current+Offset/1000.0;
        var found=Lyrics.Find(lines,time);
        if(index!=found)
        {
            bool animate=(cfg.Motion || cfg.EntryWave) && Playing && index>=0 && found==index+1;
            Art.Old=animate?Art.Current:"";
            index=found;
            Art.Cues=index>=0 ? lines[index].ForDisplay(index+1<lines.Length ? lines[index+1].At : Duration) : [];
            Art.Translation=index>=0?lines[index].Translation:null;
            Art.Current=index<0 ? lines.Length>0 ? active?.Title ?? "前奏" : status : lines[index].Text;
            Art.Next=index+1<lines.Length ? lines[index+1].Text :
                lines.Length>0 ? "" :
                active==null ? "打开任意播放器播放歌曲，或拖入本地歌词" : "拖入歌词文件，或在同步设置中重新匹配";
        }
        Art.SongTime=time;
        Art.Age=index>=0 ? time-lines[index].At : 2;
        Art.Mix=!(cfg.Motion || cfg.EntryWave) || Art.Old.Length==0 ? 1:1-Math.Pow(1-Math.Clamp(Art.Age/.32,0,1),3);
        Art.InvalidateVisual();
        stable=!Playing;
        bool moving=Art.Cues.Length>0 && (Art.Age<1.05 || time<Art.Cues[^1].End);
        int frameMs = moving ? (cfg.Motion || cfg.EntryWave ? 20 : 38) : 45;
        var interval=TimeSpan.FromMilliseconds(Playing ? frameMs : 180);
        if(frame.Interval!=interval) frame.Interval=interval;
    }

    private string localTitle="";
    private void Import(string file)
    {
        try
        {
            var data=Lyrics.Load(file);
            request.Cancel();
            active=player.Song;
            local=active==null;
            if(active!=null) cfg.Imports[active.Label]=file;
            else
            {
                localTitle=Path.GetFileNameWithoutExtension(file);
                anchor=Environment.TickCount64; offlinePosition=0; paused=false;
            }
            SetContent(data,"","手动导入"); Save(); Notice(timingInfo);
        }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"无法读取歌词",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    private void Browse()
    {
        var dialog=new OpenFileDialog { Filter="时间轴歌词 (*.lrc, *.yrc, *.qrc, *.krc, *.xml, *.txt)|*.lrc;*.yrc;*.qrc;*.krc;*.xml;*.txt" };
        if(dialog.ShowDialog(this)==true) Import(dialog.FileName);
    }
    private void ChooseQrcFolder()
    {
        var dialog=new OpenFolderDialog {Title="选择本地歌词目录（歌手 - 歌名.qrc / .krc / .yrc / .lrc）"};
        if(dialog.ShowDialog(this)==true)
        {
            cfg.QrcFolder=dialog.FolderName;
            Save();
            if(!local) _=Follow();
        }
        Menu(2);
    }
    private void ImportDrop(object sender,DragEventArgs e)
    {
        if(e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: >0 } files) return;
        if(FontLibrary.Supports(files[0])) AddFonts(files);
        else if(Path.GetExtension(files[0]).ToLowerInvariant() is ".lrc" or ".yrc" or ".qrc" or ".krc" or ".xml" or ".txt") Import(files[0]);
    }
    private void AddFonts(string[] paths)
    {
        Lettering? choice=null;
        var errors=new List<string>();
        foreach(string file in paths)
        {
            try { var font=fonts.Import(file); choice??=font; }
            catch(Exception) { errors.Add(Path.GetFileName(file)); }
        }
        if(choice!=null)
        {
            cfg.FontKey=choice.Key;
            Art.SetFont(choice,cfg.Bold);
            Save();
            Notice("已应用  ·  "+choice.Label);
        }
        if(errors.Count>0)
            MessageBox.Show(this,"无法载入以下字体，请检查文件格式和完整性。\n"+string.Join("\n",errors),"导入字体",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    private void ChooseFonts()
    {
        var dialog=new OpenFileDialog { Title="导入字体", Multiselect=true,Filter="字体文件 (*.ttf, *.otf, *.ttc)|*.ttf;*.otf;*.ttc" };
        if(dialog.ShowDialog(this)==true) AddFonts(dialog.FileNames);
        Menu(1);
    }
    private async void Play(object? sender,RoutedEventArgs e)
    {
        if(local)
        {
            offlinePosition=Position; anchor=Environment.TickCount64;
            paused=!paused; Update();
        }
        else if(active!=null) await player.Toggle();

    }

    private void Notice(string message)
    {
        Art.Notice=message; noticeUntil=Environment.TickCount64+1600; Update();
    }
    private void Adjust(int? delta)
    {
        if(active==null || local) return;
        int ms=cfg.Shifts[active.Label]=delta.HasValue ? Math.Clamp(Offset+delta.Value,-10000,10000) : 0;
        Notice(ms==0 ? "已恢复原始时间" : $"歌词{(ms>0?"提前":"延后")} {Math.Abs(ms)} 毫秒");
    }
    private void Theme(object? sender,RoutedEventArgs e)
    {
        cfg.Theme=Art.Theme=(Art.Theme+1)%3;
        Notice("配色  ·  "+Art.ThemeName);
    }
    private void Pin(object? sender,RoutedEventArgs e)
    {
        cfg.Topmost=!cfg.Topmost;
        Topmost=cfg.Topmost;
        SyncPin();
        Save();
        Notice(cfg.Topmost?"窗口已置顶":"已取消置顶");
    }
    private void SyncPin()
    {
        if(pinShown==cfg.Topmost && pinTheme==Art.Theme) return;
        pinShown=cfg.Topmost;
        pinTheme=Art.Theme;
        PinGlyph.Text="\uE840";
        ((System.Windows.Media.RotateTransform)PinGlyph.RenderTransform).Angle=cfg.Topmost?-45:0;
        PinButton.Foreground=cfg.Topmost?Surface.Ink(Surface.Themes[Art.Theme].Active):Surface.Ink(0xFFFFFF,145);
        PinButton.Opacity=cfg.Topmost?1:.62;
        PinButton.ToolTip=cfg.Topmost?"窗口已置顶 · 点击取消置顶":"窗口未置顶 · 点击置顶";
    }
    private void SetZoom(double value)
    {
        Art.Zoom=cfg.Zoom=Math.Clamp(value,.8,1.6);
        Height=Math.Round(126+84*(cfg.Zoom-1)+(cfg.HasHeader?23:0)+(cfg.ShowProgress?10:0)+(cfg.Bilingual && hasTranslations?20*cfg.Zoom:0));
        if(IsLoaded && Top>=0 && Top<SystemParameters.WorkArea.Bottom && Top+Height>SystemParameters.WorkArea.Bottom)
            Top=SystemParameters.WorkArea.Bottom-Height;
    }
    private void Zoom(object sender, MouseWheelEventArgs e)
    {
        if(locked)return;
        SetZoom(cfg.Zoom+Math.Sign(e.Delta)*.1); Update();
    }
    private void MovePanel(object sender,MouseButtonEventArgs e)
    {
        if(e.OriginalSource is System.Windows.Controls.Primitives.Thumb) return;
        if(!locked && e.LeftButton==MouseButtonState.Pressed && Mouse.LeftButton==MouseButtonState.Pressed) DragMove();
    }
    private void StretchPanel(object sender,System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if(!locked) Width=Math.Clamp(Width+e.HorizontalChange,380,Math.Max(380,SystemParameters.WorkArea.Width));
    }
    private void Hover(object? sender,MouseEventArgs? e) => SetHover(Panel.IsMouseOver);
    private void SetHover(bool inside)
    {
        Art.Hovering=inside && !locked;
        Controls.Visibility=Grip.Visibility=Art.Hovering?Visibility.Visible:Visibility.Collapsed;
        Art.InvalidateVisual();
    }
    private void ShowAgain()
    {
        if(locked) Lock(null,new());
        if (!IsVisible) Show();
        WindowState=WindowState.Normal; Topmost=cfg.Topmost;
    }
    private nint Hook(nint hwnd,int msg,nint wParam,nint lParam,ref bool handled)
    {
        if(msg==0x312 && wParam==Hotkey) { Lock(null,new()); handled=true; }
        return 0;
    }
    private void Lock(object? sender,RoutedEventArgs e)
    {
        locked=!locked;
        var style=GetStyle(handle,ExStyle);
        SetStyle(handle,ExStyle,locked?style|Transparent:style&~Transparent);
        Hover(null,null);
        if(locked)
        {
            if(!cfg.Topmost || !Topmost)
            {
                cfg.Topmost=true;
                Topmost=true;
                SyncPin();
                Save();
            }
            bool ok=RegisterHotKey(handle,Hotkey,0x4003,0x4C);
            Notice(ok?"已置顶并穿透 · Ctrl + Alt + L 或双击托盘解锁":"已置顶并穿透 · 双击托盘图标解锁");
        }
        else { UnregisterHotKey(handle,Hotkey); Notice("已解锁"); }
    }
    private void KeysDown(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control) Browse();
        else if(e.Key==Key.Space) Play(null,new());
        else if(e.Key==Key.OemOpenBrackets) Adjust(-100);
        else if(e.Key==Key.OemCloseBrackets) Adjust(100);
        else if(e.Key==Key.Escape && local) _=Follow();
        else return;
        e.Handled=true;
    }
    private void More(object sender,RoutedEventArgs e) => Menu();
    private System.Windows.Controls.Primitives.Popup? popup;
    private void Menu(int page=0)
    {
        if(popup!=null) popup.IsOpen=false;
        SetForegroundWindow(handle);
        var pop=CreateMenu();
        var fly=(Flyout)pop.Child;
        fly.SetPage(page);
        pop.IsOpen=true;
        fly.Focusable=true;
        fly.Focus();
    }
    private System.Windows.Controls.Primitives.Popup CreateMenu()
    {
        var fly=new Flyout(fonts);
        fly.TimingInfo.Text=timingInfo;
        var pop=new System.Windows.Controls.Primitives.Popup {
            AllowsTransparency=true, StaysOpen=false, Child=fly,
            PlacementTarget=Panel, Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            PopupAnimation=System.Windows.Controls.Primitives.PopupAnimation.Fade
        };
        popup=pop;
        void Refresh() => fly.Refresh(cfg,local,active!=null&&!local,locked,Offset);
        fly.Command=action=>{
            bool dismiss=true;
            switch(action)
            {
                case "follow": _=Follow();break;
                case "addfont": pop.IsOpen=false;Dispatcher.BeginInvoke(ChooseFonts);return;
                case "title": cfg.ShowTitle=!cfg.ShowTitle;dismiss=false;break;
                case "artist": cfg.ShowArtist=!cfg.ShowArtist;dismiss=false;break;
                case "bars": cfg.ShowBars=!cfg.ShowBars;dismiss=false;break;
                case "progress": cfg.ShowProgress=!cfg.ShowProgress;dismiss=false;break;
                case "wave": cfg.EntryWave=!cfg.EntryWave;dismiss=false;break;
                case "bold": cfg.Bold=!cfg.Bold;dismiss=false;break;
                case "import": pop.IsOpen=false; Browse();break;
                case "folder": pop.IsOpen=false; Dispatcher.BeginInvoke(ChooseQrcFolder);return;
                case "clearfolder": cfg.QrcFolder=""; if(!local) _=Follow();dismiss=false;break;
                case "retry": if(active!=null) cfg.Imports.Remove(active.Label); _=Follow(true);break;
                case "motion": cfg.Motion=!cfg.Motion;dismiss=false;break;
                case "bilingual": cfg.Bilingual=!cfg.Bilingual;dismiss=false;break;
                case "bare": cfg.Bare=!cfg.Bare;dismiss=false;break;
                case "cross": cfg.CrossPlatform=!cfg.CrossPlatform; if(!local && cfg.Online) _=Follow();dismiss=false;break;
                case "online": cfg.Online=!cfg.Online; if(!local) _=Follow();dismiss=false;break;
                case "earlier": Adjust(100);dismiss=false;break;
                case "later": Adjust(-100);dismiss=false;break;
                case "reset": Adjust(null);dismiss=false;break;
                case "lock": Lock(null,new());break;
                case "center": Width=596;SetZoom(1);Center();ShowAgain();break;
                case "exit": pop.IsOpen=false;Close();return;
                default:
                    if(action.StartsWith("theme"))
                    { cfg.Theme=Art.Theme=int.Parse(action[5..]);dismiss=false; }
                    else if(action.StartsWith("fx"))
                    { cfg.Highlight=int.Parse(action[2..]);dismiss=false; }
                    else if(action.StartsWith("font:"))
                    { cfg.FontKey=action[5..];dismiss=false; }
                    else if(action.StartsWith("platform:") && Enum.TryParse(action[9..],out LyricsPlatform chosen) &&
                        Enum.IsDefined(chosen))
                    {
                        cfg.Platform=PlatformCatalog.Normalize(chosen);
                        dismiss=false;
                        if(!local && cfg.Online) _=Follow();
                    }
                    break;
            }
            Art.SetFont(fonts.Find(cfg.FontKey),cfg.Bold);
            SetZoom(cfg.Zoom);
            Save();
            Update();
            if(dismiss) pop.IsOpen=false; else Refresh();
        };
        Refresh();
        fly.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape) pop.IsOpen=false;};
        return pop;
    }
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    private void Quit(object sender,RoutedEventArgs e)=>Close();
}
