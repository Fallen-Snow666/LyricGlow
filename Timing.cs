using System.Globalization;
using System.Text.RegularExpressions;
using Lyricify.Lyrics.Parsers;

namespace QQMusicLyricGlow;

// Seconds on the song timeline, including silent intervals between syllables.
internal readonly record struct Cue(string Glyph, double Start, double End);
internal sealed record Line(double At, string Text, Cue[]? Timings=null)
{
    public string? Translation {get;init;}
    public bool Exact => Timings is {Length:>0};
    public Cue[] ForDisplay(double next)
    {
        if (Exact) return Timings!;
        var glyphs = Timing.Elements(Text);
        if (glyphs.Length==0) return [];
        // Estimate a phrase from its number of syllables, never stretch it through a long rest.
        double[] weight=glyphs.Select(g=>string.IsNullOrWhiteSpace(g) ? .26 :
            char.IsPunctuation(g,0) ? .38 : g[0]<128 ? .4 : 1.0).ToArray();
        double beats=weight.Sum();
        double gap=Math.Max(.08,next-At);
        double length=Math.Min(gap-Math.Min(.16,gap*.07),Math.Clamp(beats*.435+.27,.48,8.0));
        weight[^1]+=.60;
        double step=length/weight.Sum();
        var result=new Cue[glyphs.Length];
        double t=At;
        for(int i=0;i<glyphs.Length;i++)
        {
            var start=t;
            t+=step*weight[i];
            result[i]=new(glyphs[i],start,t);
        }
        return result;
    }
}

internal static class Timing
{
    public static string[] Elements(string text)
    {
        var it=StringInfo.GetTextElementEnumerator(text);
        var result=new List<string>();
        while(it.MoveNext()) result.Add(it.GetTextElement());
        return result.ToArray();
    }
    // Optional entry wave for unsung glyphs only.
    public static double Wave(int i,int count,double age)
    {
        double u=(age-i*Math.Min(.068,.66/Math.Max(1,count-1)))/.335;
        return u<=0||u>=1 ? 0 : Math.Pow(Math.Sin(Math.PI*u),1.7);
    }
    public static double Lift(Cue c,double time)
    {
        if (time<c.Start) return 0;
        if (time>=c.End) return 1;
        double u=Math.Clamp((time-c.Start)/Math.Min(.19,c.End-c.Start),0,1);
        return u*u*(3-2*u);
    }
    private static readonly Regex Word = new(@"^\s*\[([0-9]{1,9}),([0-9]{1,9})\]");
    private static readonly Regex Yrc = new(@"\((\d{1,9}),(\d{1,9}),\d+\)");
    private static readonly Regex Qrc = new(@"\([0-9]+,[0-9]+\)");
    private static readonly Regex Enhanced = new(@"<(\d{1,4}):([0-5]?\d)(?:[.:](\d{1,3}))?>");
    private static double Ms(string s) => int.Parse(s,CultureInfo.InvariantCulture)/1000d;
    private static double At(Match m) => int.Parse(m.Groups[1].Value)*60+int.Parse(m.Groups[2].Value)+Ms(m.Groups[3].Value.PadRight(3,'0'));
    internal static void Append(List<Cue> cues,string word,double start,double end)
    {
        if(word.Length==0 || word.Length>1024 || end<start) return;
        var chars=Elements(word);
        double step=(end-start)/chars.Length;
        for(int i=0;i<chars.Length;i++) cues.Add(new(chars[i],start+step*i,start+step*(i+1)));
    }
    internal static Line? Build(List<Cue> cues)
    {
        while(cues.Count>0 && string.IsNullOrWhiteSpace(cues[^1].Glyph)) cues.RemoveAt(cues.Count-1);
        int first=cues.FindIndex(c=>!string.IsNullOrWhiteSpace(c.Glyph));
        if(first<0 || cues.Count>1024) return null;
        cues.RemoveRange(0,first);
        for(int i=1;i<cues.Count;i++) if(cues[i].Start<cues[i-1].Start) return null;
        return new(cues[0].Start,string.Concat(cues.Select(c=>c.Glyph)),cues.ToArray());
    }
    public static Line? ParseRow(string row,double offset)
    {
        var stamp=Word.Match(row);
        if(!stamp.Success) return null;
        string words=row[(stamp.Index+stamp.Length)..];
        var cues=new List<Cue>();
        var matches=Yrc.Matches(words);
        if(matches.Count==0)
            return ParseQrc(row,words,Ms(stamp.Groups[1].Value)-offset,offset);
        for(int i=0;i<matches.Count;i++)
        {
            var m=matches[i];
            int a=m.Index+m.Length;
            int b=i+1<matches.Count ? matches[i+1].Index : words.Length;
            double start=Ms(m.Groups[1].Value)-offset;
            Append(cues,words[a..b],start,start+Ms(m.Groups[2].Value));
        }
        return Build(cues);
    }
    private static Line? ParseQrc(string row,string words,double at,double offset)
    {
        // QQ uses absolute milliseconds after each syllable. Never stretch a cue into a rest.
        string text=Qrc.Replace(words,"").Trim();
        if(text.Length is 0 or >1024 || text=="//") return null;
        var estimate=new Line(at,text);
        if(!words.TrimEnd().EndsWith(')') || !Qrc.IsMatch(words)) return estimate;
        var cues=new List<Cue>();
        try
        {
            var line=QrcParser.ParseLyricsLine(row);
            if(line?.Syllables==null) return estimate;
            foreach(var syllable in line.Syllables)
            {
                if(syllable.EndTime<syllable.StartTime) return estimate;
                double start=syllable.StartTime/1000d-offset, end=syllable.EndTime/1000d-offset;
                var word=syllable.Text;
                // A trailing separator in e.g. "blue (1000,400)" has no singing time.
                int left=word.Length-word.TrimStart().Length;
                for(int i=0;i<left;i++) cues.Add(new(word[i].ToString(),start,start));
                int right=word.TrimEnd().Length;
                if(right>left) Append(cues,word[left..right],start,end);
                for(int i=Math.Max(left,right);i<word.Length;i++) cues.Add(new(word[i].ToString(),end,end));
            }
        }
        catch(OverflowException) { return estimate; }
        catch(FormatException) { return estimate; }
        var result=Build(cues);
        if(result==null || result.Text!=text || !cues.Any(c=>c.End>c.Start)) return estimate;
        return result with {At=Math.Min(at,result.At)};
    }
    public static Line? ParseEnhanced(string text,double at,double offset)
    {
        var marks=Enhanced.Matches(text);
        if(marks.Count==0) return null;
        double start=at;
        int from=0;
        var cues=new List<Cue>();
        foreach(Match m in marks)
        {
            double end=At(m)-offset;
            Append(cues,text[from..m.Index],start,end);
            start=end;
            from=m.Index+m.Length;
        }
        if (from<text.Length) Append(cues,text[from..],start,start+.42);
        return Build(cues);
    }
}
