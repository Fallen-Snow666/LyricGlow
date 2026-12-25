using System.Text;
using System.Text.RegularExpressions;

namespace QQMusicLyricGlow;

internal static class Bilingual
{
    private static readonly Regex Han=new(@"[\u3400-\u9fff]");
    private static readonly Regex OtherScript=new(@"[\u3040-\u30ff\uac00-\ud7af]");
    private static readonly Regex Letter=new(@"[\p{L}]");
    private static bool Chinese(string text)=>Han.IsMatch(text) && !OtherScript.IsMatch(text);
    // Any non-Chinese language can use the second line for a Chinese translation:
    // English, Korean, Japanese, Cyrillic, Arabic, Thai and so on. Pure punctuation,
    // numbers and already-Chinese rows are not considered missing a translation.
    internal static bool Translatable(string text)=>Letter.IsMatch(text) && !Chinese(text);
    internal static bool Missing(Line line)=>line.Translation==null && Translatable(line.Text);

    // A bilingual LRC may put either language first at the same timestamp.
    internal static Line Combine(IGrouping<double,Line> group)
    {
        var primary=group.First();
        if(group.Count()==1) return primary;
        var foreign=group.FirstOrDefault(l=>Translatable(l.Text));
        var chinese=group.FirstOrDefault(l=>Chinese(l.Text));
        if(foreign==null || chinese==null || (primary.Exact && !foreign.Exact)) return primary;
        return foreign with {Translation=chinese.Text};
    }

    // Match separate translation tracks inside one provider. Never shift the rest of
    // the song by one line if the provider skipped an intro or a repeated phrase.
    internal static Line[] Attach(Line[] original,Line[] translations)
    {
        if(translations.Length==0) return original;
        var result=(Line[])original.Clone();
        var error=Enumerable.Repeat(double.MaxValue,original.Length).ToArray();
        foreach(var t in translations)
        {
            if(!Chinese(t.Text)) continue;
            int i=Lyrics.Find(original,t.At);
            if(i+1<original.Length && (i<0 || original[i+1].At-t.At<t.At-original[i].At)) i++;
            if(i<0 || !Missing(original[i])) continue;
            double d=Math.Abs(t.At-original[i].At);
            if(d>.25 || d>=error[i]) continue;
            result[i]=original[i] with {Translation=t.Text};
            error[i]=d;
        }
        return result;
    }

    // Match the original text AND the position before transferring another source's translation.
    private static string Key(string text) => Regex.Replace(text.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[^\p{L}\d]","");
    internal static Line[] Copy(Line[] target,Line[] source)
    {
        if(!source.Any(l=>l.Translation!=null)) return target;
        var byText=target.Select((line,index)=>(line,index)).Where(it=>Missing(it.line))
            .ToLookup(it=>Key(it.line.Text),it=>it.index);
        Line[]? result=null;
        int last=-1;
        foreach(var row in source)
        {
            if(row.Translation==null) continue;
            int i=byText[Key(row.Text)].Where(i=>i>last && Math.Abs(target[i].At-row.At)<=1.2)
                .OrderBy(i=>Math.Abs(target[i].At-row.At)).FirstOrDefault(-1);
            if(i<0) continue;
            result??=(Line[])target.Clone();
            result[i]=target[i] with {Translation=row.Translation};
            last=i;
        }
        return result??target;
    }
}
