using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameLocale.MultiFormat;
public enum Format { SmapiJson, MinecraftJavaJson, BedrockLang, UnityCsv }
public sealed record Entry(string Key, string Context, string Source);
public sealed record CsvMapping(string SourceColumn, string TargetColumn, char Delimiter = ',');
public sealed class Document {
    public Format Format {get;}
    public IReadOnlyList<Entry> Entries {get;}
    private readonly Func<IReadOnlyDictionary<string,string>,byte[]> render;
    internal Document(Format format,List<Entry> entries,Func<IReadOnlyDictionary<string,string>,byte[]> render) {
        Format=format; Entries=entries.AsReadOnly(); this.render=render;
    }
    public byte[] Render(IReadOnlyDictionary<string,string> translations) {
        ArgumentNullException.ThrowIfNull(translations);
        var byKey=Entries.ToDictionary(x=>x.Key,StringComparer.Ordinal);
        foreach(var pair in translations) {
            if(!byKey.TryGetValue(pair.Key,out var e) || pair.Value is null) throw new FormatException("Unknown key or null translation.");
            Adapter.ValidateTranslation(e.Source,pair.Value);
        }
        var exact = new Dictionary<string,string>(translations,StringComparer.Ordinal);
        var bytes=render(exact);
        if(bytes.Length>Adapter.MaxBytes)throw new FormatException("Output too large.");
        return bytes;
    }
    public void WriteNew(string sourcePath,string outputPath,IReadOnlyDictionary<string,string> translations) {
        if(string.Equals(Path.GetFullPath(sourcePath),Path.GetFullPath(outputPath),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Input and output must be different.");
        var bytes=Render(translations);
        using var file=new FileStream(outputPath,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        file.Write(bytes);
    }
}
public static class Adapter {
    public const int MaxBytes=8*1024*1024;
    const int MaxEntries=100_000, MaxValue=64*1024, MaxColumns=256;
    static readonly UTF8Encoding Utf8=new(false,true);
    static readonly Regex Tokens=new(@"\{\{[^{}\r\n]+\}\}|\{(?:[A-Za-z_][\w.]*|\d+)(?:[^{}\r\n]*)\}|%(?:\d+\$)?[-+0# ]*\d*(?:\.\d+)?[sdifFgcouxXeE%]|<[/]?[A-Za-z][^<>\r\n]*>|§[0-9A-Za-z]|\\[nrt]|\r\n|[\r\n\t]",RegexOptions.CultureInvariant | RegexOptions.NonBacktracking,TimeSpan.FromSeconds(1));
    static readonly Regex LangKey=new(@"^[A-Za-z0-9_.:/-]+$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    public static Document ReadFile(string path,Format format,CsvMapping? mapping=null) {
        using var f=File.OpenRead(path);
        if(f.Length>MaxBytes)throw new FormatException("Input too large.");
        using var m=new MemoryStream();
        var buf=new byte[8192];
        while(true){int n=f.Read(buf,0,buf.Length);if(n==0)break;if(m.Length+n>MaxBytes)throw new FormatException("Input too large.");m.Write(buf,0,n);}
        return Read(m.ToArray(),format,mapping);
    }
    public static Document Read(byte[] input,Format format,CsvMapping? mapping=null) {
        ArgumentNullException.ThrowIfNull(input);
        if(input.Length>MaxBytes)throw new FormatException("Input too large.");
        var bytes=input.ToArray();
        var hadBom=bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF});
        var data=hadBom?bytes[3..]:bytes;
        string s=Utf8.GetString(data);
        if(s.Contains('\0'))throw new FormatException("NUL not supported.");
        return format switch {
            Format.SmapiJson or Format.MinecraftJavaJson=>Json(data,format,hadBom),
            Format.BedrockLang=>Lang(s,hadBom),
            Format.UnityCsv=>Csv(s,mapping??throw new FormatException("Explicit source and target columns required."),hadBom),
            _=>throw new ArgumentOutOfRangeException(nameof(format))
        };
    }
    internal static IReadOnlyList<(int Index,int Length,string Value)> PlaceholderMatches(string source) => Tokens.Matches(source).Select(m=>(m.Index,m.Length,m.Value)).ToArray();
    internal static void ValidateTranslation(string source,string target) {
        ValidateText(target);
        if(!Tokens.Matches(source).Select(x=>x.Value).SequenceEqual(Tokens.Matches(target).Select(x=>x.Value),StringComparer.Ordinal))
            throw new FormatException("Placeholder sequence changed.");
    }
    static void ValidateText(string s) {
        if(s.Length>MaxValue||s.Contains('\0'))throw new FormatException("Text too large or contains NUL.");
        _=Utf8.GetByteCount(s);
    }
    static void Add(List<Entry> entries,HashSet<string> keys,string key,string context,string value) {
        if(entries.Count>=MaxEntries || string.IsNullOrWhiteSpace(key)||key.Length>1024||key.Any(char.IsControl)||!keys.Add(key))
            throw new FormatException("Invalid or duplicate key.");
        ValidateText(value);entries.Add(new(key,context,value));
    }
    static byte[] WithBom(byte[] b,bool bom) => bom?new byte[]{0xEF,0xBB,0xBF}.Concat(b).ToArray():b;
    static Document Json(byte[] bytes,Format fmt,bool bom) {
        bool smapi=fmt==Format.SmapiJson;
        var options=new JsonReaderOptions{AllowTrailingCommas=smapi,CommentHandling=smapi?JsonCommentHandling.Skip:JsonCommentHandling.Disallow,MaxDepth=2};
        var r=new Utf8JsonReader(bytes,options);
        var entries=new List<Entry>();var keys=new HashSet<string>(smapi?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal);
        var spans=new List<(string key,int start,int end)>();
        if(!r.Read()||r.TokenType!=JsonTokenType.StartObject)throw new FormatException("Flat JSON object required.");
        while(r.Read()&&r.TokenType!=JsonTokenType.EndObject) {
            if(r.TokenType!=JsonTokenType.PropertyName)throw new FormatException("JSON property expected.");
            string key=r.GetString()!;
            if(smapi&&!Regex.IsMatch(key,@"^[A-Za-z0-9_.-]+$",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking))throw new FormatException("Invalid SMAPI key.");
            if(!r.Read()||r.TokenType!=JsonTokenType.String)throw new FormatException("JSON values must be strings.");
            string value=r.GetString()!;
            Add(entries,keys,key,key,value);spans.Add((key,(int)r.TokenStartIndex,(int)r.BytesConsumed));
        }
        if(r.TokenType!=JsonTokenType.EndObject||r.Read())throw new FormatException("JSON object incomplete or trailing data.");
        return new(fmt,entries,map=>{
            using var stream=new MemoryStream();int prev=0;
            foreach(var span in spans)if(map.TryGetValue(span.key,out var value)){
                stream.Write(bytes,prev,span.start-prev);
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(value));prev=span.end;
                if(stream.Length>MaxBytes)throw new FormatException("Output too large.");
            }
            stream.Write(bytes,prev,bytes.Length-prev);
            return WithBom(stream.ToArray(),bom);
        });
    }
    static Document Lang(string s,bool bom) {
        var entries=new List<Entry>();var keys=new HashSet<string>(StringComparer.Ordinal);
        var spans=new List<(string key,int start,int end)>();
        int pos=0;
        while(pos<s.Length) {
            int end=pos;while(end<s.Length&&s[end]!='\r'&&s[end]!='\n')end++;
            string line=s[pos..end];
            if(line.Length!=0&&!line.StartsWith('#')&&!string.IsNullOrWhiteSpace(line)) {
                int eq=line.IndexOf('=');
                if(eq<=0||!LangKey.IsMatch(line[..eq]))throw new FormatException("Invalid Bedrock key.");
                string key=line[..eq];int sep=line.IndexOf("\t#",eq+1,StringComparison.Ordinal);int vEnd=sep<0?line.Length:sep;
                string value=line[(eq+1)..vEnd];
                if(value.Contains('\t')||value.StartsWith(' '))throw new FormatException("Invalid Bedrock value.");
                string comment=sep<0?key:line[(sep+2)..].TrimStart('#',' ');
                Add(entries,keys,key,comment,value);spans.Add((key,pos+eq+1,pos+vEnd));
            }
            pos=end;if(pos<s.Length&&s[pos]=='\r')pos++;if(pos<s.Length&&s[pos]=='\n')pos++;
        }
        return new(Format.BedrockLang,entries,map=>{
            var b=new StringBuilder();int prev=0;
            foreach(var span in spans)if(map.TryGetValue(span.key,out var value)){
                if(value.IndexOfAny(new[]{'\r','\n','\t'})>=0||value.StartsWith(' '))throw new FormatException("Bedrock value must stay on one line.");
                b.Append(s,prev,span.start-prev).Append(value);prev=span.end;
                if(b.Length>MaxBytes)throw new FormatException("Output too large.");
            }
            b.Append(s,prev,s.Length-prev);return WithBom(Utf8.GetBytes(b.ToString()),bom);
        });
    }
    // Limited Unity composite placeholders only; never silently rewrite SmartFormat logic.
    static readonly Regex UnitySimpleToken = new(@"\{(?:[A-Za-z_][A-Za-z0-9_.]*|\d+)(?:,-?\d+)?(?::[A-Za-z]\d{0,2})?\}", RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    static void ValidateUnitySubset(string text) {
        var remaining=UnitySimpleToken.Replace(text,"");
        if(remaining.IndexOfAny(new[]{'{','}'})>=0)
            throw new FormatException("Unsupported nested, escaped-brace or complex Unity Smart String; use a dedicated localization editor.");
    }
    // Strict RFC-style row parser. Raw cell spans make unchanged columns byte-equivalent.
    sealed record Cell(string Value,int Start,int End);
    static List<List<Cell>> Rows(string s,char delimiter) {
        var rows=new List<List<Cell>>();int p=0;
        if(delimiter is not (',' or ';' or '\t'))throw new FormatException("Unsupported separator.");
        if(s.Length==0)throw new FormatException("Empty CSV.");
        while(p<s.Length) {
            if(rows.Count>MaxEntries)throw new FormatException("Too many rows.");
            var row=new List<Cell>();
            while(true){
                if(row.Count>=MaxColumns)throw new FormatException("Too many columns.");
                int start=p;var b=new StringBuilder();
                if(p<s.Length&&s[p]=='"'){
                    p++;bool closed=false;
                    while(p<s.Length){
                        char c=s[p++];if(c=='"'){if(p<s.Length&&s[p]=='"'){b.Append('"');p++;}else{closed=true;break;}}
                        else b.Append(c);
                        if(b.Length>MaxValue)throw new FormatException("CSV cell too large.");
                    }
                    if(!closed)throw new FormatException("Unterminated CSV quote.");
                    if(p<s.Length&&s[p]!=delimiter&&s[p]!='\r'&&s[p]!='\n')throw new FormatException("Data after CSV quote.");
                }else {
                    while(p<s.Length&&s[p]!=delimiter&&s[p]!='\r'&&s[p]!='\n'){
                        if(s[p]=='"')throw new FormatException("Unexpected quote.");b.Append(s[p++]);
                        if(b.Length>MaxValue)throw new FormatException("CSV cell too large.");
                    }
                }
                row.Add(new(b.ToString(),start,p));
                if(p==s.Length)break;
                if(s[p]==delimiter){p++;continue;}
                if(s[p]=='\r'){p++;if(p<s.Length&&s[p]=='\n')p++;}
                else if(s[p]=='\n')p++;
                break;
            }
            rows.Add(row);
        }
        return rows;
    }
    static Document Csv(string s,CsvMapping map,bool bom) {
        var rows=Rows(s,map.Delimiter);var headers=rows[0].Select(x=>x.Value).ToArray();
        if(headers.Any(string.IsNullOrWhiteSpace)||headers.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=headers.Length)
            throw new FormatException("Invalid or duplicate CSV header.");
        int key=Array.IndexOf(headers,"Key"),id=Array.IndexOf(headers,"Id");
        int src=Array.IndexOf(headers,map.SourceColumn), dst=Array.IndexOf(headers,map.TargetColumn);
        if(key<0||src<0||dst<0||src==dst||src==key||dst==key||src==id||dst==id)
            throw new FormatException("Key and distinct explicit source/target language columns required.");
        var entries=new List<Entry>();var keys=new HashSet<string>(StringComparer.Ordinal);var ids=new HashSet<string>(StringComparer.Ordinal);
        var spans=new List<(string key,int start,int end)>();
        foreach(var row in rows.Skip(1)){
            if(row.Count!=headers.Length)throw new FormatException("CSV column count mismatch.");
            if(id>=0&&!string.IsNullOrEmpty(row[id].Value)&&!ids.Add(row[id].Value))throw new FormatException("Duplicate Id.");
            var k=row[key].Value;ValidateUnitySubset(row[src].Value);Add(entries,keys,k,k,row[src].Value);spans.Add((k,row[dst].Start,row[dst].End));
        }
        return new(Format.UnityCsv,entries,translations=>{
            var b=new StringBuilder();int prev=0;
            foreach(var span in spans)if(translations.TryGetValue(span.key,out var value)){
                ValidateUnitySubset(value);var trimmed=value.TrimStart();
                if(trimmed.Length>0&&"=+-@".Contains(trimmed[0])||value.StartsWith('\t')||value.StartsWith('\r')||value.StartsWith('\n'))
                    throw new FormatException("Formula-looking translation rejected.");
                b.Append(s,prev,span.start-prev).Append('"').Append(value.Replace("\"","\"\"")).Append('"');prev=span.end;
                if(b.Length>MaxBytes)throw new FormatException("Output too large.");
            }
            b.Append(s,prev,s.Length-prev);return WithBom(Utf8.GetBytes(b.ToString()),bom);
        });
    }
}
