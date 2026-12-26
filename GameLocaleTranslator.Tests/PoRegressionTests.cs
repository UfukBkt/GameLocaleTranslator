using GameLocaleTranslator.Models;
using GameLocaleTranslator.Po;

namespace GameLocaleTranslator.Tests;

public sealed class PoRegressionTests : IDisposable
{
    [Theory]
    [InlineData("", true)]
    [InlineData("Начать игру", true)]
    [InlineData("Start game", true)]
    [InlineData("Oyunu başlat", false)]
    public void TranslationPolicyHandlesLatinSource(string translation, bool needsTranslation)
    {
        var entry = new TranslationEntry { MsgId = "Start game", MsgStr = translation };

        Assert.Equal(needsTranslation, TranslationPolicy.NeedsTranslation(entry));
    }

    [Fact]
    public void MergeKeepsSourceOrderAndNewRecordsAndMatchesContext()
    {
        const string source = """
            # New source comment
            msgctxt "button"
            msgid "Open"
            msgstr ""

            msgid "New game"
            msgstr ""

            msgctxt "state"
            msgid "Open"
            msgstr ""
            """;
        const string previous = """
            msgctxt "state"
            msgid "Open"
            msgstr "Açık"

            msgctxt "button"
            msgid "Open"
            msgstr "Aç"

            msgid "Removed"
            msgstr "Silindi"
            """;

        var output = WriteCatalog(source, previous);

        Assert.Contains("# New source comment", File.ReadAllText(output.FullName));
        var entries = new PoFileHandler().Read(output.FullName);
        Assert.Collection(entries,
            entry => Assert.Equal(("button", "Open", "Aç"), (entry.Context, entry.MsgId, entry.MsgStr)),
            entry => Assert.Equal(("", "New game", ""), (entry.Context, entry.MsgId, entry.MsgStr)),
            entry => Assert.Equal(("state", "Open", "Açık"), (entry.Context, entry.MsgId, entry.MsgStr)));
    }

    [Fact]
    public void PluralOutputWritesBothFormsAndRemovesThirdFormAndContinuation()
    {
        const string source = """
            msgid ""
            msgstr ""
            "Language: ru\n"
            "Plural-Forms: nplurals=3; plural=(n > 1);\n"

            msgctxt "inventory"
            msgid "%d apple"
            msgid_plural "%d apples"
            msgstr[0] "%d яблоко"
            msgstr[2] ""
            "%d яблок"
            """;
        const string previous = """
            msgctxt "inventory"
            msgid "%d apple"
            msgid_plural "%d apples"
            msgstr[0] "%d elma"
            msgstr[1] "%d adet elma"
            """;

        var output = WriteCatalog(source, previous);
        var text = File.ReadAllText(output.FullName);
        Assert.Contains("Language: tr", text);
        Assert.Contains("Plural-Forms: nplurals=2; plural=(n != 1);", text);
        Assert.DoesNotContain("msgstr[2]", text);
        Assert.DoesNotContain("яблок", text);
        Assert.Collection(new PoFileHandler().Read(output.FullName),
            entry => Assert.Equal((0, "%d apple", "%d elma"), (entry.PluralIndex!.Value, entry.MsgId, entry.MsgStr)),
            entry => Assert.Equal((1, "%d apples", "%d adet elma"), (entry.PluralIndex!.Value, entry.MsgId, entry.MsgStr)));
    }

    [Fact]
    public void PluralMergeDoesNotShareTranslationsBetweenDifferentSingularKeys()
    {
        const string source = """
            msgid "One child"
            msgid_plural "%d children"
            msgstr[0] ""
            msgstr[1] ""

            msgid "A child"
            msgid_plural "%d children"
            msgstr[0] ""
            msgstr[1] ""
            """;
        const string previous = """
            msgid "One child"
            msgid_plural "%d children"
            msgstr[0] "Bir çocuk"
            msgstr[1] "%d çocuk"
            """;

        var output = WriteCatalog(source, previous);
        var entries = new PoFileHandler().Read(output.FullName);
        Assert.Equal("%d çocuk", entries[1].MsgStr);
        Assert.Empty(entries[3].MsgStr);
        Assert.Contains("msgstr[1] \"\"", File.ReadAllText(output.FullName));
    }

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("game-locale-tests-");

    public void Dispose()
    {
        foreach (var file in _directory.EnumerateFiles())
            file.Delete();
        _directory.Delete();
    }

    private FileInfo WriteCatalog(string source, string previous)
    {
        var sourcePath = Path.Combine(_directory.FullName, "source.po");
        var previousPath = Path.Combine(_directory.FullName, "previous.po");
        var outputPath = Path.Combine(_directory.FullName, "output.po");
        File.WriteAllText(sourcePath, source);
        File.WriteAllText(previousPath, previous);

        var sourceHandler = new PoFileHandler();
        var sourceEntries = sourceHandler.Read(sourcePath);
        var previousEntries = new PoFileHandler().Read(previousPath);
        sourceHandler.Write(outputPath, TranslationEntryMerger.MergeIntoSource(sourceEntries, previousEntries));
        return new FileInfo(outputPath);
    }
}
