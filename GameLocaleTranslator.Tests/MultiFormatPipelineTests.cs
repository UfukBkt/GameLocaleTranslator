using GameLocale.MultiFormat;
using GameLocaleTranslator.MultiFormat;
using GameLocaleTranslator.Translators;
using System.Text;
namespace GameLocaleTranslator.Tests;
public sealed class MultiFormatPipelineTests:IDisposable
{
 private readonly DirectoryInfo _d=Directory.CreateTempSubdirectory("gl-multi-synthetic-");
 private sealed class Mock: ITextTranslator
 {
  public List<LocalTranslationInput> Seen=new();private readonly Func<List<LocalTranslationInput>,List<string>> fn;
  public Mock(Func<List<LocalTranslationInput>,List<string>> fn)=>this.fn=fn;
  public Task<List<string>> TranslateBatchAsync(List<string> texts,CancellationToken ct=default)=>throw new Exception("Structured route required");
  public Task<List<string>> TranslateBatchAsync(List<LocalTranslationInput> entries,CancellationToken ct=default){Seen.AddRange(entries);return Task.FromResult(fn(entries));}
 }
 private static Mock Good()=>new(e=>e.Select(x=>x.Text.Replace("Hello","Merhaba").Replace("Save","Kaydet").Replace("Open","Aç")).ToList());
 private string F(string n,string text){string p=Path.Combine(_d.FullName,n);File.WriteAllText(p,text,new UTF8Encoding(false));return p;}
 private string O(string n)=>Path.Combine(_d.FullName,n);
 [Fact]public async Task SmapiContextAndComments(){var input="{\r\n// note\r\n\"greet\":\"Hello {{name}}\",\r\n\"save\":\"Save\",\r\n}";var src=F("source.json",input);var dst=O("result.json");var mock=Good();var r=await MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.SmapiJson,null,mock,1);Assert.Equal(2,r.Translated);Assert.Equal("greet",mock.Seen[0].Key);Assert.Equal("greet",mock.Seen[0].Context);Assert.Equal("Hello __GLTPH_0__",mock.Seen[0].Text);Assert.Contains("// note",File.ReadAllText(dst));Assert.Equal("Merhaba {{name}}",Adapter.ReadFile(dst,Format.SmapiJson).Entries[0].Source);Assert.Equal(input,File.ReadAllText(src));}
 [Fact]public async Task JavaKeysAndOrder(){var src=F("s.json","{\"menu.open\":\"Open\",\"menu.save\":\"Save\"}");var dst=O("d.json");var mock=Good();await MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.MinecraftJavaJson,null,mock,2);var e=Adapter.ReadFile(dst,Format.MinecraftJavaJson).Entries;Assert.Equal(new[]{"menu.open","menu.save"},e.Select(x=>x.Key));Assert.Equal(new[]{"Aç","Kaydet"},e.Select(x=>x.Source));}
 [Fact]public async Task BedrockCommentAndLineEndings(){string input="# header\r\ngreet=Hello <name>\t### NPC\r\nsave=Save\r\n";var src=F("s.lang",input);var dst=O("d.lang");var mock=Good();await MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.BedrockLang,null,mock,2);Assert.Equal("NPC",mock.Seen[0].Context);Assert.Equal("greet",mock.Seen[0].Key);Assert.Equal(input.Replace("Hello","Merhaba").Replace("Save","Kaydet"),File.ReadAllText(dst));}
 [Fact]public async Task UnityOnlyTargetCells(){var src=F("s.csv","Key,Id,English(en),Turkish(tr),French(fr)\r\ngreet,1,Hello {0},,Bonjour\r\nsave,2,Save,old,Garder\r\n");var dst=O("d.csv");await MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.UnityCsv,new("English(en)","Turkish(tr)"),Good(),2);Assert.Equal("Key,Id,English(en),Turkish(tr),French(fr)\r\ngreet,1,Hello {0},\"Merhaba {0}\",Bonjour\r\nsave,2,Save,\"Kaydet\",Garder\r\n",File.ReadAllText(dst));}
 [Theory][InlineData(0)][InlineData(2)]public async Task MissingExtraResponseRejected(int n){var src=F("s.json","{\"k\":\"Hello\"}");var dst=O("d.json");await Assert.ThrowsAsync<FormatException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.MinecraftJavaJson,null,new Mock(_=>Enumerable.Repeat("Merhaba",n).ToList()),2));Assert.False(File.Exists(dst));}
 [Fact]public async Task PlaceholderLossRejected(){var src=F("s.json","{\"k\":\"Hello {name}\"}");var dst=O("d.json");await Assert.ThrowsAsync<FormatException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.MinecraftJavaJson,null,new Mock(_=>["Merhaba"]),2));Assert.False(File.Exists(dst));}
 [Fact]public async Task SourceAndExistingOutputNeverOverwrite(){var src=F("s.json","{\"k\":\"Hello\"}");var dst=F("d.json","keep");await Assert.ThrowsAsync<IOException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,src,Format.MinecraftJavaJson,null,Good(),2));await Assert.ThrowsAsync<IOException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.MinecraftJavaJson,null,Good(),2));Assert.Equal("keep",File.ReadAllText(dst));}
 [Fact]public async Task UnsupportedFormatAndWrongExtensionReject(){var src=F("s.json","{\"k\":\"Hello\"}");var dst=O("d.json");await Assert.ThrowsAsync<FormatException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,(Format)99,null,Good(),2));await Assert.ThrowsAsync<IOException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,O("d.lang"),Format.MinecraftJavaJson,null,Good(),2));}
 [Fact]public async Task SourceMutationStopsCommit(){var src=F("s.json","{\"k\":\"Hello\"}");var dst=O("d.json");await Assert.ThrowsAsync<IOException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.MinecraftJavaJson,null,new Mock(e=>{File.WriteAllText(src,"{\"k\":\"Changed\"}");return ["Merhaba"];}),2));Assert.False(File.Exists(dst));}
 [Fact]public async Task ExplicitPartialPreservesUnselected(){var src=F("s.json","{\"a\":\"Hello\",\"b\":\"Save\"}");var dst=O("d.json");var r=await MultiFormatTranslationPipeline.TranslateNewAsync(src,dst,Format.MinecraftJavaJson,null,Good(),2,1);Assert.Equal(1,r.Translated);Assert.Equal(1,r.Skipped);Assert.Equal("Save",Adapter.ReadFile(dst,Format.MinecraftJavaJson).Entries[1].Source);}
 public void Dispose(){foreach(var f in _d.EnumerateFiles())f.Delete();_d.Delete();}
}