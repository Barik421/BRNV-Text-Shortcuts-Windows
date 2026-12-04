using System.Text.Json;
using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public sealed class ExchangeTests
{
    private static string External(string text = "  Hello 👋\r\nNext  ", string type = "text", string html = "") =>
        JsonSerializer.Serialize(new { version = 7, folders = new[] { new { name = "Work", snippets = new[] { new { name = "Greeting", shortcut = ";hello", type, text, html } } } } });
    [Fact] public void FolderJsonPreservesTextFolderAndStableIds()
    {
        var a = ShortcutExchange.Read(External(), false); var archive = a.Prepare([]);
        var s = Assert.Single(archive.Shortcuts); Assert.Equal("  Hello 👋\r\nNext  ", s.Text);
        Assert.Equal(Assert.Single(archive.Categories).Id, s.CategoryId);
        Assert.Equal(s.Id, Assert.Single(ShortcutExchange.Read(External(), false).Prepare([]).Shortcuts).Id);
        using var db = new Repository(":memory:"); db.Import(JsonSerializer.Serialize(archive)); db.Import(JsonSerializer.Serialize(a.Prepare(db.Categories())));
        Assert.Single(db.Shortcuts()); Assert.Single(db.Categories());
    }
    [Fact] public void RichTextPrefersPlainAlternativeAndWarns()
    {
        var preview = ShortcutExchange.Read(External("Exact\ntext", "html", "<b>Other</b>"), false);
        Assert.True(preview.FormattingRemoved); Assert.Equal("Exact\ntext", Assert.Single(preview.Rows).Text);
        var fallback = ShortcutExchange.Read(External("", "html", "<p>Hello&nbsp;👋<br>Next &amp; final</p><script>doNotRun()</script>"), false);
        Assert.Equal("Hello\u00a0👋\nNext & final\n", Assert.Single(fallback.Rows).Text);
    }
    [Fact] public void HeaderlessCsvConvertsHtmlAndRetainsMissingTriggerForReview()
    {
        var preview = ShortcutExchange.Read(",\"<span>First</span>\"\r\n;ok,\"<div>Second<br>line</div>\"", true);
        Assert.Equal(2, preview.Rows.Count); Assert.True(preview.FormattingRemoved);
        Assert.Equal("", preview.Rows[0].Trigger); Assert.Throws<ValidationException>(() => preview.Prepare([]));
        preview.Rows[0].Trigger = ";first";
        var ready = preview.Prepare([]); Assert.Equal(2, ready.Shortcuts.Count); Assert.Equal(";first", ready.Shortcuts[0].Name);
        preview.Rows[0].Included = false; Assert.Single(preview.Prepare([]).Shortcuts);
    }
    [Fact] public void CsvExportRoundtripPreservesWhitespaceQuotesFlagsAndLiteralMarkup()
    {
        var folder = new Category(Guid.NewGuid(), "Work, team");
        var original = new Shortcut { Name = "A \"quote\"", Trigger = ";hello", Text = "  <b>literal</b>,\r\n👨‍👩‍👧‍👦\n\t ", CategoryId = folder.Id, Enabled = false, Favorite = true };
        var csv = "\uFEFF" + ShortcutExchange.ExportCsv([original], [folder]);
        var preview = ShortcutExchange.Read(csv, true); Assert.False(preview.FormattingRemoved);
        var roundtrip = Assert.Single(preview.Prepare([folder]).Shortcuts);
        Assert.Equal(original.Id, roundtrip.Id); Assert.Equal(original.Name, roundtrip.Name); Assert.Equal(original.Text, roundtrip.Text);
        Assert.Equal(folder.Id, roundtrip.CategoryId); Assert.False(roundtrip.Enabled); Assert.True(roundtrip.Favorite);
    }
    [Fact] public void NativeJsonKeepsIdentityAndRejectsFutureSchema()
    {
        var archive = new Archive(1, [new() { Name = "Native", Trigger = ";a", Text = "Native" }], []);
        var parsed = ShortcutExchange.Read(JsonSerializer.Serialize(archive), false);
        Assert.NotNull(parsed.Native); Assert.Equal(archive.Shortcuts[0].Id, parsed.Prepare([]).Shortcuts[0].Id);
        Assert.Throws<ValidationException>(() => ShortcutExchange.Read(JsonSerializer.Serialize(archive with { SchemaVersion = 99 }), false));
    }
    [Fact] public void DynamicCommandsAreFlaggedAndNeverExecuted()
    {
        var preview = ShortcutExchange.Read(External("Hello {formtext: name=Name} {clipboard}"), false);
        Assert.True(preview.TemplatesPresent); Assert.Equal("Hello {formtext: name=Name} {clipboard}", preview.Rows[0].Text);
    }
    [Theory]
    [InlineData("\"unterminated,text")]
    [InlineData("\"field\"junk,text")]
    [InlineData("bad\"quote,text")]
    [InlineData("a,b,c,d")]
    [InlineData("trigger,text,trigger\n;a,x,;b")]
    public void MalformedOrAmbiguousCsvIsRejected(string csv)
    { Assert.Throws<ValidationException>(() => ShortcutExchange.Read(csv, true)); }
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("{\"version\":8,\"folders\":[]}")]
    [InlineData("{\"version\":7,\"folders\":[{\"name\":\"A\"}]}")]
    public void UnsupportedJsonIsRejected(string json)
    { Assert.Throws<ValidationException>(() => ShortcutExchange.Read(json, false)); }
    [Fact] public void ConflictsDoNotPartiallyImportExternalRecords()
    {
        using var db = new Repository(":memory:");
        var original = new Shortcut { Name = "Existing", Trigger = ";taken", Text = "Keep" }; db.Save(original);
        var preview = ShortcutExchange.Read(";new,New\r\n;taken,Conflict", true);
        Assert.Throws<ValidationException>(() => db.Import(JsonSerializer.Serialize(preview.Prepare([]))));
        Assert.Equal(original.Id, Assert.Single(db.Shortcuts()).Id);
        var repeated = ShortcutExchange.Read(";a,One\r\n;a,Two", true);
        Assert.Throws<ValidationException>(() => repeated.Prepare([]));
    }
    [Fact] public void CsvParserPreservesEmbeddedCrLfAndEscapedQuotes()
    {
        var row = Assert.Single(ShortcutExchange.CsvRecords("\";a\",\"a,\"\"b\"\"\r\nc\"\r\n"));
        Assert.Equal(new[] { ";a", "a,\"b\"\r\nc" }, row);
    }
    [Fact] public void ThreeColumnCsvPreservesOptionalName()
    {
        var preview = ShortcutExchange.Read(";hello,\"<b>Hello</b>\",Greeting\r\n;bye,Bye,", true);
        Assert.Equal("Greeting", preview.Rows[0].Name);
        Assert.Equal("Hello", preview.Rows[0].Text);
        Assert.Equal(";bye", preview.Prepare([]).Shortcuts[1].Name);
    }
    [Fact] public void AmbiguousExistingFoldersRequireResolution()
    {
        var preview = ShortcutExchange.Read(External(), false);
        Assert.Throws<ValidationException>(() => preview.Prepare([new(Guid.NewGuid(), "Work"), new(Guid.NewGuid(), "Work")]));
    }
}
