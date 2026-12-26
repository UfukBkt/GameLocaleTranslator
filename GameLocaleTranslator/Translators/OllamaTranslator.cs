using System.Net.Http.Json;
using System.Text.Json;
namespace GameLocaleTranslator.Translators;

public sealed class OllamaTranslator : ITextTranslator
{
    private static readonly HttpClient Shared=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(3),MaxResponseContentBufferSize=4*1024*1024};
    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    private readonly string _model;
    private readonly Language _source,_target;
    public event Action<string>? Warning;
    public OllamaTranslator(string model="gemma4:12b-it-q4_K_M",string baseUrl="http://localhost:11434",HttpClient? httpClient=null,Language source=Language.English,Language target=Language.Turkish)
    {
        if(!Uri.TryCreate(baseUrl,UriKind.Absolute,out var u)||!u.IsLoopback||u.Scheme is not ("http" or "https")||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0||u.AbsolutePath!="/") throw new ArgumentException("Local Ollama endpoint required.",nameof(baseUrl));
        Languages.ValidatePair(source,target);_source=source;_target=target;_endpoint=new Uri(u,"/api/chat"); _model=model; _http=httpClient??Shared;
    }
    public Task<List<string>> TranslateBatchAsync(List<string> texts,CancellationToken cancellationToken=default)=>TranslateBatchAsync(texts.Select(t=>new LocalTranslationInput(t)).ToList(),cancellationToken);
    public async Task<List<string>> TranslateBatchAsync(List<LocalTranslationInput> entries,CancellationToken cancellationToken=default)
    {
        if(entries.Count==0)return [];
        var protocol=TranslationProtocol.Create(entries,_source,_target);
        var payload=new {model=_model,stream=false,think=string.Equals(_model,"gemma4:12b-it-q4_K_M",StringComparison.OrdinalIgnoreCase)?(bool?)false:null,format=protocol.JsonSchema,options=new{temperature=.2},messages=new[]{new{role="system",content=protocol.Instruction},new{role="user",content=protocol.UserDataJson}}};
        try
        {
            using var response=await _http.PostAsJsonAsync(_endpoint,payload,cancellationToken);
            if(!response.IsSuccessStatusCode) throw new InvalidOperationException($"Ollama HTTP {(int)response.StatusCode}; translation not saved.");
            using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            return protocol.Parse(doc.RootElement.GetProperty("message").GetProperty("content").GetString()??"{}");
        }
        catch(Exception e) when(e is JsonException or KeyNotFoundException or HttpRequestException){Warning?.Invoke("Ollama invalid response or connection; no result saved.");throw new InvalidOperationException("Ollama translation failed.");}
    }
}