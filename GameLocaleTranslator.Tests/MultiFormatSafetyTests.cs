using GameLocale.MultiFormat;
using GameLocaleTranslator.MultiFormat;
using GameLocaleTranslator.Translators;
using System.Text;
namespace GameLocaleTranslator.Tests;
public sealed class MultiFormatSafetyTests:IDisposable {
 readonly DirectoryInfo d=Directory.CreateTempSubdirectory("glt-multi-safety-");
 sealed class Mock(Func<LocalTranslationInput,string> fn):ITextTranslator{
  public List<LocalTranslationInput> Seen=new();
  public Task<List<string>> TranslateBatchAsync(List<string> x,CancellationToken ct=default)=>throw new Exception("structured required");
  public Task<List<string>> TranslateBatchAsync(List<LocalTranslationInput> x,CancellationToken ct=default){Seen.AddRange(x);return Task.FromResult(x.Select(fn).ToList());}
 }
 string F(string n,string s){var p=Path.Combine(d.FullName,n);File.WriteAllText(p,s,new UTF8Encoding(false));return p;}
 string O(string n)=>Path.Combine(d.FullName,n);
 [Fact]public async Task DecodedAndLiteralEscapesPreserved(){
 var p=F("a.json","{\"k\":\"Hello\\nSave\\tAgain\\r\\nDone\\\\nEnd\"}");var o=O("b.json");var m=new Mock(x=>x.Text.Replace("Hello","Merhaba").Replace("Save","Kaydet").Replace("\n","").Replace("\t",""));await MultiFormatTranslationPipeline.TranslateNewAsync(p,o,Format.MinecraftJavaJson,null,m,2);
 Assert.Equal("Hello__GLTPH_0__Save__GLTPH_1__Again__GLTPH_2__Done__GLTPH_3__End",m.Seen.Single().Text);Assert.Equal("Merhaba\nKaydet\tAgain\r\nDone\\nEnd",Adapter.ReadFile(o,Format.MinecraftJavaJson).Entries.Single().Source);
 }
 [Fact]public async Task RemovedNewlineTokenRejects(){
 var p=F("a.json","{\"k\":\"Hello\\nSave\"}");var o=O("b.json");var m=new Mock(x=>x.Text.Replace("__GLTPH_0__",""));await Assert.ThrowsAsync<FormatException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(p,o,Format.MinecraftJavaJson,null,m,2));Assert.False(File.Exists(o));
 }
 [Theory][InlineData("{count:plural:one apple|{} apples}")][InlineData("{count:plural:one apple|many apples}")][InlineData("{{escaped}}")][InlineData("{person:choose(Male|Female):his|her}")][InlineData("{unclosed")]
 public async Task ComplexUnitySmartStringRejectedBeforeModel(string value){
 var p=F("a.csv","Key,Id,English(en),Turkish(tr)\r\nk,1,\""+value+"\",\r\n");var o=O("b.csv");var m=new Mock(x=>x.Text);await Assert.ThrowsAsync<FormatException>(()=>MultiFormatTranslationPipeline.TranslateNewAsync(p,o,Format.UnityCsv,new("English(en)","Turkish(tr)"),m,2));Assert.Empty(m.Seen);Assert.False(File.Exists(o));
 }
 [Fact]public async Task SimpleUnityFormattingStillWorks(){
 var p=F("a.csv","Key,Id,English(en),Turkish(tr)\r\nk,1,\"Hello {player.name} {0:N2} {1,-10}\",\r\n");var o=O("b.csv");var m=new Mock(x=>x.Text.Replace("Hello","Merhaba"));await MultiFormatTranslationPipeline.TranslateNewAsync(p,o,Format.UnityCsv,new("English(en)","Turkish(tr)"),m,2);Assert.Contains("Merhaba {player.name} {0:N2} {1,-10}",File.ReadAllText(o));
 }
 public void Dispose(){foreach(var f in d.EnumerateFiles())f.Delete();d.Delete();}
}