namespace GameLocaleTranslator.Models;

public sealed class TranslationEntry
{
    public string Id { get; set; } = string.Empty;
    public string Context { get; set; } = string.Empty;
    public string MsgId { get; set; } = string.Empty;
    public string MsgStr { get; set; } = string.Empty;
    public int? PluralIndex { get; set; }
    public string? SingularMsgId { get; set; }
}
