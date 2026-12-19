using Brnv.Core;
using Brnv.Storage;
using Xunit;
using Microsoft.Data.Sqlite;

namespace Brnv.Tests;

public class TrashTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private static Shortcut Sample(string trigger) => new() { Name = "Test", Trigger = trigger, Text = "Hello", Favorite = true };

    [Fact]
    public void LegacyBackupMigratesAndInvalidTrashCannotReplaceLibrary()
    {
        var directory = Directory.CreateTempSubdirectory("brnv-trash-");
        var path = Path.Combine(directory.FullName, "library.backup");
        try
        {
            using var db = new Repository(path + ".source");
            var s = Sample(";hi");
            db.Save(s);
            db.Delete(s);
            db.Backup(path);
            void Modify(string sql)
            {
                using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
            Modify("DROP TABLE removed_folders; PRAGMA user_version=1");
            using var target = new Repository(path + ".target");
            target.Restore(path);
            target.RestoreItem(Assert.Single(target.Trash()));
            Assert.Equal(s.Id, Assert.Single(target.Shortcuts()).Id);
            db.Backup(path);
            Modify("INSERT INTO removed_folders VALUES('bad','{}')");
            Assert.Throws<ValidationException>(() => target.Restore(path));
            Assert.Equal(s.Id, Assert.Single(target.Shortcuts()).Id);
        }
        finally { SqliteConnection.ClearAllPools(); directory.Delete(true); }
    }

    [Fact]
    public void ExpiryIsExactAndFolderDeletionDoesNotExtendIt()
    {
        var clock = new Clock();
        using var db = new Repository(":memory:", clock);
        var s = Sample(";hi");
        db.Save(s);
        var folder = db.CreateFolder("Work", [s.Id]);
        db.DeleteMany([s.Id]);
        clock.Now = clock.Now.AddDays(29);
        db.DeleteFolder(folder.Id);
        var item = db.Trash().Single(x => !x.IsFolder);
        clock.Now = clock.Now.AddDays(1);
        Assert.Throws<ValidationException>(() => db.RestoreItem(item));
        Assert.True(Assert.Single(db.Trash()).IsFolder);
        Assert.Empty(db.Shortcuts(true));
        clock.Now = clock.Now.AddDays(29);
        Assert.Empty(db.Trash());
    }

    [Fact]
    public void RestoreDoesNotStealMovedMembersOrOverwriteTriggers()
    {
        using var db = new Repository(":memory:");
        var a = Sample(";one") with { Aliases = [";hey"] };
        var b = Sample(";two");
        db.Save(a); db.Save(b);
        var f = db.CreateFolder("A", [a.Id,b.Id]);
        db.DeleteFolder(f.Id);
        var other = db.CreateFolder("B", [b.Id]);
        db.RestoreItem(Assert.Single(db.Trash()));
        Assert.Equal(other.Id, db.Shortcuts().Single(x => x.Id == b.Id).CategoryId);
        Assert.Equal(f.Id, db.Shortcuts().Single(x => x.Id == a.Id).CategoryId);
        db.DeleteMany([a.Id]);
        db.Save(Sample(";hey"));
        Assert.Throws<ValidationException>(() => db.RestoreItem(Assert.Single(db.Trash())));
        Assert.Single(db.Trash());
    }

    [Fact]
    public void RemoteRemovalCanBeRestoredWithOriginalIds()
    {
        using var db = new Repository(":memory:");
        var s = Sample(";hi");
        db.Save(s);
        var f = db.CreateFolder("Work", [s.Id]);
        db.ApplyLibrary(db.CaptureLibrary(), new([], []));
        foreach (var item in db.Trash().OrderBy(x => x.IsFolder)) db.RestoreItem(item);
        var restored = Assert.Single(db.Shortcuts());
        Assert.Equal(s.Id, restored.Id);
        Assert.True(restored.Favorite);
        Assert.Equal(f.Id, restored.CategoryId);
        Assert.Empty(db.Trash());
    }
}
