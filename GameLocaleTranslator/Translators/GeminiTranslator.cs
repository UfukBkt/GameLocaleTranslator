using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
namespace GameLocaleTranslator.Translators;

public sealed class GeminiTranslator : ITextTranslator
{
    private static readonly HttpClient Shared = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 4*1024*1024 };
    private readonly HttpClient _http;
    private readonly string _key, _model;
    private readonly Language _source,_target;
    private readonly Func<TimeSpan,CancellationToken,Task> _delay;
    public event Action<string>? Warning;
    public GeminiTranslator(IReadOnlyList<string> apiKeys, string model = "gemini-2.5-flash", string baseUrl = "https://generativelanguage.googleapis.com", HttpClient? httpClient = null, Func<TimeSpan,CancellationToken,Task>? delay = null, Language source=Language.English, Language target=Language.Turkish)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "generativelanguage.googleapis.com" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException("Gemini official HTTPS endpoint required.", nameof(baseUrl));
        _key = apiKeys.FirstOrDefault(k => !string.IsNullOrWhiteSpace(k))?.Trim() ?? throw new ArgumentException("API key required.", nameof(apiKeys));
        if (!System.Text.RegularExpressions.Regex.IsMatch(_key, @"^[A-Za-z0-9_-]{8,200}$")) throw new ArgumentException("Invalid API key format.", nameof(apiKeys));
        _model = string.IsNullOrWhiteSpace(model) ? "gemini-2.5-flash" : model.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(_model, @"^[A-Za-z0-9_.-]{1,100}$")) throw new ArgumentException("Invalid model name.", nameof(model));
        Languages.ValidatePair(source,target);_source=source;_target=target;
        _http = httpClient ?? Shared;
        _delay = delay ?? Task.Delay;
    }
    public GeminiTranslator(string apiKey, string model = "gemini-2.5-flash", string baseUrl = "https://generativelanguage.googleapis.com") : this(new[] { apiKey }, model, baseUrl) { }

    private async Task<(int Status,string Body)> Send(object payload, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var token = deadline.Token;
        try
        {
            for (int attempt=0; attempt<4; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(_model)}:generateContent");
                request.Headers.Add("x-goog-api-key", _key);
                request.Content = JsonContent.Create(payload);
                using var response = await _http.SendAsync(request, token);
                var status=(int)response.StatusCode;
                if (response.IsSuccessStatusCode) return (status, await response.Content.ReadAsStringAsync(token));
                if ((status == 429 || status >= 500) && attempt<3)
                {
                    Warning?.Invoke($"Gemini HTTP {status}; bounded retry {attempt+1}/3.");
                    var wait=response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2 << attempt);
                    if (wait>TimeSpan.FromSeconds(30)) return (status, "");
                    await _delay(wait<TimeSpan.Zero ? TimeSpan.Zero : wait, token);
                    continue;
                }
                return (status, ""); // Never expose provider body, credentials or request details on errors.
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return (408, ""); }
        catch (HttpRequestException) { return (503, ""); }
        return (503, "");
    }
    public async Task<(bool IsValid,string Message)> ValidateApiKeyAsync(CancellationToken cancellationToken=default)
    {
        var result=await Send(new { contents=new[]{new { role="user",parts=new[]{new {text="OK"}}}}, generationConfig=new {maxOutputTokens=16}}, cancellationToken);
        return result.Status is >=200 and <300 ? (true,"API key validated.") : (false,$"Gemini HTTP {result.Status}.");
    }
    public Task<List<string>> TranslateBatchAsync(List<string> texts,CancellationToken cancellationToken=default)=>TranslateBatchAsync(texts.Select(x=>new LocalTranslationInput(x)).ToList(),cancellationToken);
    public async Task<List<string>> TranslateBatchAsync(List<LocalTranslationInput> entries,CancellationToken cancellationToken=default)
    {
        if(entries.Count==0)return [];
        var protocol=TranslationProtocol.Create(entries,_source,_target);
        var payload=new {systemInstruction=new {parts=new[]{new {text=protocol.Instruction}}},contents=new[]{new {role="user",parts=new[]{new {text=protocol.UserDataJson}}}},generationConfig=new {temperature=0.2,responseMimeType="application/json",responseJsonSchema=protocol.JsonSchema}};
        var result=await Send(payload,cancellationToken);
        if(result.Status is <200 or >=300) throw new InvalidOperationException($"Gemini HTTP {result.Status}; translation not saved.");
        try
        {
            using var d=JsonDocument.Parse(result.Body);
            var parts=d.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
            var combined=string.Concat(parts.EnumerateArray().Where(p=>p.TryGetProperty("text",out var t)&&t.ValueKind==JsonValueKind.String&&(!p.TryGetProperty("thought",out var thought)||thought.ValueKind!=JsonValueKind.True)).Select(p=>p.GetProperty("text").GetString())).Trim();
            return protocol.Parse(combined);
        }
        catch(Exception e) when(e is JsonException or KeyNotFoundException or IndexOutOfRangeException) { throw new InvalidOperationException("Gemini invalid response schema; translation not saved."); }
    }
}