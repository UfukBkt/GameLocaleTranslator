namespace GameLocaleTranslator.Translators;

// Source data, not instructions. The protected text retains all placeholder tokens.
public sealed record LocalTranslationInput(string Text, string Context = "", int? PluralIndex = null,string? Key = null);

public interface ITextTranslator
{
    Task<List<string>> TranslateBatchAsync(List<string> texts, CancellationToken cancellationToken = default);
    // Every provider must implement the canonical structured contract.
    Task<List<string>> TranslateBatchAsync(List<LocalTranslationInput> entries, CancellationToken cancellationToken = default);
}