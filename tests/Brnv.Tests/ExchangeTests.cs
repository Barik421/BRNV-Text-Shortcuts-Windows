using System.Text.Json;
using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public sealed class ExchangeTests
{
    [Fact] public void FolderExportIncludesOnlyItsActiveShortcutsAndRoundTrips()
    {
        var folder = new Category(Guid.NewGuid(), "Selected", Guid.NewGuid());
        var inside = new Shortcut { Name = "Inside", Trigger = ";in", Text = "Hello 👋", CategoryId = folder.Id };
        var outside = new Shortcut { Name = "Outside", Trigger = ";out", Text = "Other" };
        var archive = ShortcutExchange.ExportFolder([inside, outside, inside with { Id = Guid.NewGuid(), Deleted = true }], folder);
        Assert.Equal(inside.Id, Assert.Single(archive.Shortcuts).Id);
        Assert.Null(Assert.Single(archive.Categories).ParentId);
        using var db = new Repository(":memory:"); db.Import(JsonSerializer.Serialize(archive));
        Assert.Equal(folder.Id, Assert.Single(db.Categories()).Id);
        Assert.Equal(inside.Text, Assert.Single(db.Shortcuts()).Text);
    }
    [Fact] public void EmptyFolderCanBeTransferredInJson()
    {
        var folder = new Category(Guid.NewGuid(), "Empty");
        var archive = ShortcutExchange.ExportFolder([], folder);
        var preview = ShortcutExchange.Read(JsonSerializer.Serialize(archive), false);
        using var db = new Repository(":memory:"); db.Import(JsonSerializer.Serialize(preview.Prepare([])));
        Assert.Empty(db.Shortcuts()); Assert.Equal(folder, Assert.Single(db.Categories()));
    }
    [Fact] public void ImportDestinationPreservesIdentityWithoutMutatingSource()
    {
        var source = new Category(Guid.NewGuid(), "Source"); var destination = new Category(Guid.NewGuid(), "Destination");
        var shortcut = new Shortcut { Name = "Move", Trigger = ";move", Text = "Text", CategoryId = source.Id };
        var archive = new Archive(1, [shortcut], [source]);
        var mapped = ShortcutExchange.IntoFolder(archive, destination);
        Assert.Equal(destination, Assert.Single(mapped.Categories));
        Assert.Equal(shortcut.Id, Assert.Single(mapped.Shortcuts).Id);
        Assert.Equal(destination.Id, mapped.Shortcuts[0].CategoryId);
        Assert.Equal(source.Id, shortcut.CategoryId);
        using var db = new Repository(":memory:"); db.Import(JsonSerializer.Serialize(mapped)); db.Import(JsonSerializer.Serialize(mapped));
        Assert.Single(db.Shortcuts());
    }
    [Fact] public void ImportDestinationDoesNotSilentlyMoveExistingRecords()
    {
        var source = new Category(Guid.NewGuid(), "Source"); var target = new Category(Guid.NewGuid(), "Target");
        var archive = new Archive(1, [new() { Name = "Keep", Trigger = ";keep", Text = "Original", CategoryId = source.Id }], [source]);
        using var db = new Repository(":memory:"); db.Import(JsonSerializer.Serialize(archive));
        Assert.Throws<ValidationException>(() => db.Import(JsonSerializer.Serialize(ShortcutExchange.IntoFolder(archive, target))));
        Assert.Equal(source.Id, Assert.Single(db.Shortcuts()).CategoryId);
        Assert.Single(db.Categories());
    }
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
