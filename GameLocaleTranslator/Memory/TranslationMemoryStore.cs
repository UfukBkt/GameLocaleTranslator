using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace GameLocaleTranslator.Memory;

public sealed class TranslationMemoryStore
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _filePath;
    private readonly Dictionary<string, string> _entries;

    public TranslationMemoryStore(string filePath)
    {
        _filePath = filePath;
        _entries = LoadExisting(filePath);
    }

    public bool TryGet(string sourceText, out string translatedText)
    {
        return _entries.TryGetValue(sourceText, out translatedText!);
    }

    public void AddOrUpdate(string sourceText, string translatedText)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
            return;

        _entries[sourceText] = translatedText;
    }

    public void Save()
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        string json = JsonSerializer.Serialize(_entries, JsonOptions);
        var tempPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tempPath, json, Utf8NoBom);

        var retries = 5;
        while (retries > 0)
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    File.Move(tempPath, _filePath, overwrite: true);
                }
                else
                    File.Move(tempPath, _filePath);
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

    private static Dictionary<string, string> LoadExisting(string filePath)
    {
        if (!File.Exists(filePath))
            return new Dictionary<string, string>();

        string content = File.ReadAllText(filePath, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(content))
            return new Dictionary<string, string>();

        return JsonSerializer.Deserialize<Dictionary<string, string>>(content)
               ?? new Dictionary<string, string>();
    }
}