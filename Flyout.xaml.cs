using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace QQMusicLyricGlow;
public partial class Flyout : UserControl
{
    internal Action<string>? Command;
    private readonly FontLibrary fonts;
    private string selected="";
    private int page;
    private bool updating;
    private Brush accent=Brushes.White;
    internal Flyout(FontLibrary catalog)
    {
        fonts=catalog;
        InitializeComponent();
        for(int i=0;i<Surface.Themes.Length;i++)
        {
            var p=Surface.Themes[i];
            var swatch=new Button {Tag="theme"+i, Width=35, Height=31, Margin=new(4,0,0,0), ToolTip=p.Name,
                Content=new System.Windows.Shapes.Ellipse {Width=19,Height=19,Fill=Surface.Ink(p.Active)}};
            Colors.Children.Add(swatch);
        }
        foreach(var platform in PlatformCatalog.Choices)
        {
            string tip=platform.Id==LyricsPlatform.Auto
                ? "自动跟随播放器：QQ 音乐、网易云、酷狗、汽水各用原生时间轴；其他播放器先查 LRCLIB，再回退到其他来源"
                : $"{platform.ShortName} · {platform.Format} 优先；没有结果时回退到其他平台";
            Platforms.Children.Add(new Button {Tag="platform:"+(int)platform.Id,Content=platform.ShortName,Height=29,
                ToolTip=tip});
        }
        AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,e)=>{
            if(e.OriginalSource is not ButtonBase {Tag:string action}) return;
            if(action.StartsWith("page")) SetPage(int.Parse(action[4..]));
            else Command?.Invoke(action);
        }));
    }
    private void Segments(UniformGrid buttons,int current)
    {
        for(int i=0;i<buttons.Children.Count;i++)
        {
            var button=(Button)buttons.Children[i];
            button.Background=current==i?Surface.Ink(0x3d3b44):Brushes.Transparent;
            button.Foreground=current==i?accent:Surface.Ink(0xc8c6ce);
        }
    }
    internal void SetPage(int index)
    {
        page=index;
        DisplayPage.Visibility=page==0?Visibility.Visible:Visibility.Collapsed;
        FontPage.Visibility=page==1?Visibility.Visible:Visibility.Collapsed;
        SyncPage.Visibility=page==2?Visibility.Visible:Visibility.Collapsed;
        Segments(Tabs,page);
        if(page==1 && Library.ItemsSource==null) Populate();
    }
    private void Populate()
    {
        updating=true;
        var query=Filter.Text.Trim();
        var list=query.Length==0 ? fonts.Items :
            fonts.Items.Where(f=>f.SearchText.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
        Hint.Visibility=Filter.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        Empty.Visibility=list.Count>0?Visibility.Collapsed:Visibility.Visible;
        Library.ItemsSource=list;
        Library.SelectedItem=list.Find(f=>f.Key==selected);
        if(Library.SelectedItem!=null) Library.ScrollIntoView(Library.SelectedItem);
        else if(list.Count>0) Library.ScrollIntoView(list[0]);
        updating=false;
    }
    private void Search(object sender,TextChangedEventArgs args)
    {
        if(IsInitialized) Populate();
    }
    private void SelectFont(object sender,SelectionChangedEventArgs args)
    {
        if(!updating && Library.SelectedItem is Lettering choice && choice.Key!=selected)
        {
            selected=choice.Key;
            Command?.Invoke("font:"+selected);
        }
    }
    internal void Refresh(Settings cfg,bool local,bool synced,bool locked,int shift)
    {
        selected=cfg.FontKey;
        accent=Surface.Ink(Surface.Themes[cfg.Theme].Active);
        Segments(Tabs,page);
        Segments(Effects,cfg.Highlight);
        Segments(Platforms,(int)PlatformCatalog.Normalize(cfg.Platform));
        for(int i=0;i<Colors.Children.Count;i++)
            ((Button)Colors.Children[i]).BorderBrush=cfg.Theme==i?accent:Brushes.Transparent;
        void Sync(DependencyObject root)
        {
            if(root is CheckBox check)
            {
                check.Background=accent;
                check.IsChecked=(check.Tag as string) switch {
                    "title"=>cfg.ShowTitle, "artist"=>cfg.ShowArtist, "bars"=>cfg.ShowBars, "progress"=>cfg.ShowProgress,
                    "cross"=>cfg.CrossPlatform && cfg.Online,"bilingual"=>cfg.Bilingual,"bare"=>cfg.Bare,"bold"=>cfg.Bold,"online"=>cfg.Online,"motion"=>cfg.Motion,"wave"=>cfg.EntryWave,
                    _=>false
                };
            }
            if(root is Panel)
                foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) Sync(child);
        }
        Sync(DisplayPage);Sync(FontPage);Sync(SyncPage);
        bool hasFolder=!string.IsNullOrWhiteSpace(cfg.QrcFolder);
        FolderName.Text=hasFolder ? "本地  ·  "+Path.GetFileName(Path.TrimEndingDirectorySeparator(cfg.QrcFolder)) : "选择本地歌词目录";
        FolderName.ToolTip=hasFolder ? cfg.QrcFolder : "自动匹配“歌手 - 歌名”或“歌名 - 歌手”的 .qrc、.krc、.yrc 或 .lrc 文件";
        ClearFolder.Visibility=hasFolder?Visibility.Visible:Visibility.Collapsed;
        Shift.Content=$"{shift/1000d:+0.0;-0.0;0.0} 秒";
        Cross.IsEnabled=cfg.Online;
        Cross.Opacity=cfg.Online?1:.45;
        Clock.IsEnabled=synced;
        Follow.Visibility=local?Visibility.Visible:Visibility.Collapsed;
        Retry.IsEnabled=cfg.Online && synced;
        Lock.Content=locked?"解除锁定":"锁定穿透";
    }
}
