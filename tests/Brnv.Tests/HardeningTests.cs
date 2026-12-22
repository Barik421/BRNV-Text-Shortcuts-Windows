using System.Diagnostics;
using System.Text.Json;
using Brnv.Core;
using Brnv.Desktop;
using Brnv.Storage;
using Xunit;
using Xunit.Abstractions;

namespace Brnv.Tests;

public sealed class HardeningTests(ITestOutputHelper output) : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "brnv-hardening-" + Guid.NewGuid());
    private Repository Open(string name = "library.db") => new(Path.Combine(directory, name));
    private static Shortcut Sample(string text, string trigger = ";sample") => new() { Name = "Synthetic", Trigger = trigger, Text = text };
    [Fact]
    public void ThreeHundredShortcutsFullLifecycleStress()
    {
        using var db = Open("stress300.db");
        var folders = Enumerable.Range(0, 6).Select(i => db.CreateFolder($"Stress folder {i}", [])).ToArray();
        var values = Enumerable.Range(0, 300).Select(i => new Shortcut
        {
            Name = $"Stress {i:D3}", Trigger = $";stress{i:D3}", CategoryId = folders[i % 6].Id,
            Text = $"  marker{i:D3} 👋🏽 👨‍👩‍👧‍👦 🇺🇦\r\n\t" + new string(' ', i % 10 == 0 ? 10000 : 20) +
                string.Concat(Enumerable.Repeat("Unicode Україна 中文, \"quote\"\r\n", i % 10 == 0 ? 1000 : 2)) + "  end  ",
            Favorite = i % 3 == 0, Enabled = i % 10 != 0
        }).ToArray();
        var timer = Stopwatch.StartNew();
        foreach (var value in values) db.Save(value);
        output.WriteLine($"300 individual SQLite saves: {timer.Elapsed.TotalMilliseconds:F1} ms");
        Assert.Equal(300, db.Shortcuts().Count);
        using (var reopened = Open("stress300.db"))
            Assert.Equal(values.OrderBy(s => s.Id).Select(s => s.Text), reopened.Shortcuts().OrderBy(s => s.Id).Select(s => s.Text));

        timer.Restart(); var vm = new MainViewModel(db, new Settings { NumberShortcuts = true });
        for (var i = 0; i < 300; i++)
        {
            vm.Search = $"marker{i:D3}";
            Assert.Equal(values[i].Id, Assert.Single(vm.Items).Model.Id);
        }
        output.WriteLine($"ViewModel load and 300 content searches: {timer.Elapsed.TotalMilliseconds:F1} ms");
        vm.Search = ""; vm.Section = "Favorites"; vm.Refresh(false); Assert.Equal(100, vm.Items.Count);
        vm.Section = "All"; vm.CategoryFilter = folders[0].Id; Assert.Equal(50, vm.Items.Count);
        vm.CategoryFilter = null; vm.Filter = 2;
        Assert.Equal(260, vm.Items.Count); // 30 disabled + 230 outside the Free selection
        vm.SetPlan(ProductPlan.Pro);
        Assert.Equal(values.Count(s=>!s.Enabled), vm.Items.Count);
        vm.Filter = 0; vm.Sort = 1; Assert.Equal(300, vm.Items.Count);
        Assert.All(vm.Items, row => Assert.True(row.Text.Length <= 241));

        timer.Restart(); var matcher = new TriggerMatcher(); matcher.Configure(values);
        for (var repeat = 0; repeat < 100; repeat++)
            foreach (var value in values)
            {
                matcher.Reset(); Shortcut? match = null;
                foreach (var c in value.Trigger) match = matcher.Feed(c);
                Assert.Equal(value.Enabled ? value.Id : (Guid?)null, match?.Id);
            }
        output.WriteLine($"30,000 trigger attempts (27,000 enabled): {timer.Elapsed.TotalMilliseconds:F1} ms");
        foreach (var value in values)
        {
            var rebuilt = new string(TextInsertion.Batches(value.Text).SelectMany(b => b).Select(s => s.Value).ToArray());
            Assert.Equal(value.Text.Replace("\r\n", "\n"), rebuilt);
        }
        timer.Restart();
        using var jsonDb = Open("stress300-json.db"); jsonDb.Import(db.Export()); jsonDb.Import(db.Export());
        var csv = ShortcutExchange.ExportCsv(db.Shortcuts(), db.Categories());
        var preview = ShortcutExchange.Read(csv, true);
        using var csvDb = Open("stress300-csv.db");
        csvDb.Import(JsonSerializer.Serialize(preview.Prepare([])));
        csvDb.Import(JsonSerializer.Serialize(preview.Prepare(csvDb.Categories())));
        foreach (var target in new[] { jsonDb, csvDb })
        {
            var restored = target.Shortcuts().ToDictionary(s => s.Id);
            Assert.Equal(300, restored.Count); Assert.Equal(6, target.Categories().Count);
            foreach (var value in values)
            {
                Assert.Equal(value.Text, restored[value.Id].Text);
                Assert.Equal(value.Trigger, restored[value.Id].Trigger);
                Assert.Equal(value.Favorite, restored[value.Id].Favorite);
                Assert.Equal(value.Enabled, restored[value.Id].Enabled);
            }
        }
        output.WriteLine($"JSON/CSV export, import and repeat imports: {timer.Elapsed.TotalMilliseconds:F1} ms");
        var folderArchive = ShortcutExchange.ExportFolder(values, folders[0]); Assert.Equal(50, folderArchive.Shortcuts.Count);
        var backup = Path.Combine(directory, "stress300.brnvbackup"); db.Backup(backup);
        timer.Restart();
        foreach (var value in values.Take(30)) db.Save(value with { Text = "Edited" });
        foreach (var value in values.Skip(30).Take(30)) db.Delete(value with { });
        Assert.Equal(270, db.Shortcuts().Count); db.Restore(backup);
        Assert.Equal(values.OrderBy(s => s.Id).Select(s => s.Text), db.Shortcuts().OrderBy(s => s.Id).Select(s => s.Text));
        output.WriteLine($"30 edits, 30 deletions and restore of all 300: {timer.Elapsed.TotalMilliseconds:F1} ms");
    }
    [Fact]
    public void NumberingDefaultsOffPersistsAndFollowsVisibleOrder()
    {
        using var db = Open();
        var a = Sample("first", ";first") with { Name = "Alpha", Favorite = true };
        var b = Sample("second", ";second") with { Name = "Beta", UsageCount = 5 };
        db.Save(a); db.Save(b);
        var settings = JsonSerializer.Deserialize<Settings>("{}")!;
        Assert.False(settings.NumberShortcuts);
        var vm = new MainViewModel(db, settings);
        Assert.All(vm.Items, row => Assert.Equal(row.Name, row.DisplayName));
        settings.CopyFrom(new Settings { NumberShortcuts = true }); db.SaveSettings(settings);
        Assert.True(db.LoadSettings().NumberShortcuts); vm.Refresh(false);
        Assert.Equal(new[] { "1. Alpha", "2. Beta" }, vm.Items.Select(r => r.DisplayName));
        vm.Sort = 1; Assert.Equal(new[] { "1. Beta", "2. Alpha" }, vm.Items.Select(r => r.DisplayName));
        vm.Search = "first"; Assert.Equal("1. Alpha", Assert.Single(vm.Items).DisplayName);
        vm.Search = ""; vm.Section = "Favorites"; vm.Refresh(false);
        Assert.Equal("1. Alpha", Assert.Single(vm.Items).DisplayName);
        var folder = db.CreateFolder("Work", [b.Id]); vm.Reload(); vm.Section = "Folder"; vm.CategoryFilter = folder.Id;
        Assert.Equal("1. Beta", Assert.Single(vm.Items).DisplayName);
        settings.NumberShortcuts = false; vm.Refresh(false); Assert.Equal("Beta", Assert.Single(vm.Items).DisplayName);
        Assert.Equal(new[] { "Alpha", "Beta" }, db.Shortcuts().OrderBy(s => s.Name).Select(s => s.Name));
    }

    public static IEnumerable<object[]> TextCases()
    {
        yield return ["  leading" + new string(' ', 10000) + "trailing  "];
        yield return ["\tfirst\r\n\r\nsecond\n\nthird\rfinal\t"];
        yield return ["👋🏽 👨‍👩‍👧‍👦 🇺🇦 ❤️ e\u0301 中文 日本語 한국어"];
        yield return [string.Concat(Enumerable.Repeat("  Україна 👋🏽\t\r\n", 20000))];
    }
    [Theory, MemberData(nameof(TextCases))]
    public void TextSurvivesStorageImportAndBackupExactly(string text)
    {
        using var a = Open(); var s = Sample(text); a.Save(s);
        Assert.Equal(text, Assert.Single(a.Shortcuts()).Text);
        using var b = Open("import.db"); b.Import(a.Export()); Assert.Equal(text, Assert.Single(b.Shortcuts()).Text);
        var backup = Path.Combine(directory, "copy.brnvbackup"); a.Backup(backup);
        a.Save(s with { Text = "Changed" }); a.Restore(backup);
        Assert.Equal(text, Assert.Single(a.Shortcuts()).Text);
        using var recovery = new Repository(Assert.Single(Directory.GetFiles(Path.Combine(directory, "recovery"))));
        Assert.Equal("Changed", Assert.Single(recovery.Shortcuts()).Text);
    }
    [Theory, MemberData(nameof(TextCases))]
    public void InsertionBatchesKeepWhitespaceAndEmoji(string text)
    {
        var batches = TextInsertion.Batches(text, 17).ToArray();
        Assert.All(batches, batch =>
        {
            Assert.InRange(batch.Length, 1, 17);
            Assert.False(char.IsHighSurrogate(batch[^1].Value));
            Assert.False(char.IsLowSurrogate(batch[0].Value));
        });
        var reconstructed = new string(batches.SelectMany(b => b).Select(s => s.Value).ToArray());
        Assert.Equal(text.Replace("\r\n", "\n").Replace('\r', '\n'), reconstructed);
    }
    [Fact]
    public void FolderRenameAndDeletePreserveContentAndStatistics()
    {
        using var db = Open(); var s = Sample("Keep 👋  text"); db.Save(s);
        var folder = db.CreateFolder("Work", [s.Id]); var other = db.CreateFolder("Other", []);
        db.RecordUsage(s.Id, "test", DateTimeOffset.Now);
        db.RenameFolder(folder.Id, " Renamed ");
        Assert.Equal("Renamed", db.Categories().Single(c => c.Id == folder.Id).Name);
        Assert.Throws<ValidationException>(() => db.RenameFolder(folder.Id, other.Name));
        var before = Assert.Single(db.Shortcuts());
        var child = new Category(Guid.NewGuid(), "Legacy", folder.Id); db.SaveCategory(child);
        db.DeleteFolder(folder.Id);
        var after = Assert.Single(db.Shortcuts());
        Assert.Null(after.CategoryId); Assert.Equal(before.Id, after.Id); Assert.Equal(before.Text, after.Text);
        Assert.Equal(before.UsageCount, after.UsageCount); Assert.Equal(before.LastUsed, after.LastUsed);
        Assert.Single(db.Usage()); Assert.Null(db.Categories().Single(c => c.Id == child.Id).ParentId);
        Assert.Throws<ValidationException>(() => db.DeleteFolder(folder.Id));
    }
    [Fact]
    public void CorruptFolderHierarchyCannotReplaceLibrary()
    {
        using var db = Open(); db.Save(Sample("Keep"));
        using var source = Open("source.db"); source.Save(Sample("Incoming"));
        var a = new Category(Guid.NewGuid(), "A"); var b = new Category(Guid.NewGuid(), "B", a.Id);
        source.SaveCategory(a); source.SaveCategory(b); source.SaveCategory(a with { ParentId = b.Id });
        var path = Path.Combine(directory, "cycle.brnvbackup"); source.Backup(path);
        Assert.Throws<ValidationException>(() => db.Restore(path)); Assert.Equal("Keep", Assert.Single(db.Shortcuts()).Text);
    }
    [Fact]
    public void TenThousandShortcutsImportSearchAndMatch()
    {
        using var db = Open();
        var records = Enumerable.Range(0, 10000).Select(i => Sample("  Synthetic 👋\n" + i, $";t{i:D5}") with { Name = $"Item {i:D5}" }).ToList();
        var json = JsonSerializer.Serialize(new Archive(1, records, [])); var watch = Stopwatch.StartNew();
        db.Import(json); output.WriteLine($"Import 10000: {watch.ElapsedMilliseconds} ms");
        watch.Restart(); var vm = new MainViewModel(db, new Settings());
        output.WriteLine($"Load view model 10000: {watch.ElapsedMilliseconds} ms"); Assert.Equal(10000, vm.Items.Count);
        watch.Restart(); vm.Search = "09999"; Assert.Single(vm.Items);
        output.WriteLine($"Cached search 10000: {watch.ElapsedMilliseconds} ms");
        var matcher = new TriggerMatcher(); watch.Restart(); matcher.Configure(records);
        output.WriteLine($"Configure matcher 10000: {watch.ElapsedMilliseconds} ms");
        watch.Restart();
        foreach (var record in records) { Shortcut? found = null; foreach (var c in record.Trigger) found = matcher.Feed(c); Assert.Equal(record.Id, found?.Id); }
        output.WriteLine($"Match 10000 synthetic triggers: {watch.ElapsedMilliseconds} ms");
    }
    [Fact]
    public void SearchUsesCacheAndFindsTextBeyondCardPreview()
    {
        var db = Open(); db.Save(Sample(new string(' ', 239) + "👋" + new string('x', 5000) + "needle"));
        var vm = new MainViewModel(db, new Settings()); db.Dispose();
        vm.Search = "needle"; var row = Assert.Single(vm.Items);
        Assert.True(row.Text.Length <= 241); Assert.False(char.IsHighSurrogate(row.Text[^2]));
        Assert.EndsWith("needle", row.Model.Text);
        vm.Search = "absent"; Assert.Empty(vm.Items);
    }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
