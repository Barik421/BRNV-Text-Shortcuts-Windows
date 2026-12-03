using System.Text.Json;
using Brnv.Core;
using Brnv.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Brnv.Tests;

public sealed class AutomaticBackupTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "brnv-auto-tests-" + Guid.NewGuid());
    private string Database => Path.Combine(directory, "library.db");
    private string Copies => Path.Combine(directory, "backups");
    private readonly DateTimeOffset start = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private AutomaticBackupService Service() => new(Database, Copies);
    private void Seed()
    {
        using var db = new Repository(Database);
        db.Save(new Shortcut { Name = "Synthetic", Trigger = ";backup", Text = "  👋🏽\r\nKeep spaces  " });
        db.SaveSettings(new Settings { AutomaticBackups = true, DeviceId = "source" });
    }
    [Fact] public async Task DisabledDoesNotCreateDirectoryOrDatabase()
    {
        var result = await Service().CheckAsync(false, start);
        Assert.False(result.Failed); Assert.Empty(result.Copies); Assert.False(Directory.Exists(directory));
    }
    [Fact] public async Task FirstCopyIsRestorableAndOnlyDueAfterOneDay()
    {
        Seed(); var service = Service();
        var first = await service.CheckAsync(true, start); Assert.False(first.Failed);
        var copy = Assert.Single(first.Copies); Assert.Equal(start, copy.Created);
        Assert.Single((await service.CheckAsync(true, start.AddHours(23))).Copies);
        var next = await service.CheckAsync(true, start.AddDays(1)); Assert.Equal(2, next.Copies.Count); var updated = next.Copies[0];
        Assert.Equal(start.AddDays(1), updated.Created); Assert.True(File.Exists(copy.Path));
        using var target = new Repository(Path.Combine(directory, "restore.db"));
        var identity = target.LoadSettings().DeviceId; target.SaveSettings(new Settings { DeviceId = identity });
        target.Restore(updated.Path); Assert.Equal("  👋🏽\r\nKeep spaces  ", Assert.Single(target.Shortcuts()).Text);
        Assert.Equal(identity, target.LoadSettings().DeviceId); Assert.True(target.LoadSettings().AutomaticBackups);
        Assert.Empty(Directory.GetFiles(Copies, "*.partial"));
    }
    [Fact] public async Task RetainsTwoWithoutDeletingManualRecoveryOrUnrecognizedFiles()
    {
        Seed(); Directory.CreateDirectory(Copies);
        var keep = new[] { "manual.brnvbackup", "before-restore.brnvbackup", "auto-invalid.brnvbackup", "auto-orphan.brnvbackup.partial" };
        foreach (var name in keep) File.WriteAllText(Path.Combine(Copies, name), "sentinel");
        var service = Service(); BackupResult? result = null;
        for (var day = 0; day < 10; day++) { result = await service.CheckAsync(true, start.AddDays(day)); Assert.False(result.Failed); }
        Assert.Equal(2, result!.Copies.Count); Assert.Equal(start.AddDays(9), result.Copies[0].Created);
        Assert.Equal(start.AddDays(8), result.Copies[^1].Created);
        foreach (var name in keep) Assert.Equal("sentinel", File.ReadAllText(Path.Combine(Copies, name)));
        Assert.Equal(2, (await service.CheckAsync(false, start.AddDays(20))).Copies.Count);
    }
    [Fact] public async Task ConcurrentChecksPublishOneCopy()
    {
        Seed(); var service = Service();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.CheckAsync(true, start)));
        Assert.All(results, r => { Assert.False(r.Failed); Assert.Single(r.Copies); });
        Assert.Single(Directory.GetFiles(Copies, "*.brnvbackup"));
    }
    [Fact] public async Task LegacyCopiesAreRemovedOnlyAfterSuccessfulReplacement()
    {
        Seed(); Directory.CreateDirectory(Copies);
        using (var db = new Repository(Database))
            for (var day = 0; day < 7; day++)
                db.Backup(Path.Combine(Copies, $"auto-{start.AddDays(day).UtcDateTime:yyyyMMdd'T'HHmmssfffffff'Z'}-{Guid.NewGuid():N}.brnvbackup"));
        SetVersion(999);
        var service = Service(); Assert.True((await service.CheckAsync(true, start.AddDays(8))).Failed);
        Assert.Equal(7, Directory.GetFiles(Copies, "*.brnvbackup").Length);
        SetVersion(1);
        Assert.Equal(2, (await service.CheckAsync(true, start.AddDays(8))).Copies.Count);
        Assert.Equal(2, Directory.GetFiles(Copies, "*.brnvbackup").Length);
    }
    [Fact] public async Task FailedNewCopyPreservesAllPreviousCopiesAndCanRetry()
    {
        Seed(); var service = Service();
        for (var day = 0; day < 7; day++) Assert.False((await service.CheckAsync(true, start.AddDays(day))).Failed);
        var before = Directory.GetFiles(Copies).ToDictionary(p => p, File.ReadAllBytes);
        SetVersion(999);
        var failed = await service.CheckAsync(true, start.AddDays(7)); Assert.True(failed.Failed); Assert.Equal(2, failed.Copies.Count);
        foreach (var entry in before) Assert.Equal(entry.Value, File.ReadAllBytes(entry.Key));
        Assert.Empty(Directory.GetFiles(Copies, "*.partial"));
        SetVersion(1); var retry = await service.CheckAsync(true, start.AddDays(7)); Assert.False(retry.Failed); Assert.Equal(2, retry.Copies.Count);
    }
    [Fact] public async Task MissingSourceIsNotSilentlyInitialized()
    {
        var result = await Service().CheckAsync(true, start);
        Assert.True(result.Failed); Assert.False(File.Exists(Database)); Assert.Empty(Directory.GetFiles(Copies));
    }
    [Fact] public async Task BlockedDestinationReportsFailureWithoutChangingSource()
    {
        Seed(); File.WriteAllText(Copies, "blocked");
        var result = await Service().CheckAsync(true, start); Assert.True(result.Failed);
        using var db = new Repository(Database); Assert.Single(db.Shortcuts()); Assert.Equal("blocked", File.ReadAllText(Copies));
    }
    [Fact] public async Task ClockMovingBackDoesNotProduceBackupStorm()
    {
        Seed(); var service = Service(); await service.CheckAsync(true, start);
        Assert.Single((await service.CheckAsync(true, start.AddDays(-1))).Copies);
    }
    [Fact] public void PreferenceDefaultsOnAndRespectsExplicitOptOut()
    {
        Assert.True(JsonSerializer.Deserialize<Settings>("{}")!.AutomaticBackups);
        var settings = new Settings(); settings.CopyFrom(new Settings { AutomaticBackups = true }); Assert.True(settings.AutomaticBackups);
        using var db = new Repository(Database); db.SaveSettings(settings); Assert.True(db.LoadSettings().AutomaticBackups);
        settings.CopyFrom(new Settings { AutomaticBackups = false }); Assert.False(settings.AutomaticBackups);
        db.SaveSettings(settings); Assert.False(db.LoadSettings().AutomaticBackups);
        Assert.False(JsonSerializer.Deserialize<Settings>("{\"AutomaticBackups\":false}")!.AutomaticBackups);
    }
    private void SetVersion(int version)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database, Pooling = false }.ToString());
        connection.Open(); using var cmd = connection.CreateCommand(); cmd.CommandText = $"PRAGMA user_version={version}"; cmd.ExecuteNonQuery();
    }
    public void Dispose() { SqliteConnection.ClearAllPools(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
