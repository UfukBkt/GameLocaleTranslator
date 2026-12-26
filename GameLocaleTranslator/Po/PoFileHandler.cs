using System.Text;
using System.Text.RegularExpressions;
using GameLocaleTranslator.Models;
using GameLocaleTranslator.Translators;

namespace GameLocaleTranslator.Po;

public sealed class PoFileHandler
{
    private readonly List<PoBlock> _blocks = new();

    public int SourceLineCount { get; private set; }
    public int SourceRecordCount { get; private set; }
    public string? DetectedLanguage { get; private set; }
    public string? DetectedSourceLanguage { get; private set; }

    public List<TranslationEntry> Read(string filePath)
    {
        _blocks.Clear();DetectedLanguage=null;DetectedSourceLanguage=null;

        var bytes=File.ReadAllBytes(filePath);
        int start=bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF})?3:0;
        var text=new UTF8Encoding(false,true).GetString(bytes,start,bytes.Length-start);
        if(text.Contains('\0'))throw new FormatException("PO input must be valid UTF-8 text without NUL.");
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(StripLineNumber)
            .ToArray();
        SourceLineCount = lines.Length;
        var current = new PoBlock();

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                if (current.Lines.Count > 0)
                {
                    _blocks.Add(current);
                    current = new PoBlock();
                }
                continue;
            }
            current.Lines.Add(line);
        }
        if (current.Lines.Count > 0)
            _blocks.Add(current);

        var header=_blocks.FirstOrDefault(b=>b.HasField("msgid")&&b.GetFieldValue("msgid")==string.Empty&&b.HasField("msgstr"));
        DetectedLanguage=header?.GetFieldValue("msgstr").Split('\n').FirstOrDefault(x=>x.StartsWith("Language:",StringComparison.OrdinalIgnoreCase))?[9..].Trim();
        const string sourceKey="X-GameLocale-Source-Language:";
        DetectedSourceLanguage=header?.GetFieldValue("msgstr").Split('\n').FirstOrDefault(x=>x.StartsWith(sourceKey,StringComparison.OrdinalIgnoreCase))?[sourceKey.Length..].Trim();
        var entries = new List<TranslationEntry>();
        for (var i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            var msgId = block.GetFieldValue("msgid");

            // Başlık bloğu ayrı tutulur; kayıt listesine dahil edilmez.
            if (msgId.Length == 0)
                continue;

            var context = block.GetFieldValue("msgctxt");
            var msgIdPlural = block.GetFieldValue("msgid_plural");
            if (msgIdPlural.Length == 0)
            {
                entries.Add(new TranslationEntry
                {
                    Id = i.ToString(),
                    Context = context,
                    MsgId = msgId,
                    MsgStr = block.GetFieldValue("msgstr")
                });
                continue;
            }

            entries.Add(new TranslationEntry
            {
                Id = i.ToString(),
                Context = context,
                MsgId = msgId,
                MsgStr = block.GetFieldValue("msgstr[0]"),
                PluralIndex = 0
            });
            entries.Add(new TranslationEntry
            {
                Id = i.ToString(),
                Context = context,
                MsgId = msgIdPlural,
                MsgStr = block.GetFieldValue("msgstr[1]"),
                PluralIndex = 1,
                SingularMsgId = msgId
            });
        }

        SourceRecordCount = entries.Count;
        return entries;
    }

    public void Write(string filePath, IEnumerable<TranslationEntry> entries,Language target=Language.Turkish,Language? source=null)
    {
        _=Languages.PluralRule(target);if(source.HasValue)Languages.ValidatePair(source.Value,target);var entryList = entries.ToList();

        foreach (var entry in entryList)
        {
            var targetField = entry.PluralIndex is int pluralIndex
                ? $"msgstr[{pluralIndex}]"
                : "msgstr";
            var value = ContainsCyrillic(entry.MsgStr) ? string.Empty : entry.MsgStr;

            if (int.TryParse(entry.Id, out var blockIndex) && blockIndex >= 0 && blockIndex < _blocks.Count)
                _blocks[blockIndex].SetFieldValue(targetField, value);
            else
            {
                var block = _blocks.FirstOrDefault(candidate =>
                    GetSourceText(candidate, entry.PluralIndex) == entry.MsgId &&
                    (entry.PluralIndex != 1 || candidate.GetFieldValue("msgid") == entry.SingularMsgId) &&
                    candidate.GetFieldValue("msgctxt") == entry.Context);
                block?.SetFieldValue(targetField, value);
            }
        }

        foreach (var block in _blocks.Where(block => block.HasField("msgid_plural")))
            block.RemovePluralFormsFrom(2);

        bool headerUpdated=false;
        foreach (var block in _blocks)
        {
            if (block.HasField("msgid") && block.GetFieldValue("msgid") == string.Empty && block.HasField("msgstr"))
            {
                block.SetFieldValue("msgstr", UpdateHeader(block.GetFieldValue("msgstr"),target,source));headerUpdated=true;
                break;
            }
        }

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var text = string.Join("\n\n", _blocks.Select(block => string.Join('\n', block.Lines)));
        if(!headerUpdated){var added=new PoBlock();added.SetFieldValue("msgid",string.Empty);added.SetFieldValue("msgstr",UpdateHeader("Content-Type: text/plain; charset=UTF-8\n",target,source));text=string.Join('\n',added.Lines)+"\n\n"+text;}
        if (!text.EndsWith('\n'))
            text += '\n';

        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tempPath, text, new UTF8Encoding(false));

        var retries = 5;
        while (retries > 0)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Move(tempPath, filePath, overwrite: true);
                }
                else
                    File.Move(tempPath, filePath);
                File.Delete(tempPath);
                return;
            }
            catch (Exception)
            {
                retries--;
                if (retries == 0) throw;
                Thread.Sleep(200);
            }
        }
    }

    public void Save(string filePath, IEnumerable<TranslationEntry> entries) => Write(filePath, entries);
    private static string UpdateHeader(string header,Language target,Language? source)
    {
        // Output bytes are always UTF-8; replace only mandatory transport/language metadata.
        // Preserve authored project/translator fields and do not fabricate missing optional metadata.
        string[] fixedKeys={"Language:","Plural-Forms:","X-GameLocale-Source-Language:","Content-Type:","MIME-Version:","Content-Transfer-Encoding:"};
        var result=header.Split('\n').Where(x=>!string.IsNullOrWhiteSpace(x)&&!fixedKeys.Any(k=>x.StartsWith(k,StringComparison.OrdinalIgnoreCase))).ToList();
        result.Add("MIME-Version: 1.0");
        result.Add("Content-Type: text/plain; charset=UTF-8");
        result.Add("Content-Transfer-Encoding: 8bit");
        result.Add($"Language: {Languages.Code(target)}");
        result.Add($"Plural-Forms: {Languages.PluralRule(target)}");
        if(source.HasValue)result.Add($"X-GameLocale-Source-Language: {Languages.Code(source.Value)}");

        return string.Join('\n', result) + '\n';
    }

    public static bool IsTranslatedMsgStr(string msgId, string? msgStr)
    {
        if (string.IsNullOrWhiteSpace(msgStr))
            return false;

        // KRİTİK: Eğer msgstr Kiril karakterleri içeriyorsa, ASLA "çevrilmiş" kabul etme.
        if (ContainsCyrillic(msgStr))
            return false;

        // Eğer msgstr, msgid ile aynıysa (placeholder veya boşluk), çevrilmemiş kabul et
        if (string.Equals(msgStr.Trim(), msgId.Trim(), StringComparison.Ordinal))
            return false;

        return true;
    }

    public static bool ContainsCyrillic(string text)
    {
        // Cyrillic ve Cyrillic Supplement bloklarını kapsar (0400-052F)
        return Regex.IsMatch(text, @"[\u0400-\u052F]");
    }

    public void CreateBackup(string filePath)
    {
        if (!File.Exists(filePath))
            return;

        var directory = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(directory)) return;
            var backupDirectory = Path.Combine(directory, "backups");
            Directory.CreateDirectory(backupDirectory);
            var name = Path.GetFileNameWithoutExtension(filePath);
            var extension = Path.GetExtension(filePath);
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        var backupPath = Path.Combine(backupDirectory, $"{name}_{timestamp}{extension}.bak");

        var counter = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(backupDirectory, $"{name}_{timestamp}_{counter}{extension}.bak");
            counter++;
    }

        File.Copy(filePath, backupPath, overwrite: true);
    }

    public string? RestoreLatestBackup(string outputFilePath)
    {
        var backupDirectory = Path.Combine(Path.GetDirectoryName(outputFilePath) ?? AppContext.BaseDirectory, "backups");
        if (Directory.Exists(backupDirectory))
        {
            var name = Path.GetFileNameWithoutExtension(outputFilePath);
            var latest = Directory.GetFiles(backupDirectory, $"{name}_*{Path.GetExtension(outputFilePath)}.bak")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(latest))
            {
                File.Copy(latest, outputFilePath, overwrite: true);
                return latest;
            }
        }

        var directBackup = outputFilePath + ".bak";
        if (File.Exists(directBackup))
        {
            File.Copy(directBackup, outputFilePath, overwrite: true);
            return directBackup;
        }

        return null;
    }

    private sealed class PoBlock
    {
        public List<string> Lines { get; } = new();

        public bool HasField(string fieldName)
            => Lines.Any(line => GetFieldName(line) == fieldName);

        public string GetFieldValue(string fieldName)
        {
            var result = new StringBuilder();
            var inField = false;

            foreach (var line in Lines)
            {
                var name = GetFieldName(line);
                if (name == fieldName)
                {
                    inField = true;
                    var quoteStart = line.IndexOf('"');
                    if (quoteStart >= 0)
                        result.Append(Unescape(line[(quoteStart + 1)..line.LastIndexOf('"')]));
                }
                else if (inField)
                {
                    if (TryGetContinuation(line, out var continuation))
                        result.Append(continuation);
                    else
                        break;
                }
            }

            return result.ToString();
        }

        public void SetFieldValue(string fieldName, string value)
        {
            var firstIndex = -1;
            for (var i = 0; i < Lines.Count; i++)
            {
                if (GetFieldName(Lines[i]) == fieldName)
                {
                    firstIndex = i;
                    break;
                }
            }
            if (firstIndex < 0)
            {
                Lines.AddRange(EncodeField(fieldName, value));
                return;
            }

            var removeCount = 1;
            for (var i = firstIndex + 1; i < Lines.Count; i++)
            {
                if (TryGetContinuation(Lines[i], out _))
                    removeCount++;
                else
                    break;
            }

            Lines.RemoveRange(firstIndex, removeCount);
            Lines.InsertRange(firstIndex, EncodeField(fieldName, value));
        }

        public void RemovePluralFormsFrom(int firstIndexToRemove)
        {
            for (var i = Lines.Count - 1; i >= 0; i--)
            {
                var fieldName = GetFieldName(Lines[i]);
                if (fieldName is null || !fieldName.StartsWith("msgstr[", StringComparison.Ordinal))
                    continue;

                var indexText = fieldName[7..^1];
                if (!int.TryParse(indexText, out var pluralIndex) || pluralIndex < firstIndexToRemove)
                    continue;

                var removeCount = 1;
                while (i + removeCount < Lines.Count && TryGetContinuation(Lines[i + removeCount], out _))
                    removeCount++;

                Lines.RemoveRange(i, removeCount);
            }
        }

        private static string? GetFieldName(string line)
        {
            var trimmed = line.TrimStart();
            var match = Regex.Match(trimmed, @"^(msgctxt|msgid_plural|msgid|msgstr(?:\[[0-9]+\])?)\s");
            return match.Success ? match.Groups[1].Value : null;
        }

        private static bool TryGetContinuation(string line, out string value)
        {
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith('"') && trimmed.EndsWith('"'))
            {
                value = Unescape(trimmed[1..^1]);
                return true;
            }
            value = string.Empty;
            return false;
        }

        private static IEnumerable<string> EncodeField(string fieldName, string value)
        {
            if (!value.Contains('\n'))
            {
                yield return $"{fieldName} \"{Escape(value)}\"";
                yield break;
            }

            yield return $"{fieldName} \"\"";
            var parts = value.Split('\n');
            for (var i = 0; i < parts.Length; i++)
            {
                var suffix = i < parts.Length - 1 ? "\\n" : string.Empty;
                yield return $"\"{Escape(parts[i])}{suffix}\"";
            }
        }

        private static string Escape(string value) => value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t")
            .Replace("\n", "\\n");

        private static string Unescape(string value)
        {
            var result = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] == '\\' && i + 1 < value.Length)
                {
                    switch (value[++i])
                    {
                        case '"': result.Append('"'); break;
                        case '\\': result.Append('\\'); break;
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        default:
                            result.Append('\\');
                            result.Append(value[i]);
                            break;
                    }
                }
                else
                {
                    result.Append(value[i]);
                }
            }
            return result.ToString();
        }
    }

    private static string StripLineNumber(string line)
    {
        if (line.Length >= 7 && line.StartsWith("#L", StringComparison.Ordinal))
        {
            var firstSpace = line.IndexOf(' ');
            if (firstSpace >= 0)
            {
                var numberPart = line[2..firstSpace];
                if (numberPart.All(char.IsDigit))
                    return line[(firstSpace + 1)..];
            }
        }
        return line;
    }

    private static string GetSourceText(PoBlock block, int? pluralIndex)
        => pluralIndex switch
        {
            0 => block.GetFieldValue("msgid"),
            1 => block.GetFieldValue("msgid_plural"),
            _ => block.GetFieldValue("msgid")
        };
}

