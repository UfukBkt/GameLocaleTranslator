using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace GameLocale.ProviderAdapters;
public enum Provider { LMStudio,LlamaCpp,OpenAI,Claude }
public sealed record Entry(string Id,string Source,string Context="",int? PluralIndex=null);
public sealed record Result(string Id,string Text);
public sealed record CanonicalProtocol(string Instruction,string UserDataJson,JsonElement JsonSchema,Func<string,IReadOnlyList<string>> Parse);

public sealed class Consent {
 readonly Provider p;readonly string hash;int used;
 private Consent(Provider p,string hash){this.p=p;this.hash=hash;}
 public static Consent FromConfirmedUserAction(Provider p,string model,string from,string to,IReadOnlyList<Entry> entries,CanonicalProtocol protocol){if(p is not (Provider.OpenAI or Provider.Claude))throw new ArgumentException();return new(p,Hash(model,from,to,entries,protocol));}
 internal bool Consume(Provider p,string m,string f,string t,IReadOnlyList<Entry> e,CanonicalProtocol protocol)=>this.p==p&&hash==Hash(m,f,t,e,protocol)&&Interlocked.Exchange(ref used,1)==0;
 static string Hash(string model,string from,string to,IReadOnlyList<Entry> entries,CanonicalProtocol protocol)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{model,from,to,entries,protocol.Instruction,protocol.UserDataJson,protocol.JsonSchema})));
}
public sealed class Adapter : IDisposable {
 const int Limit=4*1024*1024;
 readonly Provider p;readonly Uri origin;readonly string? token;readonly HttpClient http;readonly int seconds;
 bool Cloud=>p is Provider.OpenAI or Provider.Claude;
 public static Adapter Local(Provider p,int port,string? token=null,int seconds=90)=>new(p,port,token,seconds,new SocketsHttpHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false,Credentials=null,ConnectTimeout=TimeSpan.FromSeconds(10),AutomaticDecompression=DecompressionMethods.None},false);
 internal static Adapter Mock(Provider p,int port,string? token,HttpMessageHandler h,int seconds=3)=>new(p,port,token,seconds,h,true);
 Adapter(Provider p,int port,string? token,int seconds,HttpMessageHandler h,bool mock){
   if(!Enum.IsDefined(p)||seconds is <1 or >180)throw new ArgumentException("Provider/timeout invalid.");
   this.p=p;this.seconds=seconds;
   if(Cloud){if(!mock||string.IsNullOrWhiteSpace(token))throw new InvalidOperationException("Cloud candidate mock-only and provider key required.");origin=new(p==Provider.OpenAI?"https://api.openai.com/":"https://api.anthropic.com/");}
   else{if(port is <1 or >65535)throw new ArgumentException("Invalid port.");origin=new($"http://127.0.0.1:{port}/");}
   if(token is not null&&(token.Length>4096||token.Any(c=>char.IsControl(c)||char.IsWhiteSpace(c))))throw new ArgumentException("Invalid token.");
   this.token=token;http=new(h,true){Timeout=Timeout.InfiniteTimeSpan};
 }
 static void Check(string s,int max,bool blank=false){if(s is null||s.Length>max||(!blank&&string.IsNullOrWhiteSpace(s))||s.Contains('\0'))throw new ArgumentException("Invalid field.");}
 static void Model(string s){Check(s,512);if(s.Any(char.IsControl))throw new ArgumentException("Invalid model.");}
 public async Task<IReadOnlyList<string>> ModelsAsync(CancellationToken ct=default){
   if(Cloud)throw new InvalidOperationException("Cloud model list disabled.");
   using var doc=await Send(HttpMethod.Get,"v1/models",null,ct);
   var a=Get(doc.RootElement,"data");if(a.ValueKind!=JsonValueKind.Array||a.GetArrayLength()>1024)throw Bad();
   var ids=new List<string>();var set=new HashSet<string>(StringComparer.Ordinal);
   foreach(var row in a.EnumerateArray()){string m=Text(row,"id");Model(m);if(!set.Add(m))throw Bad();ids.Add(m);}return ids.AsReadOnly();
 }
 public async Task<IReadOnlyList<Result>> TranslateAsync(string model,string from,string to,IReadOnlyList<Entry> entries,CanonicalProtocol protocol,Consent? consent=null,CancellationToken ct=default){
   Model(model);Check(from,64);Check(to,64);if(from==to||from.Any(char.IsControl)||to.Any(char.IsControl))throw new ArgumentException("Language pair invalid.");
   var batch=entries?.ToArray()??throw new ArgumentNullException(nameof(entries));if(batch.Length is <1 or >64)throw new ArgumentException("Batch size.");
   var seen=new HashSet<string>(StringComparer.Ordinal);
   foreach(var e in batch){if(e is null)throw new ArgumentException();Check(e.Id,1024);Check(e.Source,16384);Check(e.Context,4096,true);if(!seen.Add(e.Id)||e.Id.Any(char.IsControl)||e.PluralIndex<0)throw new ArgumentException("Invalid entry.");}
   ArgumentNullException.ThrowIfNull(protocol);Check(protocol.Instruction,65536);Check(protocol.UserDataJson,Limit);if(protocol.JsonSchema.ValueKind!=JsonValueKind.Object||protocol.Parse is null)throw new ArgumentException("Invalid canonical protocol.");
   if(Cloud&&(consent is null||!consent.Consume(p,model,from,to,batch,protocol)))throw new InvalidOperationException("Explicit exact batch consent required.");
   if(!Cloud&&consent is not null)throw new ArgumentException("Local cannot use cloud consent.");
   string system=protocol.Instruction,user=protocol.UserDataJson;var schema=protocol.JsonSchema;
   object payload=p==Provider.Claude?new{model,max_tokens=4096,system,messages=new[]{new{role="user",content=user}}}:new{model,stream=false,messages=new[]{new{role="system",content=system},new{role="user",content=user}},response_format=new{type="json_schema",json_schema=new{name="translations",strict=true,schema}}};
   using var doc=await Send(HttpMethod.Post,p==Provider.Claude?"v1/messages":"v1/chat/completions",payload,ct);
   var r=doc.RootElement;string content;
   if(p==Provider.Claude){if(Text(r,"stop_reason")!="end_turn"||Text(r,"role")!="assistant")throw Bad();var blocks=Get(r,"content");if(blocks.ValueKind!=JsonValueKind.Array||blocks.GetArrayLength()!=1||Text(blocks[0],"type")!="text")throw Bad();content=Text(blocks[0],"text");}
   else{var choices=Get(r,"choices");if(choices.ValueKind!=JsonValueKind.Array||choices.GetArrayLength()!=1||Text(choices[0],"finish_reason")!="stop")throw Bad();var msg=Get(choices[0],"message");if(Text(msg,"role")!="assistant")throw Bad();foreach(string n in new[]{"tool_calls","function_call","refusal","audio"})if(msg.TryGetProperty(n,out var x)&&x.ValueKind!=JsonValueKind.Null)throw Bad();content=Text(msg,"content");}
   using var parsed=Parse(Encoding.UTF8.GetBytes(content));r=parsed.RootElement;if(r.ValueKind!=JsonValueKind.Object||r.EnumerateObject().Count()!=1)throw Bad();
   var arr=Get(r,"translations");if(arr.ValueKind!=JsonValueKind.Array||arr.GetArrayLength()!=batch.Length)throw Bad();var results=new List<Result>();
   var itemType=Text(Get(Get(Get(protocol.JsonSchema,"properties"),"translations"),"items"),"type");if(itemType is not ("object" or "string"))throw Bad();for(int i=0;i<batch.Length;i++){var row=arr[i];string s;if(itemType=="object"){if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count()!=2||Text(row,"id")!=batch[i].Id)throw Bad();s=Text(row,"text");}else{if(row.ValueKind!=JsonValueKind.String)throw Bad();s=row.GetString()!;}if(string.IsNullOrWhiteSpace(s)||s.Length>65536||s.Contains('\0'))throw Bad();results.Add(new(batch[i].Id,s));}IReadOnlyList<string> canonical;try{canonical=protocol.Parse(content);}catch{throw Bad();}if(canonical is null||!canonical.SequenceEqual(results.Select(x=>x.Text),StringComparer.Ordinal))throw Bad();return results.AsReadOnly();
 }
 async Task<JsonDocument> Send(HttpMethod method,string route,object? body,CancellationToken ct){
   using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);linked.CancelAfter(TimeSpan.FromSeconds(seconds));var c=linked.Token;
   try{using var req=new HttpRequestMessage(method,new Uri(origin,route));
     if(token is not null){if(p==Provider.Claude){req.Headers.Add("x-api-key",token);req.Headers.Add("anthropic-version","2023-06-01");}else req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);}
     if(body is not null){byte[] b=JsonSerializer.SerializeToUtf8Bytes(body);if(b.Length>Limit)throw Bad();req.Content=new ByteArrayContent(b);req.Content.Headers.ContentType=new("application/json");}
     using var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,c);if(!res.IsSuccessStatusCode)throw new InvalidOperationException($"Provider HTTP {(int)res.StatusCode}; no result saved.");
     if(res.Content.Headers.ContentLength>Limit)throw Bad();using var s=await res.Content.ReadAsStreamAsync(c);using var m=new MemoryStream();byte[] buf=new byte[8192];
     while(true){int n=await s.ReadAsync(buf,c);if(n==0)break;if(m.Length+n>Limit)throw Bad();m.Write(buf,0,n);}return Parse(m.ToArray());
   }catch(HttpRequestException){throw new InvalidOperationException("Provider connection failed; no result saved.");}catch(OperationCanceledException) when(!ct.IsCancellationRequested){throw new InvalidOperationException("Provider timed out; no result saved.");}
 }
 static JsonDocument Parse(byte[] bytes){JsonDocument? d=null;try{d=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=32});Unique(d.RootElement);return d;}catch(JsonException){d?.Dispose();throw Bad();}catch{d?.Dispose();throw;}}
 static void Unique(JsonElement e){if(e.ValueKind==JsonValueKind.Object){var keys=new HashSet<string>(StringComparer.Ordinal);foreach(var p in e.EnumerateObject()){if(!keys.Add(p.Name))throw Bad();Unique(p.Value);}}else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Unique(x);}
 static JsonElement Get(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var x)?x:throw Bad();
 static string Text(JsonElement e,string k){var x=Get(e,k);return x.ValueKind==JsonValueKind.String?x.GetString()!:throw Bad();}
 static InvalidOperationException Bad()=>new("Provider response invalid; no result saved.");
 public void Dispose()=>http.Dispose();
}
