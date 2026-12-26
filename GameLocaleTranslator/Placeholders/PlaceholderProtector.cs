using System.Text.RegularExpressions;
namespace GameLocaleTranslator.Placeholders;
public sealed class PlaceholderProtector
{
    private readonly Dictionary<string,string> _placeholders = new(StringComparer.Ordinal);
    private readonly Dictionary<string,int> _expected = new(StringComparer.Ordinal);
    private static readonly Regex Pattern = new(@"%%|%(?:(?:\d+\$)?[-+0#]*\d*(?:\.\d+)?[diuoxXfFeEgGaAcspn])|\{(?:[^{}]+)\}|\\[ntr]|\r\n|[\r\n\t]", RegexOptions.Compiled|RegexOptions.CultureInvariant);
    private static readonly Regex Token = new(@"__PH_\d+__", RegexOptions.Compiled|RegexOptions.CultureInvariant);
    public string Protect(string text)
    {
        if(_expected.Count!=0)throw new InvalidOperationException("Use a new placeholder protector for each entry.");
        if(Token.IsMatch(text))throw new InvalidOperationException("Reserved placeholder sequence in input.");
        return Pattern.Replace(text,m=>{
            if(!_placeholders.TryGetValue(m.Value,out var key)){key=$"__PH_{_placeholders.Count}__";_placeholders[m.Value]=key;_expected[key]=0;}
            _expected[key]++;return key;
        });
    }
    public string Restore(string text)
    {
        var actual=Token.Matches(text).Select(m=>m.Value).GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());
        if(actual.Count!=_expected.Count||_expected.Any(pair=>!actual.TryGetValue(pair.Key,out int count)||count!=pair.Value))throw new InvalidOperationException("Translation changed placeholders; entry not saved.");
        // Reject newly invented raw placeholders as well as missing/extra protected tokens.
        if(Pattern.IsMatch(Token.Replace(text,"")))throw new InvalidOperationException("Translation introduced a raw placeholder; entry not saved.");
        return Token.Replace(text,m=>_placeholders.First(p=>p.Value==m.Value).Key);
    }
    public static bool SameStructure(string source,string translation)
    {
        static Dictionary<string,int> Counts(string s)=>Pattern.Matches(s).Select(m=>m.Value).GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());
        var a=Counts(source);var b=Counts(translation);return a.Count==b.Count&&a.All(x=>b.TryGetValue(x.Key,out int n)&&n==x.Value);
    }
    public IReadOnlyDictionary<string,string> GetMappings()=>_placeholders;
}