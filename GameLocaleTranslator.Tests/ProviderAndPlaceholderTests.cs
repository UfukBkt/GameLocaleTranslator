using System.Net;
using System.Text;
using System.Text.Json;
using GameLocaleTranslator.Translators;
using GameLocaleTranslator.Placeholders;

namespace GameLocaleTranslator.Tests;
public sealed class ProviderAndPlaceholderTests
{
    private sealed class Fixture : HttpMessageHandler
    {
        public int Calls;
        public bool KeyHeaderCorrect;
        public bool KeyInUrl;
        public bool BodyContainsSecret;
        private readonly Func<int,HttpResponseMessage> _response;
        public Fixture(Func<int,HttpResponseMessage> response)=>_response=response;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancellationToken)
        {
            Calls++; KeyHeaderCorrect=req.Headers.TryGetValues("x-goog-api-key",out var vals)&&vals.Single()=="fixture-only-key";
            KeyInUrl=req.RequestUri!.AbsoluteUri.Contains("fixture-only-key",StringComparison.Ordinal);
            BodyContainsSecret=(req.Content is not null&& (await req.Content.ReadAsStringAsync(cancellationToken)).Contains("fixture-only-key",StringComparison.Ordinal));
            return _response(Calls);
        }
    }
    private static HttpResponseMessage Response(HttpStatusCode code,string body)=>new(code){Content=new StringContent(body,Encoding.UTF8,"application/json")};
    private static string Gemini(string text)=>JsonSerializer.Serialize(new {candidates=new[]{new {content=new {parts=new[]{new {text}}}}}});
    [Fact] public async Task GeminiUsesHeaderNotUrlOrBody()
    {
        var h=new Fixture(_=>Response(HttpStatusCode.OK,Gemini("{\"translations\":[\"Merhaba\"]}")));
        using var client=new HttpClient(h);var g=new GeminiTranslator(new[]{"fixture-only-key"},httpClient:client);
        Assert.Equal("Merhaba",(await g.TranslateBatchAsync(["Hello"]))[0]);Assert.True(h.KeyHeaderCorrect);Assert.False(h.KeyInUrl);Assert.False(h.BodyContainsSecret);
    }
    [Fact] public async Task Gemini429StopsWithoutLeakingProviderBody()
    {
        var h=new Fixture(_=>Response(HttpStatusCode.TooManyRequests,"fixture-only-key private text"));using var client=new HttpClient(h);var g=new GeminiTranslator(new[]{"fixture-only-key"},httpClient:client,delay:(_,_)=>Task.CompletedTask);var warnings=new List<string>();g.Warning+=warnings.Add;
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>g.TranslateBatchAsync(["Hello"]));Assert.Equal(4,h.Calls);Assert.DoesNotContain("fixture-only-key",error.Message);Assert.All(warnings,x=>Assert.DoesNotContain("fixture-only-key",x));
    }
    [Theory][InlineData("{\"translations\":[1]}")][InlineData("{\"translations\":[]}")][InlineData("{\"translations\":[\"\"]}")][InlineData("not json")]
    public async Task GeminiRejectsInvalid(string output){var h=new Fixture(_=>Response(HttpStatusCode.OK,Gemini(output)));using var client=new HttpClient(h);var g=new GeminiTranslator(new[]{"fixture-only-key"},httpClient:client);await Assert.ThrowsAsync<InvalidOperationException>(()=>g.TranslateBatchAsync(["Hello"]));}
    [Fact]public void GeminiRejectsNonOfficialUrl()=>Assert.Throws<ArgumentException>(()=>new GeminiTranslator("fixture-only-key",baseUrl:"https://example.com"));
    [Theory][InlineData("{\"translations\":[1]}")][InlineData("{\"translations\":[]}")][InlineData("{\"translations\":[\"\"]}")]
    public async Task OllamaRejectsInvalid(string payload){var h=new Fixture(_=>Response(HttpStatusCode.OK,JsonSerializer.Serialize(new{message=new{content=payload}})));using var client=new HttpClient(h);var o=new OllamaTranslator(httpClient:client);await Assert.ThrowsAsync<InvalidOperationException>(()=>o.TranslateBatchAsync(["Hello"]));}
    [Fact] public async Task OllamaValid(){var h=new Fixture(_=>Response(HttpStatusCode.OK,JsonSerializer.Serialize(new{message=new{content="{\"translations\":[\"Merhaba\"]}"}})));using var client=new HttpClient(h);Assert.Equal("Merhaba",(await new OllamaTranslator(httpClient:client).TranslateBatchAsync(["Hello"]))[0]);}
    [Fact]public void OllamaRefusesRemote()=>Assert.Throws<ArgumentException>(()=>new OllamaTranslator(baseUrl:"http://example.com"));
    [Fact]public void PlaceholdersRoundTripAndRejectLostOrDuplicated(){var p=new PlaceholderProtector();var safe=p.Protect("Items %d %d {name}");Assert.Equal("Items %d %d {name}",p.Restore(safe));Assert.Throws<InvalidOperationException>(()=>p.Restore("__PH_0__ __PH_1__"));Assert.Throws<InvalidOperationException>(()=>p.Restore(safe+" __PH_0__"));Assert.Throws<InvalidOperationException>(()=>p.Restore(safe+" __PH_99__"));Assert.Throws<InvalidOperationException>(()=>p.Restore(safe+" %s"));}
    [Fact]public void ReservedPlaceholderRejected()=>Assert.Throws<InvalidOperationException>(()=>new PlaceholderProtector().Protect("__PH_0__"));
}