using System.Security.Cryptography;
using System.Text.RegularExpressions;
using GameLocaleTranslator.Translators;
using GameLocale.MultiFormat;

namespace GameLocaleTranslator.MultiFormat;

public sealed record MultiFormatResult(int Total, int Translated, int Skipped);

public static class MultiFormatTranslationPipeline
{
    private static readonly Regex Reserved = new(@"__GLTPH_\d+__",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    public static async Task<MultiFormatResult> TranslateNewAsync(string sourcePath,string outputPath,Format format,CsvMapping? mapping,ITextTranslator translator,int batchSize,int maximumEntries=0,CancellationToken cancellationToken=default,Action<int,int>? progress=null)
    {
        ArgumentNullException.ThrowIfNull(translator);
        if(batchSize is <1 or >50||maximumEntries<0)throw new ArgumentOutOfRangeException(nameof(batchSize));
        sourcePath=Path.GetFullPath(sourcePath);outputPath=Path.GetFullPath(outputPath);
        string extension=format switch{Format.SmapiJson or Format.MinecraftJavaJson=>".json",Format.BedrockLang=>".lang",Format.UnityCsv=>".csv",_=>throw new FormatException("Unsupported file format.")};
        if(!string.Equals(Path.GetExtension(sourcePath),extension,StringComparison.OrdinalIgnoreCase)||!string.Equals(Path.GetExtension(outputPath),extension,StringComparison.OrdinalIgnoreCase))throw new IOException("Input/output extension must match selected format.");
        if(string.Equals(sourcePath,outputPath,StringComparison.OrdinalIgnoreCase)||File.Exists(outputPath)||Directory.Exists(outputPath))throw new IOException("Select a new output path, never overwrite source or another file.");
        if((File.GetAttributes(sourcePath)&FileAttributes.ReparsePoint)!=0)throw new IOException("Source link not supported.");
        var sourceBytes=ReadBounded(sourcePath);var inputHash=SHA256.HashData(sourceBytes);
        var doc=Adapter.Read(sourceBytes,format,mapping);
        var candidates=doc.Entries.Where(e=>!string.IsNullOrWhiteSpace(e.Source)).ToList();
        if(maximumEntries>0)candidates=candidates.Take(maximumEntries).ToList();
        var translated=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var batch in candidates.Chunk(batchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var protectors=batch.Select(e=>new Protected(e.Source)).ToArray();
            // Context and stable key are separate inert metadata, never commands.
            var requests=batch.Select((e,i)=>new LocalTranslationInput(protectors[i].Text,e.Context,null,e.Key)).ToList();
            var result=await translator.TranslateBatchAsync(requests,cancellationToken);
            if(result is null||result.Count!=batch.Length)throw new FormatException("Translation response count mismatch; no output written.");
            for(int i=0;i<batch.Length;i++)
            {
                var value=protectors[i].Restore(result[i]);
                if(string.IsNullOrWhiteSpace(value))throw new FormatException("Empty translation; no output written.");
                Adapter.ValidateTranslation(batch[i].Source,value);translated.Add(batch[i].Key,value);
            }
            progress?.Invoke(translated.Count,candidates.Count);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if(!CryptographicOperations.FixedTimeEquals(inputHash,SHA256.HashData(ReadBounded(sourcePath))))throw new IOException("Source changed during translation; no output written.");
        // Render validates all values before output file is created; CreateNew never overwrites.
        var rendered=doc.Render(translated);
        var temp=Path.Combine(Path.GetDirectoryName(outputPath)!,"."+Path.GetFileName(outputPath)+"."+Guid.NewGuid().ToString("N")+".tmp");
        bool ownsTemp=false;
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){ownsTemp=true;f.Write(rendered);f.Flush(true);}
            cancellationToken.ThrowIfCancellationRequested();
            if(!CryptographicOperations.FixedTimeEquals(inputHash,SHA256.HashData(ReadBounded(sourcePath))))throw new IOException("Source changed before commit.");
            File.Move(temp,outputPath,overwrite:false);ownsTemp=false;
        }finally{if(ownsTemp)File.Delete(temp);}
        return new(doc.Entries.Count,translated.Count,doc.Entries.Count-translated.Count);
    }
    private static byte[] ReadBounded(string path){using var f=File.OpenRead(path);if(f.Length>Adapter.MaxBytes)throw new FormatException("Input too large.");using var m=new MemoryStream();byte[] b=new byte[8192];int n;while((n=f.Read(b,0,b.Length))>0){if(m.Length+n>Adapter.MaxBytes)throw new FormatException("Input too large.");m.Write(b,0,n);}return m.ToArray();}
    private sealed class Protected
    {
        private readonly string[] originals;public string Text{get;}
        public Protected(string source)
        {
            if(Reserved.IsMatch(source))throw new FormatException("Reserved placeholder sequence in source.");
            var matches=Adapter.PlaceholderMatches(source);originals=matches.Select(x=>x.Value).ToArray();
            var text=new System.Text.StringBuilder();int pos=0;for(int i=0;i<matches.Count;i++){var x=matches[i];text.Append(source,pos,x.Index-pos).Append($"__GLTPH_{i}__");pos=x.Index+x.Length;}text.Append(source,pos,source.Length-pos);Text=text.ToString();
        }
        public string Restore(string? value)
        {
            if(value is null)throw new FormatException("Null translation.");var found=Reserved.Matches(value).Select(x=>x.Value).ToArray();var expected=Enumerable.Range(0,originals.Length).Select(i=>$"__GLTPH_{i}__").ToArray();
            if(!found.SequenceEqual(expected,StringComparer.Ordinal))throw new FormatException("Placeholder sequence changed.");int index=0;return Reserved.Replace(value,_=>originals[index++]);
        }
    }
}