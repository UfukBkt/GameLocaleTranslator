using System.Net;
using System.Text;
using System.Text.Json;
using GameLocaleTranslator.Translators;
namespace GameLocaleTranslator.Tests;
public sealed class ContextProviderTests
{
 private sealed class Tap : HttpMessageHandler
 {
  public string Request="";private readonly string _response;public Tap(string response)=>_response=response;
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){Request=await req.Content!.ReadAsStringAsync(ct);return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{message=new{content=_response}}),Encoding.UTF8,"application/json")};}
 }
 [Fact] public async Task LocalStructuredContextAndThinkingFlag()
 {
  var tap=new Tap("{\"translations\":[\"Aç\",\"Açık\"]}");using var http=new HttpClient(tap);ITextTranslator provider=new OllamaTranslator(httpClient:http);
  var result=await provider.TranslateBatchAsync(new List<LocalTranslationInput>{new("Open","button_action"),new("Open","door_state",1)});
  Assert.Equal(new[]{"Aç","Açık"},result);using var request=JsonDocument.Parse(tap.Request);Assert.False(request.RootElement.GetProperty("think").GetBoolean());var shape=request.RootElement.GetProperty("format").GetProperty("properties").GetProperty("translations");Assert.Equal(2,shape.GetProperty("minItems").GetInt32());Assert.Equal(2,shape.GetProperty("maxItems").GetInt32());
  using var data=JsonDocument.Parse(request.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!);var e=data.RootElement.GetProperty("source_entries");Assert.Equal("button_action",e[0].GetProperty("msgctxt").GetString());Assert.Equal("Open",e[1].GetProperty("msgid").GetString());Assert.Equal(1,e[1].GetProperty("plural_index").GetInt32());
 }
 [Fact] public async Task LocalContextMismatchFailsClosed()
 {
  var tap=new Tap("{\"translations\":[\"Aç\"]}");using var http=new HttpClient(tap);ITextTranslator provider=new OllamaTranslator(httpClient:http);
  await Assert.ThrowsAsync<InvalidOperationException>(()=>provider.TranslateBatchAsync(new List<LocalTranslationInput>{new("Open","button"),new("Open","state")}));
 }
 [Fact] public async Task OtherModelUsesDefaultThinking()
 {
  var tap=new Tap("{\"translations\":[\"Aç\"]}");using var http=new HttpClient(tap);var provider=new OllamaTranslator(model:"other-local",httpClient:http);await provider.TranslateBatchAsync(new List<string>{"Open"});using var request=JsonDocument.Parse(tap.Request);Assert.Equal(JsonValueKind.Null,request.RootElement.GetProperty("think").ValueKind);
 }
 [Fact] public async Task KeyedLocalResponseMatchesExactIdAndOrder()
 {
  var tap=new Tap("{\"translations\":[{\"id\":\"menu.open\",\"text\":\"Aç\"},{\"id\":\"door.state\",\"text\":\"Açık\"}]}");using var http=new HttpClient(tap);var provider=new OllamaTranslator(httpClient:http);
  var result=await provider.TranslateBatchAsync(new List<LocalTranslationInput>{new("Open","button",null,"menu.open"),new("Open","state",null,"door.state")});Assert.Equal(new[]{"Aç","Açık"},result);using var req=JsonDocument.Parse(tap.Request);var items=req.RootElement.GetProperty("format").GetProperty("properties").GetProperty("translations").GetProperty("items");Assert.Equal("object",items.GetProperty("type").GetString());Assert.Equal("menu.open",items.GetProperty("properties").GetProperty("id").GetProperty("enum")[0].GetString());
 }
 [Theory][InlineData("{\"translations\":[{\"id\":\"wrong\",\"text\":\"Aç\"}]}")][InlineData("{\"translations\":[{\"id\":\"k\",\"text\":\"Aç\",\"extra\":1}]}")][InlineData("{\"translations\":[\"Aç\"]}")]
 public async Task KeyedLocalRejectsWrongIdsAndShape(string raw){var tap=new Tap(raw);using var http=new HttpClient(tap);var provider=new OllamaTranslator(httpClient:http);await Assert.ThrowsAsync<InvalidOperationException>(()=>provider.TranslateBatchAsync(new List<LocalTranslationInput>{new("Open","button",null,"k")}));}
}