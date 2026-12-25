using System.Globalization;
using System.Text;
using System.Windows.Media;

namespace QQMusicLyricGlow;

public sealed class Surface : FrameworkElement
{
    internal sealed record Palette(string Name,uint Background,uint Tint,uint Active,uint Future,uint Sub);
    internal static readonly Palette[] Themes =
    [
        new("琥珀",0x1D1A20,0xB87F5B,0xFFDA9E,0xFAF5F2,0xDDD4D2),
        new("暮紫",0x19182C,0x8D74CE,0xD8C5FF,0xF8F5FF,0xDED8F6),
        new("松石",0x101F23,0x388A85,0x96F2DA,0xF1FFFC,0xD8EDE8)
    ];
    internal int Theme;
    internal string ThemeName => Themes[Theme].Name;
    internal bool Hovering, Motion=true, Bare;
    internal double Mix=1, Zoom=1, SongTime, Age=2;
    internal string Title="", Artist="", Current="", Next="", Old="";
    internal Settings Options=new();
    internal bool Playing;
    internal bool EstimatedTime;
    internal double Position, Duration;
    private Lettering? selected;
    private bool heavy;
    private Typeface MainFace=Typography.DefaultFace(WritingSystem.Chinese,true);
    private Typeface SubFace=Typography.DefaultFace(WritingSystem.Chinese,false);
    internal void SetFont(Lettering font,bool bold)
    {
        if(ReferenceEquals(selected,font) && heavy==bold) return;
        selected=font;heavy=bold;
        MainFace=new(font.Family,FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal,Typography.FallbackForCustomFont);
        SubFace=new(font.Family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal,Typography.FallbackForCustomFont);
        cache.Clear();
        InvalidateVisual();
    }
    internal Cue[] Cues=[];
    internal string? Notice, Translation;
    internal bool Translated => Options.Bilingual && !string.IsNullOrWhiteSpace(Translation);
    internal string Subtitle => Translated ? Translation! : Next;
    private readonly Dictionary<(string,double,bool,double,WritingSystem),FormattedText> cache = new();
    internal static Color C(uint rgb, byte alpha=255) => Color.FromArgb(alpha,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    internal static SolidColorBrush Ink(uint rgb, byte alpha=255) => new(C(rgb,alpha));
    private FormattedText Text(string s,double size,bool bold=false,double max=0,WritingSystem? writing=null)
    {
        var system=writing??Typography.Classify(s);
        var key=(s,size,bold,max,system);
        if(cache.TryGetValue(key,out var value)) return value;
        if(cache.Count>300) cache.Clear();
        Typeface face=selected?.Key=="default"
            ? Typography.DefaultFace(system,bold && heavy)
            : max>0 ? SubFace : bold ? MainFace : SubFace;
        var direction=Typography.IsRightToLeft(system)?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
        var t=new FormattedText(s,Typography.CultureFor(system),direction,face,
            size,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(max>0) { t.MaxTextWidth=max; t.MaxLineCount=1; t.Trimming=TextTrimming.CharacterEllipsis; }
        return cache[key]=t;
    }
    private static void Glow(DrawingContext dc,Point p,double w,double h,uint color,byte alpha)
        => dc.DrawEllipse(new RadialGradientBrush(C(color,alpha),C(color,0)),null,p,w,h);
    private void Center(DrawingContext dc,string s,double y,double size,Brush color,bool bold=false)
    {
        if(string.IsNullOrWhiteSpace(s)) return;
        var t=Text(s,size,bold);
        t.SetForegroundBrush(color);
        double scale=Math.Min(1,(ActualWidth-34)/Math.Max(1,t.Width));
        dc.PushTransform(new TranslateTransform(ActualWidth/2,y));
        dc.PushTransform(new ScaleTransform(scale,scale));
        // FormattedText's RTL origin is its right edge, not its left edge.
        dc.DrawText(t,new(Typography.IsRightToLeft(Typography.Classify(s))?t.Width/2:-t.Width/2,-t.Height/2));
        dc.Pop();dc.Pop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<150 || h<60) return;
        var p=Themes[Theme];
        var box=new Rect(.5,.5,w-1,h-1);
        bool clear=Bare&&!Hovering&&Notice==null;
        dc.PushClip(new RectangleGeometry(box,20,20));
        dc.DrawRectangle(clear?Brushes.Transparent:Ink(p.Background,238),null,box);
        if(!clear)
        {
            Glow(dc,new(w*.13,h*1.25),w*.64,h*1.48,p.Tint,66);
            Glow(dc,new(w*.95,-h*.20),w*.51,h*1.18,p.Tint,45);
        }
        bool top=Options.HasHeader || Hovering || Notice!=null;
        if(top || Options.ShowProgress) DrawChrome(dc,p,w,h);
        double areaTop=top?29:5;
        double areaHeight=h-areaTop-(Options.ShowProgress?17:5);
        double y=areaTop+areaHeight*.385;
        double bottom=areaTop+areaHeight*.807;
        if(Subtitle.Length==0) y=areaTop+areaHeight*.52;
        double slide=1-Mix;
        if(slide>0 && Old.Length>0)
        {
            dc.PushOpacity(Math.Max(0,1-Mix*1.65)*.7);
            Center(dc,Old,y-(Motion?4.8*Zoom:0)-22*Mix,31*Zoom,Ink(p.Active),true);
            dc.Pop();
        }
        dc.PushOpacity(Translated ? .20+.80*Mix : .76+.24*Mix);
        if(Translated)
            DrawTranslated(dc,p,y+slide*9*Zoom);
        else if(Cues.Length>0 && Cues.Length<128)
            DrawKaraoke(dc,p,y+slide*(bottom-y),1-.4*slide,Cues,31*Zoom,1.2*Zoom);
        else Center(dc,Current,y,29*Zoom,Ink(p.Future),true);
        dc.Pop();
        if(Subtitle.Length>0)
        {
            dc.PushOpacity(Math.Clamp(Mix*1.3-.30,0,1));
            double fontSize=(Translated?18.5:16.5)*Zoom;
            var text=Text(Subtitle,fontSize);
            var span=Math.Min(w-34,text.Width)/2;
            double cy=bottom+slide*10;
            Center(dc,Subtitle,cy,fontSize,Ink(Translated?p.Future:p.Sub,clear?(byte)245:Translated?(byte)224:(byte)187));
            if(span<w/2-62 && !clear && !Translated)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var brush=new LinearGradientBrush(C(p.Active,105),C(p.Active,0),side==1?0:180);
                    dc.DrawRectangle(brush,null,new Rect(w/2+side*(span+29)-15,cy,30,1));
                }
            }
            dc.Pop();
        }
        dc.Pop();
        if(!clear) dc.DrawRoundedRectangle(null,new Pen(new LinearGradientBrush(C(0xFFFFFF,65),C(0xFFFFFF,21),80),1),box,20,20);
    }

    private static string Time(double s) => $"{(int)s/60:00}:{(int)s%60:00}";
    private void DrawChrome(DrawingContext dc,Palette p,double w,double h)
    {
        double x=20;
        double right=w-(Hovering?168:20);
        bool timeline=Options.ShowProgress && Duration>0;
        if(Options.ShowBars && Notice==null)
        {
            for(int k=0;k<5;k++)
            {
                double amount=Playing ? 3.5+(1+Math.Sin(Position*6.3+k*2.3))*(k==2?5.6:3.9) : 3;
                dc.DrawRoundedRectangle(Ink(p.Active),null,new(x+k*4.25,18-amount/2,2.5,amount),1.25,1.25);
            }
            x+=28;
        }
        if(timeline)
        {
            double len=w-(Hovering?52:40);
            double dist=Math.Clamp(Position/Duration,0,1)*len;
            double line=h-11;
            dc.DrawRoundedRectangle(Ink(0xffffff,46),null,new(20,line,len,2.4),1.2,1.2);
            if(dist>.1) dc.DrawRoundedRectangle(new LinearGradientBrush(C(p.Active,172),C(p.Active),0),null,new(20,line,dist,2.4),1.2,1.2);
            Glow(dc,new(20+dist,line+1.2),10,7,p.Active,90);
            dc.DrawEllipse(Ink(p.Active),null,new(20+dist,line+1.2),2.7,2.7);
            if(!Hovering && Options.HasHeader && Notice==null)
            {
                var timer=Text((EstimatedTime?"≈ ":"")+Time(Position)+"   /   "+Time(Duration),11.5,false,118);
                timer.SetForegroundBrush(Ink(0xffffff,175));
                right-=timer.Width;
                dc.DrawText(timer,new(right,18-timer.Height/2));
                right-=14;
            }
        }
        var title=Notice??(Options.ShowTitle?Title:"");
        var artist=Notice==null && Options.ShowArtist?Artist:"";
        double total=Math.Max(35,right-x);
        double reserve=artist.Length==0?0:Math.Min(total*.44,Text(artist,12,false,total).Width+22);
        if(title.Length>0)
        {
            var name=Text(title,12,false,total-reserve);
            name.SetForegroundBrush(Ink(0xffffff,225));
            dc.DrawText(name,new(x+(Typography.IsRightToLeft(Typography.Classify(title))?name.Width:0),18-name.Height/2));
            x+=name.Width+10;
            if(artist.Length!=0)
            {
                dc.DrawEllipse(Ink(p.Active,184),null,new(x,18),1.45,1.45);
                x+=10;
            }
        }
        if(artist.Length>0)
        {
            var singer=Text(artist,12,false,Math.Max(22,right-x));
            singer.SetForegroundBrush(Ink(0xffffff,170));
            dc.DrawText(singer,new(x+(Typography.IsRightToLeft(Typography.Classify(artist))?singer.Width:0),18-singer.Height/2));
        }
    }

    private void DrawTranslated(DrawingContext dc,Palette p,double y)
    {
        if(Cues.Length==0 || Cues.Length>256)
        {
            Center(dc,Current,y,26*Zoom,Ink(p.Future),true);
            return;
        }
        var script=Typography.Classify(Current);
        if(Typography.RequiresShaping(script))
        {
            DrawShaped(dc,p,y,1,Cues,26*Zoom,.16*Zoom,script);
            return;
        }
        double size=26*Zoom, spacing=.16*Zoom;
        double width=0;
        foreach(var c in Cues) width+=Text(c.Glyph,size,true,writing:script).WidthIncludingTrailingWhitespace+spacing;
        double available=ActualWidth-40;
        int split=-1;
        double first=0, best=width;
        if(width>available*1.28)
        {
            for(int i=0;i<Cues.Length;i++)
            {
                double advance=Text(Cues[i].Glyph,size,true,writing:script).WidthIncludingTrailingWhitespace+spacing;
                if(i>0 && i<Cues.Length-1 && string.IsNullOrWhiteSpace(Cues[i].Glyph))
                {
                    double widest=Math.Max(first,width-first-advance);
                    if(widest<best) { split=i;best=widest; }
                }
                first+=advance;
            }
        }
        if(split<0)
        {
            DrawKaraoke(dc,p,y,1,Cues,size,spacing);
            return;
        }
        double scale=Math.Min(.91,available/best);
        double step=Math.Min(15*Zoom,size*scale*.65);
        DrawKaraoke(dc,p,y-step,scale,Cues.AsSpan(0,split),size,spacing);
        DrawKaraoke(dc,p,y+step,scale,Cues.AsSpan(split+1),size,spacing);
    }

    private void DrawKaraoke(DrawingContext dc,Palette p,double y,double entryScale,
        ReadOnlySpan<Cue> row,double size,double tracking)
    {
        string text=CueText(row);
        var script=Typography.Classify(text);
        if(Typography.RequiresShaping(script))
        {
            DrawShaped(dc,p,y,entryScale,row,size,tracking,script);
            return;
        }
        double width=-tracking;
        foreach(var cue in row) width+=Text(cue.Glyph,size,true,writing:script).WidthIncludingTrailingWhitespace+tracking;
        double fit=Math.Min(Translated?entryScale:1,(ActualWidth-42)/Math.Max(1,width))*(Translated?1:entryScale);
        dc.PushTransform(new TranslateTransform(ActualWidth/2,y));
        dc.PushTransform(new ScaleTransform(fit,fit));
        double left=-width/2;
        int count=0,order=0;
        foreach(var c in row) if(!string.IsNullOrWhiteSpace(c.Glyph)) count++;
        Cue word=default;
        var sung=Ink(p.Active);
        var future=Ink(p.Future,181);
        for(int i=0;i<row.Length;i++)
        {
            var cue=row[i];
            var glyph=Text(cue.Glyph,size,true,writing:script);
            double gw=glyph.WidthIncludingTrailingWhitespace;
            if(!string.IsNullOrWhiteSpace(cue.Glyph))
            {
                double wave=Options.EntryWave && cue.Start-SongTime+Age>order*Math.Min(.068,.66/Math.Max(1,count-1))+.335
                    ? Timing.Wave(order,count,Age) : 0;
                if(Translated && (i==0 || string.IsNullOrWhiteSpace(row[i-1].Glyph)))
                {
                    int last=i;
                    while(last+1<row.Length && !string.IsNullOrWhiteSpace(row[last+1].Glyph)) last++;
                    word=cue with {End=row[last].End};
                }
                double lift=Motion?Timing.Lift(Translated?word:cue,SongTime):0;
                double up=Math.Max(wave*.56,lift);
                double u=cue.End<=cue.Start ? (SongTime>=cue.Start?1:0) : Math.Clamp((SongTime-cue.Start)/(cue.End-cue.Start),0,1);
                double center=left+gw/2;
                double dy=-up*4.8*Zoom;
                dc.PushTransform(new TranslateTransform(center,dy));
                if(u>0 && u<1)
                {
                    if(Options.Highlight==1)
                        Glow(dc,new(0,0),size*1.05,size*.85,p.Active,(byte)(30+39*Math.Sin(Math.PI*u)));
                    if(Options.Highlight==2)
                    {
                        double radius=1.55*Zoom;
                        double line=glyph.Height*.46;
                        dc.DrawRoundedRectangle(sung,null,new(-gw*.35,line,gw*.70,1.65*Zoom),1,1);
                        dc.DrawEllipse(sung,null,new(gw*(u-.5)*.7,line+.8*Zoom),radius,radius);
                    }
                    var g=new LinearGradientBrush { StartPoint=new(0,0),EndPoint=new(1,0) };
                    g.GradientStops.Add(new(C(p.Active),Math.Max(0,u-.16)));
                    g.GradientStops.Add(new(C(Options.Highlight==1 ? 0xfff9ee : p.Active),u));
                    g.GradientStops.Add(new(C(p.Future,182),Math.Min(1,u+.12)));
                    glyph.SetForegroundBrush(g);
                }
                else glyph.SetForegroundBrush(u==1 ? sung : future);
                dc.DrawText(glyph,new(-gw/2,-glyph.Height/2));
                dc.Pop();
                order++;
            }
            left+=gw+tracking;
        }
        dc.Pop();dc.Pop();
    }

    private static string CueText(ReadOnlySpan<Cue> row)
    {
        var text=new StringBuilder();
        foreach(var cue in row) text.Append(cue.Glyph);
        return text.ToString();
    }

    // Arabic, Hebrew, Thai and Indic scripts need contextual shaping across the whole
    // run. Drawing glyphs individually (as the CJK/Latin karaoke path does) would
    // isolate letters, reverse RTL order or break conjuncts. Use one shaped run with
    // a continuous sweep in reading direction instead.
    private void DrawShaped(DrawingContext dc,Palette p,double y,double entryScale,
        ReadOnlySpan<Cue> row,double size,double tracking,WritingSystem script)
    {
        string text=CueText(row);
        if(string.IsNullOrWhiteSpace(text)) return;
        var timed=Text(text,size,true);
        double width=timed.Width;
        double fit=Math.Min(Translated?entryScale:1,(ActualWidth-42)/Math.Max(1,width))*(Translated?1:entryScale);
        double total=0,done=0;
        foreach(var cue in row)
        {
            double duration=Math.Max(0,cue.End-cue.Start);
            if(duration<=0) continue;
            total+=duration;
            if(SongTime>=cue.End) { done+=duration; continue; }
            if(SongTime>cue.Start) done+=SongTime-cue.Start;
            break;
        }
        double progress=total>0?Math.Clamp(done/total,0,1):SongTime>=row[0].Start?1:0;
        bool rightToLeft=Typography.IsRightToLeft(script);
        Brush ink;
        if(progress<=0) ink=Ink(p.Future,181);
        else if(progress>=1) ink=Ink(p.Active);
        else
        {
            var sweep=new LinearGradientBrush {StartPoint=new(rightToLeft?1:0,0),EndPoint=new(rightToLeft?0:1,0)};
            sweep.GradientStops.Add(new(C(p.Active),0));
            sweep.GradientStops.Add(new(C(Options.Highlight==1?0xfff9ee:p.Active),progress));
            sweep.GradientStops.Add(new(C(p.Future,182),Math.Min(1,progress+.08)));
            ink=sweep;
        }
        timed.SetForegroundBrush(ink);
        dc.PushTransform(new TranslateTransform(ActualWidth/2,y));
        dc.PushTransform(new ScaleTransform(fit,fit));
        if(progress>0 && progress<1 && Options.Highlight==1)
            Glow(dc,new(0,0),Math.Min(width,ActualWidth*.8)*.5,size*.76,p.Active,(byte)(24+34*Math.Sin(Math.PI*progress)));
        dc.DrawText(timed,new(rightToLeft?width/2:-width/2,-timed.Height/2));
        dc.Pop();dc.Pop();
    }
}
