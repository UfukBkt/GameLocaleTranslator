using System.Text.Json;
namespace GameLocaleTranslator.Translators;
public enum Language { English, Turkish, German, French, Spanish, Italian, Russian, PortugueseBrazil }
public static class Languages
{
 public static string Name(Language l)=>l switch{Language.English=>"English",Language.Turkish=>"Turkish",Language.German=>"German",Language.French=>"French",Language.Spanish=>"Spanish",Language.Italian=>"Italian",Language.Russian=>"Russian",Language.PortugueseBrazil=>"Brazilian Portuguese",_=>throw new ArgumentOutOfRangeException(nameof(l))};
 public static string Code(Language l)=>l switch{Language.English=>"en",Language.Turkish=>"tr",Language.German=>"de",Language.French=>"fr",Language.Spanish=>"es",Language.Italian=>"it",Language.Russian=>"ru",Language.PortugueseBrazil=>"pt_BR",_=>throw new ArgumentOutOfRangeException(nameof(l))};
 public static void ValidatePair(Language source,Language target){_=Name(source);_=Name(target);if(source==target)throw new ArgumentException("Source and target languages must differ.");}
 public static bool SupportsPoTarget(Language l){_=Name(l);return l!=Language.Russian;}
 public static string PluralRule(Language l)=>!SupportsPoTarget(l)?throw new NotSupportedException("This PO editor supports two plural forms only; Russian target is not supported."):(l is Language.French or Language.PortugueseBrazil?"nplurals=2; plural=(n > 1);":"nplurals=2; plural=(n != 1);");
 public static string MemoryKey(Language source,Language target,string context,string msgId,int? plural,string? singular){ValidatePair(source,target);return JsonSerializer.Serialize(new{version=3,source=Code(source),target=Code(target),context,msgId,plural,singular});}
}