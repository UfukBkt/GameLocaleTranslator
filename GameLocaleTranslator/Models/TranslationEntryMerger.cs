namespace GameLocaleTranslator.Models;

public static class TranslationEntryMerger
{
    public static List<TranslationEntry> MergeIntoSource(
        IEnumerable<TranslationEntry> sourceEntries,
        IEnumerable<TranslationEntry> existingEntries)
    {
        ArgumentNullException.ThrowIfNull(sourceEntries);
        ArgumentNullException.ThrowIfNull(existingEntries);

        var existingByKey = existingEntries
            .Where(entry => !TranslationPolicy.NeedsTranslation(entry))
            .GroupBy(CreateKey)
            .ToDictionary(group => group.Key, group => group.Last().MsgStr);

        var result = sourceEntries.ToList();
        foreach (var sourceEntry in result)
        {
            if (existingByKey.TryGetValue(CreateKey(sourceEntry), out var existingTranslation))
                sourceEntry.MsgStr = existingTranslation;
        }

        return result;
    }

    private static EntryKey CreateKey(TranslationEntry entry)
        => new(entry.Context, entry.MsgId, entry.PluralIndex, entry.SingularMsgId);

    private readonly record struct EntryKey(string Context, string MsgId, int? PluralIndex, string? SingularMsgId);
}
