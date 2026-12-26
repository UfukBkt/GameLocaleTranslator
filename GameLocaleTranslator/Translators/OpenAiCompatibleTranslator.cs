using GameLocale.ProviderAdapters;
namespace GameLocaleTranslator.Translators;
/// <summary>Loopback OpenAI-compatible servers only. Cloud adapters remain mock-only.</summary>
public sealed class OpenAiCompatibleTranslator : ITextTranslator
{
 private readonly Provider _provider;private readonly int _port;private readonly string _model;private readonly Language _source,_target;private readonly Func<Adapter> _factory;
 public OpenAiCompatibleTranslator(Provider provider,int port,string model,Language source=Language.English,Language target=Language.Turkish)
     :this(provider,port,model,source,target,()=>Adapter.Local(provider,port,seconds:120)){}
 internal OpenAiCompatibleTranslator(Provider provider,int port,string model,Language source,Language target,Func<Adapter> factory)
 {
  if(provider is not (Provider.LMStudio or Provider.LlamaCpp)||port is <1 or >65535||string.IsNullOrWhiteSpace(model))throw new ArgumentException("Select a local provider, valid port and installed model.");
  Languages.ValidatePair(source,target);_provider=provider;_port=port;_model=model;_source=source;_target=target;_factory=factory;
 }
 public static async Task<IReadOnlyList<string>> ModelsAsync(Provider provider,int port,CancellationToken ct=default){if(provider is not (Provider.LMStudio or Provider.LlamaCpp))throw new ArgumentException("Local provider required.");using var adapter=Adapter.Local(provider,port,seconds:8);return await adapter.ModelsAsync(ct);}
 public Task<List<string>> TranslateBatchAsync(List<string> texts,CancellationToken cancellationToken=default)=>TranslateBatchAsync(texts.Select(t=>new LocalTranslationInput(t)).ToList(),cancellationToken);
 public async Task<List<string>> TranslateBatchAsync(List<LocalTranslationInput> entries,CancellationToken cancellationToken=default)
 {
  if(entries.Count==0)return [];
  var protocol=TranslationProtocol.Create(entries,_source,_target);
  var canonical=new CanonicalProtocol(protocol.Instruction,protocol.UserDataJson,protocol.JsonSchema,content=>protocol.Parse(content));
  var input=entries.Select((e,i)=>new Entry(e.Key??$"po-{i+1}",e.Text,e.Context,e.PluralIndex)).ToArray();
  using var adapter=_factory();var result=await adapter.TranslateAsync(_model,Languages.Code(_source),Languages.Code(_target),input,canonical,ct:cancellationToken);
  return result.Select(r=>r.Text).ToList();
 }
}