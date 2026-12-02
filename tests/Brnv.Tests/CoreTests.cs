using System.Text.Json;
using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public sealed class CoreTests
{
    private static Shortcut Shortcut(string trigger = ";hello") => new() { Name = "Greeting", Trigger = trigger, Text = "Hello! 👋\nHow can I help?" };
    [Fact] public void ImmediateMatchClearsCandidate()
    {
        var s = Shortcut(); var m = new TriggerMatcher(); m.Configure([s]);
        foreach (var c in ";hell") Assert.Null(m.Feed(c)); Assert.Equal(s, m.Feed('o')); Assert.Null(m.Feed('o'));
    }
    [Fact] public void DelimiterModeResolvesOverlappingTriggers()
    {
        var a = Shortcut(";a"); var ab = Shortcut(";ab"); var m = new TriggerMatcher(); m.Configure([a, ab]);
        foreach (var c in ";ab") Assert.Null(m.Feed(c, true)); Assert.Equal(ab, m.Feed(' ', true));
        Assert.True(TriggerMatcher.HasOverlap([a, ab]));
    }
    [Fact] public void DisabledInjectedAndPartialWordsDoNotExpand()
    {
        var s = Shortcut(); var m = new TriggerMatcher(); m.Configure([s]);
        foreach (var c in "word;hello") Assert.Null(m.Feed(c)); m.Reset();
        foreach (var c in ";hello") Assert.Null(m.Feed(c, injected: true));
        s.Enabled = false; m.Configure([s]); foreach (var c in ";hello") Assert.Null(m.Feed(c));
    }
    [Fact] public void FocusResetDropsCandidate()
    {
        var m = new TriggerMatcher(); m.Configure([Shortcut()]); foreach (var c in ";hel") m.Feed(c); m.Reset(); foreach (var c in "lo") Assert.Null(m.Feed(c));
    }
    [Fact] public void DuplicateValidationAndUnicodeStatistics()
    {
        Assert.Throws<ValidationException>(() => Validation.Shortcut(Shortcut(), [Shortcut()]));
        var s = Shortcut(";a") with { Text = "👋abc" }; Assert.Equal(2, Statistics.Saved(s)); Assert.Equal(0, Statistics.Saved(s with { Text = "a" })); Assert.Equal(2.5, Statistics.Minutes(500, 200));
    }
    [Fact] public void AnalyticsOnlyAllowsNumericCounters()
    {
        var clean = PrivateAnalytics.Sanitize(new Dictionary<string, object> { ["count"] = 4, ["trigger"] = ";secret", ["error"] = "C:/private", ["duration_ms"] = "secret" });
        Assert.Single(clean); Assert.Equal(4, clean["count"]);
        var analytics = new PrivateAnalytics(); var properties = new Dictionary<string, object> { ["count"] = 1 };
        Assert.Null(analytics.Prepare("shortcut_created", properties)); analytics.SetConsent(true);
        Assert.NotNull(analytics.Prepare("shortcut_created", properties)); Assert.Null(analytics.Prepare("unlisted", properties));
        analytics.SetConsent(false); Assert.Null(analytics.Prepare("shortcut_created", properties));
    }
    [Fact] public void AllFeaturesFreeAndCloudUnavailable()
    { Assert.True(new FreeFeatureAccess().Allows("unlimited_shortcuts")); Assert.False(new UnavailableAuthentication().Available); Assert.False(new UnavailableSync().Available); }
}

public sealed class StorageTests : IDisposable
{
    [Fact] public void FolderCreationAndMovePreserveShortcutContentAndUsage()
    {
        using var db = Open(); var s = Sample(); db.Save(s); db.RecordUsage(s.Id, "device", DateTimeOffset.Now);
        var before = Assert.Single(db.Shortcuts());
        var folder = db.CreateFolder(" Work ", [s.Id, s.Id]);
        Assert.Equal("Work", folder.Name); Assert.Null(folder.ParentId);
        var after = Assert.Single(db.Shortcuts()); Assert.Equal(folder.Id, after.CategoryId);
        Assert.Equal(before.Text, after.Text); Assert.Equal(before.Trigger, after.Trigger);
        Assert.Equal(before.UsageCount, after.UsageCount); Assert.Equal(before.LastUsed, after.LastUsed);
        Assert.Equal(before.Revision + 1, after.Revision);
        db.MoveToFolder([s.Id], null); Assert.Null(Assert.Single(db.Shortcuts()).CategoryId);
        Assert.Single(db.Usage());
    }
    [Fact] public void InvalidFolderSelectionDoesNotCreateFolderOrPartiallyMove()
    {
        using var db = Open(); var s = Sample(); db.Save(s);
        Assert.Throws<ValidationException>(() => db.CreateFolder("Work", [s.Id, Guid.NewGuid()]));
        Assert.Empty(db.Categories()); Assert.Null(Assert.Single(db.Shortcuts()).CategoryId);
        var folder = db.CreateFolder("Work", []);
        Assert.Throws<ValidationException>(() => db.MoveToFolder([s.Id, Guid.NewGuid()], folder.Id));
        Assert.Null(Assert.Single(db.Shortcuts()).CategoryId);
        Assert.Throws<ValidationException>(() => db.MoveToFolder([s.Id], Guid.NewGuid()));
    }
    [Fact] public void FolderNamesAreValidatedAndOldHierarchyIsPreserved()
    {
        using var db = Open(); var parent = db.CreateFolder("Work", []);
        var legacy = new Category(Guid.NewGuid(), "Legacy", parent.Id); db.SaveCategory(legacy);
        Assert.Throws<ValidationException>(() => db.CreateFolder(" work ", []));
        Assert.Throws<ValidationException>(() => db.CreateFolder(" ", []));
        Assert.Throws<ValidationException>(() => db.CreateFolder(new string('x', 121), []));
        Assert.Equal(legacy, db.Categories().Single(c => c.Id == legacy.Id));
    }
    private readonly string directory = Path.Combine(Path.GetTempPath(), "brnv-tests-" + Guid.NewGuid());
    private Repository Open(string name = "library.db") => new(Path.Combine(directory, name));
    private static Shortcut Sample(string trigger = ";hello") => new() { Name = "Hello", Trigger = trigger, Text = "Вітаю! 👋\nHello" };
    [Fact] public void CreateEditDeleteAndReopen()
    {
        var s = Sample(); using (var db = Open()) { db.Save(s); s.Text = "Updated"; db.Save(s); }
        using (var db = Open()) { Assert.Equal("Updated", Assert.Single(db.Shortcuts()).Text); db.Delete(s); Assert.Empty(db.Shortcuts()); Assert.True(Assert.Single(db.Shortcuts(true)).Deleted); }
    }
    [Fact] public void InitializationMigrationIsIdempotent()
    { using (var db = Open()) db.Save(Sample()); using (var db = Open()) Assert.Single(db.Shortcuts()); }
    [Fact] public void DuplicateTriggersDoNotOverwrite()
    { using var db = Open(); db.Save(Sample()); Assert.Throws<ValidationException>(() => db.Save(Sample())); Assert.Single(db.Shortcuts()); }
    [Fact] public void ExportImportRoundtripAndIdempotency()
    {
        using var a = Open(); var c = new Category(Guid.NewGuid(), "Підтримка"); a.SaveCategory(c); var s = Sample() with { CategoryId = c.Id, Favorite = true }; a.Save(s);
        using var b = Open("other.db"); b.Import(a.Export()); b.Import(a.Export()); Assert.Equal(s.Text, Assert.Single(b.Shortcuts()).Text); Assert.Equal(c, Assert.Single(b.Categories()));
    }
    [Fact] public void InvalidImportIsAtomic()
    {
        using var db = Open(); db.Save(Sample());
        var archive = new Archive(1, [Sample(";other"), Sample()], []);
        Assert.Throws<ValidationException>(() => db.Import(JsonSerializer.Serialize(archive))); Assert.Single(db.Shortcuts());
        Assert.Throws<ValidationException>(() => db.Import("{}")); Assert.Throws<ValidationException>(() => db.Import("not json"));
    }
    [Fact] public void ConflictingIdsAndCategoryCyclesAreRejected()
    {
        using var db = Open(); var s = Sample(); db.Save(s);
        Assert.Throws<ValidationException>(() => db.Import(JsonSerializer.Serialize(new Archive(1, [s with { Text = "changed" }], []))));
        var id = Guid.NewGuid(); Assert.Throws<ValidationException>(() => db.Import(JsonSerializer.Serialize(new Archive(1, [], [new(id, "cycle", id)]))));
    }
    [Fact] public void SuccessfulUsagePersistsPerDeviceAndResets()
    {
        using var db = Open(); var s = Sample(); db.Save(s); db.RecordUsage(s.Id, "device-a", DateTimeOffset.Now); db.RecordUsage(s.Id, "device-b", DateTimeOffset.Now);
        Assert.Equal(2, db.Usage().Count); Assert.Equal(2, Assert.Single(db.Shortcuts()).UsageCount); Assert.Equal(2 * Statistics.Saved(s), db.Usage().Sum(x => x.Characters)); db.ResetStatistics(); Assert.Empty(db.Usage()); Assert.Equal(0, Assert.Single(db.Shortcuts()).UsageCount);
    }
    [Fact] public void OnlineBackupAndRestorePreserveLibrary()
    {
        using var db = Open(); var s = Sample(); db.Save(s); var backup = Path.Combine(directory, "copy.brnvbackup"); db.Backup(backup); db.Delete(s); db.Restore(backup); Assert.Equal(s.Text, Assert.Single(db.Shortcuts()).Text);
    }
    [Fact] public void PreferencesPersistWithoutAccount()
    { using var db = Open(); db.SaveSettings(new Settings { Language = "uk", AnalyticsConsent = false }); Assert.Equal("uk", db.LoadSettings().Language); Assert.False(db.LoadSettings().AnalyticsConsent); }
    [Fact] public void RestoreKeepsLocalIdentityAndWithdrawsConsent()
    {
        using var a = Open(); a.SaveSettings(new Settings { DeviceId = "a", InstallationId = "install-a", AnalyticsConsent = true });
        var path = Path.Combine(directory, "source.brnvbackup"); a.Backup(path);
        using var b = Open("target.db"); b.SaveSettings(new Settings { DeviceId = "b", InstallationId = "install-b" }); b.Restore(path);
        Assert.Equal("b", b.LoadSettings().DeviceId); Assert.Equal("install-b", b.LoadSettings().InstallationId); Assert.False(b.LoadSettings().AnalyticsConsent);
    }
    [Fact] public void FutureDatabaseSchemaIsRefused()
    {
        using (var db = Open()) db.Save(Sample());
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(directory, "library.db")}"); connection.Open();
        using var command = connection.CreateCommand(); command.CommandText = "PRAGMA user_version=999"; command.ExecuteNonQuery();
        Assert.Throws<InvalidDataException>(() => Open());
    }
    [Fact] public void MalformedBackupDoesNotReplaceCurrentData()
    {
        using var db = Open(); var s = Sample(); db.Save(s);
        var path = Path.Combine(directory, "bad.brnvbackup"); File.WriteAllText(path, "not a database");
        Assert.ThrowsAny<Exception>(() => db.Restore(path)); Assert.Equal(s.Id, Assert.Single(db.Shortcuts()).Id);
    }
    [Fact] public void ImportDoesNotDuplicateUsage()
    {
        using var a = Open(); var s = Sample(); a.Save(s); a.RecordUsage(s.Id, "a", DateTimeOffset.Now);
        using var b = Open("other.db"); b.Import(a.Export()); Assert.Equal(0, Assert.Single(b.Shortcuts()).UsageCount); Assert.Empty(b.Usage());
    }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
