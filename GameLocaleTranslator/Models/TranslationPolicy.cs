namespace GameLocaleTranslator.Models;

public static class TranslationPolicy
{
    public static bool NeedsTranslation(TranslationEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (string.IsNullOrWhiteSpace(entry.MsgId))
            return false;

        return string.IsNullOrWhiteSpace(entry.MsgStr) ||
               ContainsCyrillic(entry.MsgStr) ||
               string.Equals(entry.MsgId.Trim(), entry.MsgStr.Trim(), StringComparison.Ordinal);
    }

    private static bool ContainsCyrillic(string text)
        => text.Any(character => character is >= '\u0400' and <= '\u052F');
}
