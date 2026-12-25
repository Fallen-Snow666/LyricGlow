using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Text;
using System.Text.Json;
namespace QQMusicLyricGlow;

internal static class Checks
{
    internal static async Task<int> RunSessions()
    {
        var report=new List<string>();
        try
        {
            var manager=await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessions=manager.GetSessions();
            report.Add($"SMTC sessions: {sessions.Count}");
            foreach(var session in sessions)
            {
                try
                {
                    var info=session.GetPlaybackInfo();
                    var props=await session.TryGetMediaPropertiesAsync();
                    var timeline=session.GetTimelineProperties();
                    var profile=PlatformCatalog.Detect(session.SourceAppUserModelId);
                    report.Add($"AUMID: {session.SourceAppUserModelId}");
                    report.Add($"  detected: {profile.Kind} / {profile.Name} / preferred={profile.Preferred}");
                    report.Add($"  playback: {info.PlaybackStatus}, rate={info.PlaybackRate?.ToString() ?? "null"}");
                    report.Add($"  media: [{props.Title}] / [{props.Artist}] / [{props.AlbumTitle}]");
                    report.Add($"  timeline: position={timeline.Position.TotalSeconds:F3}s, end={timeline.EndTime.TotalSeconds:F3}s, updated={timeline.LastUpdatedTime:O}");
                }
                catch(Exception ex) { report.Add($"  unreadable session: {ex.GetType().Name}: {ex.Message}"); }
            }
        }
        catch(Exception ex) { report.Add(ex.ToString()); }
        File.WriteAllLines("sessions.txt",report,new UTF8Encoding(false));
        return 0;
    }

    internal static async Task<int> RunSources()
    {
        var report=new List<string>();
        int failures=0;
        int checks=0;
        async Task Probe(string label,Func<CancellationToken,Task<Line[]>> fetch,int minimumExact)
        {
            checks++;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try
            {
                Line[] lines=await fetch(timeout.Token);
                bool ok=lines.Count(l=>l.Exact)>=minimumExact && lines.Length>0;
                if(!ok) failures++;
                report.Add($"{(ok?"OK":"FAIL")} {label}: {lines.Length} lines, {lines.Count(l=>l.Exact)} exact, {lines.Count(l=>l.Translation!=null)} translated"+
                    (lines.Length>0?$", first {lines[0].At:F3}s {lines[0].Text[..Math.Min(12,lines[0].Text.Length)]}":""));
            }
            catch(Exception e) { failures++; report.Add($"FAIL {label}: {e.GetType().Name}: {e.Message}"); }
        }
        var qq=new Track("左手指月","萨顶顶",230.487);
        await Probe("QQ encrypted QRC",t=>QqLyrics.GetEncryptedAsync("213378752",t),10);
        await Probe("QQ auto (encrypted first)",async t=>{
            var a=await LyricsHub.Search(qq,t,crossPlatform:false,selected:LyricsPlatform.QQMusic); return a.Lines;
        },10);
        await Probe("NetEase native YRC",t=>NeteaseLyrics.Search(new Track("左手指月","萨顶顶",230.487),t),10);
        await Probe("NetEase without SMTC duration",async t=>{
            double hint=0;
            var lines=await NeteaseLyrics.Search(new Track("笼","张碧晨",0),t,d=>hint=d);
            if(hint<60) throw new InvalidOperationException("Missing provider duration hint");
            return lines;
        },0);
        await Probe("NetEase auto with unknown timeline",async t=>{
            var answer=await LyricsHub.Search(new Track("笼","张碧晨",0,"","cloudmusic.exe"),t,crossPlatform:false);
            if(answer.Source!=LyricsPlatform.NetEase || answer.Duration<60)
                throw new InvalidOperationException($"Auto source={answer.Source}, duration={answer.Duration}");
            return answer.Lines;
        },0);
        await Probe("Kugou native KRC",t=>KugouLyrics.Search(new Track("左手指月","萨顶顶",230.639),t),10);
        await Probe("Soda native KRC",t=>SodaLyrics.Search(new Track("左手指月","萨顶顶",230),t),10);
        await Probe("LRCLIB line-synced fallback",t=>LrclibSource.Search(new Track("Blinding Lights","The Weeknd",200.335),t),0);
        report.Add($"Provider checks: {checks-failures}/{checks} OK");
        File.WriteAllLines("source-check.txt",report);
        return failures==0?0:1;
    }

    internal static readonly Line[] Sample=Lyrics.Parse(
        "[00:00.00]夜色沿着玻璃慢慢散开<00:02.80>\n[00:03.60]风<00:03.98>吹<00:04.32>亮<00:04.62>了<00:04.88><00:05.12>远<00:05.50>方<00:05.88>的<00:06.06>站<00:06.35>台<00:06.80>\n[00:07.20]让城市跟着心跳轻轻摇摆<00:10.43>\n[00:10.80]最后一盏灯也醒来<00:13.86>");
    internal static readonly Line[] EnglishSample=Lyrics.Parse(
        "[00:00.00]The city lights drift slowly past my window tonight\n[00:00.00]今夜，城市的灯火缓缓掠过我的窗前\n[00:06.50]A quiet street\n[00:06.50]一条安静的街\n[00:10]Morning arrives");
    internal static readonly Line[] MultilingualSample=Lyrics.Parse(
        "[00:00.00]블루밍 꽃이 피어나\n[00:00.00]绽放吧，花朵盛开\n"+
        "[00:04.00]夜に駆ける君の声\n[00:04.00]奔跑在夜晚，你的声音\n"+
        "[00:08.00]Я люблю тебя, солнце\n[00:08.00]我爱你，太阳\n"+
        "[00:12.00]أحبك يا قمر\n[00:12.00]我爱你，月亮\n"+
        "[00:16.00]אני אוהב אותך\n[00:16.00]我爱你\n"+
        "[00:20.00]ฉันรักเธอมาก\n[00:20.00]我非常爱你\n"+
        "[00:24.00]मैं तुमसे प्यार करता हूँ\n[00:24.00]我爱你");
    internal static void TestSettings(Flyout view, Settings cfg,FontLibrary fonts)
    {
        view.Refresh(cfg,false,true,false,0);
        view.Measure(new Size(354,700)); view.Arrange(new Rect(view.DesiredSize));
        CaptureAfterLayout(view,"menu.png");
        foreach(string key in new[]{"title","artist","bars","progress","motion","wave","bare","bold","bilingual"})
        {
            var saved=System.Text.Json.JsonSerializer.Serialize(cfg);
            view.Command!(key);
            if(System.Text.Json.JsonSerializer.Serialize(cfg)==saved) throw new Exception("setting not toggled "+key);
            view.Command!(key);
            if(System.Text.Json.JsonSerializer.Serialize(cfg)!=saved) throw new Exception("setting failed restore "+key);
        }
        foreach(string key in new[]{"xiaowei","mashan"})
        {
            var item=fonts.Find(key);
            if(!new Typeface(item.Family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out var face)
                || !face.FontUri.ToString().Contains("Assets",StringComparison.OrdinalIgnoreCase)
                || !face.CharacterToGlyphMap.ContainsKey('歌')) throw new Exception("Missing packaged font "+key+" "+face?.FontUri);
        }
        view.SetPage(1);
        CaptureAfterLayout(view,"fonts.png");
        view.Filter.Text="小薇";
        if(view.Library.Items.Count!=1) throw new Exception("Font search failed");
        view.Library.SelectedIndex=0;
        if(cfg.FontKey!="xiaowei") throw new Exception("Font selection failed");
        view.SetPage(2);
        view.Refresh(cfg,false,true,false,0);
        if(view.Cross.IsChecked!=true) throw new Exception("Cross-platform option not enabled");
        view.Command!("cross");
        if(cfg.CrossPlatform || view.Cross.IsChecked!=false) throw new Exception("Cross-platform toggle failed");
        view.Command!("cross");
        if(cfg.Platform!=LyricsPlatform.Auto) throw new Exception("Unexpected default lyrics platform");
        view.Command!("platform:3");
        if(cfg.Platform!=LyricsPlatform.Kugou) throw new Exception("Lyrics platform selection failed");
        view.Command!("platform:0");
        if(cfg.Platform!=LyricsPlatform.Auto) throw new Exception("Automatic lyrics platform restore failed");
        view.Refresh(cfg,false,true,false,0);
        view.Measure(new Size(354,700)); view.Arrange(new Rect(view.DesiredSize));
        CaptureAfterLayout(view,"sync.png");
        view.Command!("font:default");
        var restore=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(cfg));
        if(restore is not {FontKey:"default", ShowTitle:true, ShowBars:true, ShowArtist:true, ShowProgress:true, Motion:true, Topmost:true, Platform:LyricsPlatform.Auto})
            throw new Exception("Settings reload failure");
        var dir=Path.Combine(Path.GetTempPath(),"LyricGlowTest_"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new FontLibrary(dir);
            var system=Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            foreach(string ext in new[]{"ttf","ttc","otf"})
            {
                var file=Directory.EnumerateFiles(system,"*."+ext).FirstOrDefault();
                if(file==null) continue;
                var first=store.Import(file);
                if(first.Key!=store.Import(file).Key || new FontLibrary(dir).Find(first.Key).Key!=first.Key)
                    throw new Exception("Font reload failed "+ext);
            }
        }
        finally
        {
            if(Directory.Exists(dir))
            {
                foreach(string folder in Directory.GetDirectories(dir))
                {
                    foreach(string file in Directory.GetFiles(folder)) File.Delete(file);
                    Directory.Delete(folder);
                }
                Directory.Delete(dir);
            }
        }
    }
    private static void CheckQrc(List<string> report)
    {
        const string xml="""
            <?xml version="1.0" encoding="utf-8"?>
            <QrcInfos><LyricInfo LyricCount="2">
            <Lyric_1 LyricType="1" LyricContent="[offset:+100]
            [1000,2400]甲(1200,300)乙(2000,1400)&#10;[4000,1500]A&amp;B (4000,600)星(4800,700)
            [6000,1200]海风(6000,1200)"/>
            <Lyric_2 LyricContent="[1000,200]译(1000,200)"/>
            </LyricInfo></QrcInfos>
            """;
        var lines=Lyrics.Parse(xml);
        if(lines.Length!=3 || lines.Any(l=>!l.Exact) || lines[0].Text!="甲乙" ||
            lines[1].Text!="A&B 星" || lines[2].Text!="海风") throw new Exception("QQ XML content or track selection failed");
        if(Lyrics.Parse(xml.Replace("&amp;","&"))[1].Text!="A&B 星") throw new Exception("QQ bare ampersand failed");
        var cues=lines[0].ForDisplay(4);
        static bool Near(double x,double y)=>Math.Abs(x-y)<.00001;
        if(!Near(lines[0].At,.9) || !Near(cues[0].Start,1.1) || !Near(cues[0].End,1.4) ||
            !Near(cues[1].Start,1.9) || !Near(cues[1].End,3.3) || Timing.Lift(cues[1],1.75)!=0 ||
            Lyrics.Find(lines,6)!=2 || Lyrics.Find(lines,1)!=0 || !Near(lines[1].Timings![2].End,4.5) ||
            !Near(lines[2].Timings![1].Start,6.5)) throw new Exception("QQ absolute cue timing failed");
        const string plain="[100,200]甲(100,200)[600,300]乙(600,300)";
        foreach(string qrc in new[]{plain,Convert.ToBase64String(Encoding.UTF8.GetBytes(plain))})
        {
            var response=JsonSerializer.SerializeToElement(new{lyric="[00:01]丙",qrc});
            if(QqLyrics.ParseResponse(response).Count(l=>l.Exact)!=2) throw new Exception("QQ response timing priority failed");
        }
        var invalid=JsonSerializer.SerializeToElement(new{lyric="[00:01]甲&amp;乙",qrc="not-a-timeline"});
        if(QqLyrics.ParseResponse(invalid).Single().Text!="甲&乙" ||
           Lyrics.Parse("[1000,200]甲(1000,200)乙(900,200)").Single().Exact ||
           Lyrics.Parse("[1000,200]甲(1000,99999999999999)").Single().Exact ||
           Lyrics.Parse("<!DOCTYPE x><x LyricContent=\"[100,200]甲(100,200)\"/>").Length!=0)
            throw new Exception("Invalid QRC fallback failed");
        var dir=Directory.CreateTempSubdirectory("GlowQrc_");
        var path=Path.Combine(dir.FullName,"甲 - 海风.qrc");
        try
        {
            var song=new Track("海风","甲",10);
            File.WriteAllText(path,xml,Encoding.UTF8);
            if(QqLyrics.FromFolder(dir.FullName,song).Length!=3 ||
               QqLyrics.FromFolder(dir.FullName,song with{Artist="乙"}).Length!=0 ||
               QqLyrics.FromFolder(dir.FullName,song with{Length=3}).Length!=0)
                throw new Exception("Local QQ matching failure");
            File.WriteAllBytes(path,[0,1,2,3,255]);
            if(QqLyrics.FromFolder(dir.FullName,song).Length!=0) throw new Exception("Invalid file selected");
        }
        finally { File.Delete(path); dir.Delete(); }
        report.Add("Lyricify QRC, XML, entities, multiple tracks, compact rows, offsets, gaps, seek, local matching and fallback OK");
    }

    private static void CheckDecoders(List<string> report)
    {
        // Independently generated from the same public formats: UTF-8 QRC XML compressed
        // with zlib and encrypted as 8-byte ECB TripleDES blocks, plus a KRC v1 container.
        const string encryptedQrc="9B555403B506B258449A2CB665A9861F0CE670ED76F2E9749A16C66E82B359371EA221563C8DD9FF058D59E0F1CFFB1B10B8388F6B0A60F1C24536AA933F0886955E91F79BC2AED3C6B66CA42955DA4840568B5397D957A81E44E4686373A05807BA41AF0A0C56E267A9679A750013A5442B41F0D3BB71D8BBCE59D1DB6E7FB74012F2F8C3265324B729AB1026F04829B7288A045DB08F849E6E60A8D485A7A4F4F7DD1FFBD088D2A8BE681AF39779D962C735584EF345DB4501EF63A6A53DDEDD1A7FD81697634AEEDB301573E9485D5EB5EA1C02F14202";
        const string encryptedKrc="a3JjMTjbAv+QfsUVYLazdWA6qkvrIDqgY1+ZQ+N9A4BQPfefPAaCxJs/WxCktlW+XH8cOgtVMmUVIPUbUityveDJbXQjRGJqXYmTFGfvsXXeDP30c/7DehOzGARyvhs9FRKAsJaqV1fIO+ywI0euoOuOoeKJNGA4+gAq";
        var qq=Lyrics.Parse(encryptedQrc);
        var krc=Lyrics.Parse(encryptedKrc);
        if(qq.Length!=3 || qq.Any(l=>!l.Exact) || qq[0].Text!="甲乙" || qq[1].Text!="A&B 星" ||
           qq[2].Text!="海风" || Math.Abs(qq[0].Timings![0].Start-1.1)>.0001 ||
           Math.Abs(qq[0].Timings![0].End-1.4)>.0001 || Math.Abs(qq[0].Timings![1].Start-1.9)>.0001)
            throw new Exception("QQMusicDecoder encrypted QRC decoding failed: "+string.Join(" | ",
                qq.Select(l=>$"{l.Text}/{l.Exact}/{l.At:F3}")));
        if(krc.Length!=2 || krc.Any(l=>!l.Exact) || krc[0].Text!="甲乙" || krc[1].Text!="海风蓝" ||
           Math.Abs(krc[0].Timings![0].Start)>.0001 || Math.Abs(krc[0].Timings![1].End-.6)>.0001 ||
           Math.Abs(krc[1].Timings![0].Start-1.5)>.0001 || Math.Abs(krc[1].Timings![2].End-2.7)>.0001)
            throw new Exception("Lyricify KRC decryption/parsing failed: "+string.Join(" | ",
                krc.Select(l=>$"{l.Text}/{l.Exact}/{l.At:F3}")));
        foreach(string invalid in new[]{"00","not-encrypted","F47041A3","\0\0\0"})
            if(Lyrics.Parse(invalid).Length!=0) throw new Exception("Invalid encoded lyrics accepted");
        var dir=Directory.CreateTempSubdirectory("GlowCodec_");
        try
        {
            string qpath=Path.Combine(dir.FullName,"甲 - 海风.qrc"), kpath=Path.Combine(dir.FullName,"乙 - 山丘.krc");
            File.WriteAllText(qpath,encryptedQrc);
            File.WriteAllText(kpath,encryptedKrc);
            if(Lyrics.Load(qpath).Length!=3 || Lyrics.Load(kpath).Length!=2 ||
               LocalLyrics.FromFolder(dir.FullName,new Track("海风","甲",10)).Length!=3 ||
               LocalLyrics.FromFolder(dir.FullName,new Track("山丘","乙",10)).Length!=2 ||
               LocalLyrics.FromFolder(dir.FullName,new Track("山丘","乙",1)).Length!=0)
                throw new Exception("Encrypted local file or generalized folder matching failed");
            File.WriteAllText(Path.Combine(dir.FullName,"丙 - 湖畔.lrc"),"[00:01.00]湖面\n[00:03.00]微光");
            var local=LocalLyrics.FromFolder(dir.FullName,new Track("湖畔","丙",8));
            if(local.Length!=2 || local.Any(l=>l.Exact)) throw new Exception("Plain LRC folder fallback failed");
        }
        finally
        {
            foreach(string file in Directory.GetFiles(dir.FullName)) File.Delete(file);
            dir.Delete();
        }
        report.Add("QQMusicDecoder QRC decryption (BOM/XML/offset), Lyricify KRC decryption/parser and encrypted local files OK");
    }

    private static async Task CheckCrossPlatform(List<string> report,bool offline)
    {
        var test=new Track("回声","甲 / 乙",32,"原声");
        bool Accept(string title,string[] artists,int length,string album="原声") =>
            WordSync.Match(test,1,title,artists,album,length)!=null;
        if(!Accept("回声",["乙","甲"],32011) || Accept("回声 (Live)",["甲","乙"],32000)
            || Accept("回声",["甲","乙"],32000,"现场") || Accept("回声",["甲"],32000)
            || Accept("回声",["甲","丙"],32000) || Accept("回声",["甲","乙"],35000))
            throw new Exception("Recording mismatch");
        var unknown=test with {Length=0};
        if(WordSync.Match(unknown,1,"回声",["甲","乙"],"原声",32000)!=null ||
           WordSync.Match(unknown,1,"回声",["甲","乙"],"原声",32000,allowUnknownDuration:true) is not WordSync.Candidate lookup ||
           lookup.Distance!=500 ||
           WordSync.Match(unknown,1,"回声 (Live)",["甲","乙"],"原声",32000,allowUnknownDuration:true)!=null ||
           WordSync.Match(unknown,1,"回声",["甲"],"原声",32000,allowUnknownDuration:true)!=null ||
           WordSync.Match(test,1,"回声",["甲","乙"],"原声",35000,allowUnknownDuration:true)!=null)
            throw new Exception("Unknown-duration lookup boundary failed");
        Line[] original=[new(1,"甲 乙"),new(6,"丙丁"),new(11,"甲乙"),new(16,"戊己"),new(21,"庚辛")];
        var words=Lyrics.Parse("[1000,800](1000,200,0)甲(1600,200,0)乙\n[6000,500](6000,500,0)丙丁\n"+
            "[13900,800](13900,800,0)甲乙\n[16000,500](16000,500,0)戊己\n[21000,700](21000,700,0)庚辛");
        var result=WordSync.Merge(original,words,32);
        if(result.Count(l=>l.Exact)!=4 || result[2].Exact || !result.Select(l=>l.Text).SequenceEqual(original.Select(l=>l.Text))
            || result[0].Timings![2].Start!=1.6 || result[0].Timings![0].End!=1.2
            || WordSync.Merge(original,words.Select(l=>l with{Text="错行"}).ToArray(),32)!=original)
            throw new Exception("Cross-provider timing merge failed");
        Task<WordSync.Candidate[]> Match(Track _,CancellationToken t) =>
            Task.FromResult<WordSync.Candidate[]>([new(10,0,true)]);
        var fallback=await WordSync.Improve(test,original,CancellationToken.None,Match,
            (_,_)=>throw new TaskCanceledException("timeout"));
        if(fallback!=original) throw new Exception("Timeout discarded existing lyrics");
        using var cancel=new CancellationTokenSource();
        try
        {
            await WordSync.Improve(test,original,cancel.Token,Match,(_,_)=>{
                cancel.Cancel(); return Task.FromResult(new WordSync.Tracks(words,[]));
            });
            throw new Exception("Stale result after track change");
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested) { }
        report.Add("Recording/version, unknown-duration lookup, chorus alignment, spacing, network fallback & stale result rejection OK");
        if(offline) return;
        var song=new Track("左手指月","萨顶顶",230.487,"香蜜沉沉烬如霜 电视原声音乐专辑");
        Line[] baseline=[];
        var lines=await Lyrics.Search(song,CancellationToken.None,early=>baseline=early);
        if(baseline.Length==0 || lines.Length!=baseline.Length || !lines.Select(l=>l.Text).SequenceEqual(baseline.Select(l=>l.Text)))
            throw new Exception($"Baseline text not preserved: {baseline.Length} -> {lines.Length}; "+
                string.Join(" | ",baseline.Zip(lines).Where(p=>p.First.Text!=p.Second.Text).Take(3)
                    .Select(p=>$"[{p.First.Text}] -> [{p.Second.Text}]")));
        var i=Lyrics.Find(lines,173.15);
        var cues=lines[i].ForDisplay(lines[i+1].At);
        report.Add($"Reference song: QQ {baseline.Length} rows, {lines.Count(l=>l.Exact)} exact. At 173.15: row {i} start {lines[i].At:F3}, cues {cues.Length}, first {cues[0].Start:F3}, end {cues[^1].End:F3}, next {lines[i+1].At:F3}; 149.2s row {Lyrics.Find(lines,149.2)} exact={lines[Lyrics.Find(lines,149.2)].Exact}.");
        // Native encrypted QRC is authoritative for a QQ search; these are its absolute
        // syllable times, not the older NetEase-timing approximation used as a fallback.
        if(!lines[i].Exact || cues.Length!=10 || Math.Abs(cues[0].Start-169.683)>.1 ||
            Math.Abs(cues[^1].End-175.001)>.1 || !lines[Lyrics.Find(lines,149.2)].Exact ||
            lines.Count(l=>l.Exact)<20 || lines[i+1].At-cues[^1].End<.9)
            throw new Exception("Reference song timing regression");
    }

    private static async Task CheckTranslations(List<string> report,bool offline)
    {
        if(EnglishSample.Length!=3 || EnglishSample[0].Translation==null || EnglishSample[2].Translation!=null ||
            Lyrics.Parse("[00:01]晴空\n[00:01]Blue sky").Single().Translation!="晴空")
            throw new Exception("Local bilingual grouping failed");
        var qq=QqLyrics.ParseResponse(JsonSerializer.SerializeToElement(new {
            lyric="[00:01]Sunrise\n[00:04]By the lake\n[00:08]Sunrise\n[00:10]湖畔",
            trans=Convert.ToBase64String(Encoding.UTF8.GetBytes("[00:01]晨曦\n[00:08]日出\n[00:10]清晨"))}));
        if(qq.Length!=4 || qq[0].Translation!="晨曦" || qq[1].Translation!=null || qq[2].Translation!="日出" ||
            qq[3].Translation!=null) throw new Exception("QQ bilingual alignment failed");
        var ne=WordSync.ReadTracks(JsonSerializer.SerializeToElement(new {
            lrc=new {lyric="[00:00.8]Sunrise\n[00:04.1]By the lake!\n[00:08.1]Sunrise"},
            tlyric=new {lyric="[00:00.8]晨光\n[00:04.1]在湖边\n[00:08.1]日出"}}));
        var joined=Bilingual.Copy(qq,ne.Text);
        if(joined[0].Translation!="晨曦" || joined[1].Translation!="在湖边" || joined[1].At!=4 ||
            joined[1].Text!="By the lake" || joined[2].Translation!="日出") throw new Exception("Translation fallback failed");
        if(Bilingual.Copy([new(1,"Unrelated"), new(14,"Sunrise")],ne.Text).Any(l=>l.Translation!=null))
            throw new Exception("Unexpected mismatched translation");
        report.Add("Bilingual LRC, QQ translation, repeated phrases, gaps, Chinese fallback and translation-only response OK");
        if(offline) return;
        var song=new Track("耀斑","HOYO-MiX/YMIR",213.691);
        var online=await Lyrics.Search(song,CancellationToken.None);
        int i=Lyrics.Find(online,25);
        report.Add($"Bilingual reference: {online.Count(l=>l.Translation!=null)} translated rows, 25s index {i}, paired={i>=0 && online[i].Translation!=null}.");
        if(i<0 || online[i].Translation==null || online[i+1].Translation==null || online.Count(l=>l.Translation!=null)<30)
            throw new Exception("Bilingual live reference mismatch");
    }

    private static void CheckPlatforms(List<string> report)
    {
        (string Source,PlayerKind Kind,LyricsPlatform? Preferred,string Name)[] cases =
        [
            ("QQMusic.exe",PlayerKind.QQMusic,LyricsPlatform.QQMusic,"QQ 音乐"),
            ("cloudmusic.exe",PlayerKind.NetEase,LyricsPlatform.NetEase,"网易云音乐"),
            ("KuGou.exe!App",PlayerKind.Kugou,LyricsPlatform.Kugou,"酷狗音乐"),
            ("SodaMusic.exe",PlayerKind.SodaMusic,LyricsPlatform.SodaMusic,"汽水音乐"),
            ("AppleInc.AppleMusicWin",PlayerKind.AppleMusic,LyricsPlatform.Lrclib,"Apple Music"),
            ("Spotify.exe",PlayerKind.Spotify,LyricsPlatform.Lrclib,"Spotify"),
            ("foobar2000.exe",PlayerKind.Unknown,null,"foobar2000")
        ];
        foreach(var item in cases)
        {
            var profile=PlatformCatalog.Detect(item.Source);
            if(profile.Kind!=item.Kind || profile.Preferred!=item.Preferred || profile.Name!=item.Name)
                throw new Exception("Player detection failed "+item.Source);
        }
        string[] Expected(LyricsPlatform selected,params LyricsPlatform[] values)
        {
            var order=PlatformCatalog.Order(PlayerKind.QQMusic,selected);
            if(order.Length!=PlatformCatalog.Providers.Length || order.Distinct().Count()!=order.Length ||
               !order.Skip(selected==LyricsPlatform.Auto?0:1).SequenceEqual(values)) throw new Exception("Provider order failed");
            return order.Select(x=>x.ToString()).ToArray();
        }
        var auto=Expected(LyricsPlatform.Auto,LyricsPlatform.QQMusic,LyricsPlatform.NetEase,LyricsPlatform.Kugou,LyricsPlatform.SodaMusic,LyricsPlatform.Lrclib);
        var manual=Expected(LyricsPlatform.Kugou,LyricsPlatform.QQMusic,LyricsPlatform.NetEase,LyricsPlatform.SodaMusic,LyricsPlatform.Lrclib);
        if(PlatformCatalog.Order(PlayerKind.Kugou,LyricsPlatform.Auto)[0]!=LyricsPlatform.Kugou ||
           PlatformCatalog.Order(PlayerKind.SodaMusic,LyricsPlatform.Auto)[0]!=LyricsPlatform.SodaMusic ||
           PlatformCatalog.Order(PlayerKind.Spotify,LyricsPlatform.Auto)[0]!=LyricsPlatform.Lrclib ||
           PlatformCatalog.Order(PlayerKind.Unknown,LyricsPlatform.Auto)[0]!=LyricsPlatform.Lrclib ||
           PlatformCatalog.Normalize((LyricsPlatform)999)!=LyricsPlatform.Auto)
            throw new Exception("Player/source priority mapping failed");
        report.Add("Player detection, native-source priority, manual override and generic fallback order OK");
    }

    private static void CheckLanguages(List<string> report)
    {
        (string Text,WritingSystem Expected,bool Shaped)[] scripts=
        [
            ("안녕하세요 블루밍",WritingSystem.Korean,false),
            ("夜に駆ける君の声",WritingSystem.Japanese,false),
            ("我爱你",WritingSystem.Chinese,false),
            ("Привет, мир",WritingSystem.Default,false),
            ("أحبك يا قمر",WritingSystem.Arabic,true),
            ("אני אוהב אותך",WritingSystem.Hebrew,true),
            ("ฉันรักเธอ",WritingSystem.Thai,true),
            ("मैं तुमसे प्यार करता हूँ",WritingSystem.Indic,true),
            ("မင်းကို ချစ်တယ်",WritingSystem.Myanmar,true),
            ("ང་ཁྱེར་དགའ་གི",WritingSystem.Tibetan,true)
        ];
        foreach(var item in scripts)
        {
            var actual=Typography.Classify(item.Text);
            if(actual!=item.Expected || Typography.RequiresShaping(actual)!=item.Shaped)
                throw new Exception($"Writing-system classification failed for {item.Text}: {actual}");
        }
        foreach(string input in new[]{
            "[00:01]안녕하세요\n[00:01]你好",
            "[00:01]こんにちは\n[00:01]你好",
            "[00:01]Я люблю тебя\n[00:01]我爱你",
            "[00:01]أحبك\n[00:01]我爱你",
            "[00:01]ฉันรักเธอ\n[00:01]我爱你"})
        {
            var line=Lyrics.Parse(input).Single();
            if(line.Translation!="我爱你" && line.Translation!="你好" || Typography.Classify(line.Text)==WritingSystem.Chinese)
                throw new Exception("Multilingual local bilingual grouping failed: "+input);
        }
        var qq=QqLyrics.ParseResponse(JsonSerializer.SerializeToElement(new {
            lyric="[00:01]너는 나의 봄\n[00:04]사랑해",
            trans="[00:01]你是我的春天\n[00:04]我爱你"}));
        if(qq.Length!=2 || qq[0].Translation!="你是我的春天" || qq[1].Translation!="我爱你" ||
           Bilingual.Missing(new Line(1,"我已经是中文")))
            throw new Exception("Korean translation attachment failed");
        report.Add("Multilingual detection, Korean/Japanese/Cyrillic/RTL/Thai/Indic shaping paths and non-English translation pairing OK");
    }

    private static async Task CheckHub(List<string> report)
    {
        static Line[] Exact() =>
        [
            new(1,"甲",[new Cue("甲",1,1.2)]),new(4,"乙",[new Cue("乙",4,4.2)]),new(8,"丙",[new Cue("丙",8,8.2)])
        ];
        (string Source,LyricsPlatform First)[] routes =
        [
            ("QQMusic.exe",LyricsPlatform.QQMusic),("cloudmusic.exe",LyricsPlatform.NetEase),
            ("kugou.exe",LyricsPlatform.Kugou),("SodaMusic.exe",LyricsPlatform.SodaMusic),
            ("AppleInc.AppleMusicWin",LyricsPlatform.Lrclib),("Spotify.exe",LyricsPlatform.Lrclib),
            ("foobar2000.exe",LyricsPlatform.Lrclib)
        ];
        foreach(var route in routes)
        {
            var calls=new List<LyricsPlatform>();
            var answer=await LyricsHub.Search(new Track("路由","测试",30,"",route.Source),CancellationToken.None,
                fetch:(platform,_,_,_,_)=> {calls.Add(platform);return Task.FromResult(Exact());});
            if(answer.Source!=route.First || !calls.SequenceEqual([route.First]) || answer.Lines.Length!=3)
                throw new Exception("Automatic player routing failed "+route.Source);
        }
        {
            var calls=new List<LyricsPlatform>();
            var answer=await LyricsHub.Search(new Track("覆盖","测试",30,"","QQMusic.exe"),CancellationToken.None,
                fetch:(platform,_,_,_,_)=> {calls.Add(platform);return Task.FromResult(Exact());},selected:LyricsPlatform.Kugou);
            if(answer.Source!=LyricsPlatform.Kugou || !calls.SequenceEqual([LyricsPlatform.Kugou]))
                throw new Exception("Manual platform override failed");
        }
        {
            var calls=new List<LyricsPlatform>();
            var answer=await LyricsHub.Search(new Track("回退","测试",30,"","cloudmusic.exe"),CancellationToken.None,
                fetch:(platform,_,_,_,_)=> {calls.Add(platform);return Task.FromResult(platform==LyricsPlatform.QQMusic?Exact():[]);});
            if(answer.Source!=LyricsPlatform.QQMusic || !calls.SequenceEqual([LyricsPlatform.NetEase,LyricsPlatform.QQMusic]))
                throw new Exception("Empty preferred source fallback failed");
        }
        Line[] baseline=Lyrics.Parse("[00:01.00]甲 乙\n[00:06.00]丙丁\n[00:11.00]甲乙\n[00:16.00]戊己\n[00:21.00]庚辛");
        Line[] words=Lyrics.Parse("[1000,800](1000,200,0)甲(1600,200,0)乙\n[6000,500](6000,500,0)丙丁\n"+
            "[13900,800](13900,800,0)甲乙\n[16000,500](16000,500,0)戊己\n[21000,700](21000,700,0)庚辛");
        {
            var calls=new List<LyricsPlatform>();
            var answer=await LyricsHub.Search(new Track("补全","测试",32,"","cloudmusic.exe"),CancellationToken.None,
                fetch:(platform,_,_,_,_)=> {calls.Add(platform);return Task.FromResult(platform==LyricsPlatform.NetEase?baseline:platform==LyricsPlatform.QQMusic?words:[]);});
            if(answer.Source!=LyricsPlatform.NetEase || !answer.Supplemented || answer.Lines.Count(l=>l.Exact)!=4 ||
               !answer.Lines.Select(l=>l.Text).SequenceEqual(baseline.Select(l=>l.Text)) ||
               !calls.SequenceEqual([LyricsPlatform.NetEase,LyricsPlatform.QQMusic]))
                throw new Exception("Cross-provider timing supplementation failed");
        }
        {
            var calls=new List<LyricsPlatform>();
            var answer=await LyricsHub.Search(new Track("关闭补全","测试",32,"","cloudmusic.exe"),CancellationToken.None,
                crossPlatform:false,fetch:(platform,_,_,_,_)=> {calls.Add(platform);return Task.FromResult(platform==LyricsPlatform.NetEase?baseline:words);});
            if(answer.Source!=LyricsPlatform.NetEase || answer.Supplemented || answer.Lines.Any(l=>l.Exact) ||
               !calls.SequenceEqual([LyricsPlatform.NetEase]))
                throw new Exception("Cross-platform opt-out failed");
        }
        report.Add("LyricsHub routing, manual override, fallback, native text preservation, timed supplementation and opt-out OK");
    }

    internal static async Task<int> Run(bool offline)
    {
        var report=new List<string>();
        try
        {
            var sample=Lyrics.Parse("[offset:+100]\r\n[00:12.4][00:01.02]甲\n[00:06.123]乙\n[ar:xxx]");
            if(sample.Length!=3 || Math.Abs(sample[0].At-.92)>.0001 || Lyrics.Find(sample,0)!=-1 ||
               Lyrics.Find(sample,6.03)!=1 || Lyrics.Find(sample,12.31)!=2 || Lyrics.Find(sample,2)!=0)
                throw new Exception("LRC parsing / seek failed");
            report.Add("LRC, multi-tag, precision, offset, seek OK");
            foreach(string input in new[]{
                "[1000,2500](1000,300,0)甲(2000,400,0)乙",
                "[1000,2500]甲(1000,300)乙(2000,400)",
                "[00:01.00]<00:01.00>甲<00:01.30><00:02.00>乙<00:02.40>"})
            {
                var row=Lyrics.Parse(input).Single();
                var cues=row.ForDisplay(8);
                if(!row.Exact || row.Text!="甲乙" || Math.Abs(cues[0].End-1.3)>.001 ||
                    cues[1].Start!=2 || Math.Abs(cues[1].End-2.4)>.001 || Timing.Lift(cues[0],1.7)!=1 || Timing.Lift(cues[1],1.7)!=0 ||
                    cues.Any(c=>Timing.Lift(c,2.5)!=1) || Timing.Lift(cues[1],2.16)<.9)
                    throw new Exception("Word timing or silent interval failed");
            }
            for(int i=0;i<10;i++)
            {
                double peak=.1675+i*.068;
                if(Timing.Wave(i,10,peak)<.999 || Timing.Wave(i,10,peak+.18)>0 ||
                   Timing.Wave(i,10,peak-.18)>0 || i>0 && Timing.Wave(i-1,10,peak)>.89)
                    throw new Exception("Entry wave failure");
            }
            var pulse=new Cue("甲",2.0,2.44);
            for(int i=0;i<=250;i++)
            {
                var t=1.9+i*.005;
                if(Timing.Lift(pulse,t)>Timing.Lift(pulse,t+.005)) throw new Exception("Lift dropped before next line");
            }
            report.Add("Sequential wave, sustained lift, pauses, text YRC, QRC & enhanced LRC OK");
            CheckQrc(report);
            CheckDecoders(report);
            CheckPlatforms(report);
            CheckLanguages(report);
            await CheckTranslations(report,offline);
            await CheckCrossPlatform(report,offline);
            await CheckHub(report);
            if(offline) return 0;
            var screenshot=await Lyrics.Search(new Track("落 (花开花落日升日没)","唐伯虎Annie",184.5),CancellationToken.None);
            int lineIndex=Lyrics.Find(screenshot,45.3);
            var lyric=screenshot[lineIndex];
            double next=screenshot[lineIndex+1].At;
            var timing=lyric.ForDisplay(next);
            report.Add($"Sample 45.30s: start {lyric.At:F2}s, last cue {timing[^1].Start:F2} - {timing[^1].End:F2}s, rest {next-timing[^1].End:F2}s, next {next:F2}s. Exact={lyric.Exact}");
            if(!lyric.Exact && (timing[^1].Start>45.3 || timing[^1].End>=47 || timing.Any(c=>Timing.Lift(c,47)!=1))) throw new Exception("Rest regression");
            var live=await Lyrics.GetWords("000zi9gH0OEMMu",CancellationToken.None);
            report.Add($"AMLL result: {live.Count(l=>l.Exact)} timed lines");
            if(live.Length==0) throw new Exception("No AMLL data");
            var player=new Player();
            await player.Poll();
            if(player.Song==null) throw new Exception("No QQ Music session");
            var song=player.Song;
            report.Add($"SMTC {song.Length:F2}s at {player.Position:F2}, playing={player.Running}, source={player.SourceAppId}, detected={player.Profile.Name}/{player.Profile.Preferred}");
            var lines=await Lyrics.Search(song,CancellationToken.None);
            await player.Poll();
            report.Add($"QQ result: {lines.Length} lines, {lines.Count(l=>l.Exact)} exact, {lines.Count(l=>l.Translation!=null)} translations, current index {Lyrics.Find(lines,player.Position)}, at {player.Position:F2}");
            if(lines.Length==0) throw new Exception("No matching song");
            return 0;
        }
        catch(Exception e) { report.Add(e.ToString()); return 1; }
        finally { File.WriteAllLines("check.txt",report); }
    }
    internal static void Preview(FrameworkElement panel,Surface art,Line[] lines)
    {
        Directory.CreateDirectory("frames");
        art.Title="玻璃夜色"; art.Artist="浮光"; art.Playing=true; art.Duration=184; art.Theme=2;

        for(int i=0;i<144;i++)
        {
            double sec=i/20d;
            int k=Lyrics.Find(lines,sec);
            double elapsed=sec-lines[k].At;
            art.Position=sec+68; art.SongTime=sec; art.Age=elapsed;
            art.Current=lines[k].Text;
            art.Next=lines[k+1].Text;
            art.Old=k>0?lines[k-1].Text:"";
            art.Mix=k==0?1:1-Math.Pow(1-Math.Clamp(elapsed/.32,0,1),3);
            art.Cues=lines[k].ForDisplay(lines[k+1].At);
            art.InvalidateVisual();
            panel.UpdateLayout();
            Capture(panel,$"frames/{i:D3}.png");
        }
    }
    internal static void CaptureAfterLayout(FrameworkElement panel,string path)
    {
        panel.UpdateLayout();
        Capture(panel,path);
    }
    private static void Capture(FrameworkElement panel,string path)
    {
        var bmp=new RenderTargetBitmap((int)Math.Round((panel.ActualWidth+16)*1.5),(int)Math.Round((panel.ActualHeight+16)*1.5),144,144,PixelFormats.Pbgra32);
        bmp.Render(panel);
        var enc=new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs=File.Create(path);
        enc.Save(fs);
    }
}
