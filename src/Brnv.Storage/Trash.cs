using System.Text.Json;
using Brnv.Core;
using Microsoft.Data.Sqlite;

namespace Brnv.Storage;

public record TrashItem(Guid Id, string Name, string? Trigger, DateTimeOffset DeletedAt)
{
    public bool IsFolder => Trigger == null;
    public DateTimeOffset Expires => DeletedAt.AddDays(30);
}

public sealed partial class Repository
{
    private record RemovedFolder(Category Folder, Guid[] Members, DateTimeOffset DeletedAt);
    private readonly TimeProvider clock;
    private const string TrashMigration = "CREATE TABLE IF NOT EXISTS removed_folders(id TEXT PRIMARY KEY, body TEXT NOT NULL); PRAGMA user_version=2;";
    private List<RemovedFolder> Removed(SqliteTransaction tx) => Read<RemovedFolder>("SELECT body FROM removed_folders", tx);

    private void ArchiveFolder(Category folder, IEnumerable<Shortcut> rows, SqliteTransaction tx)
    {
        var members = rows.Where(x => x.CategoryId == folder.Id).Select(x => x.Id).ToArray();
        var entry = new RemovedFolder(folder, members, clock.GetUtcNow());
        Execute("INSERT OR REPLACE INTO removed_folders VALUES($id,$body)", tx,
            ("$id", folder.Id.ToString()), ("$body", JsonSerializer.Serialize(entry)));
    }

    private void PurgeExpired(SqliteTransaction tx)
    {
        var cutoff = clock.GetUtcNow().AddDays(-30);
        foreach (var s in Read<Shortcut>("SELECT body FROM shortcuts WHERE deleted=1", tx))
            if (s.Modified <= cutoff)
                Execute("DELETE FROM shortcuts WHERE id=$id AND deleted=1", tx, ("$id", s.Id.ToString()));
        foreach (var f in Removed(tx))
            if (f.DeletedAt <= cutoff)
                Execute("DELETE FROM removed_folders WHERE id=$id", tx, ("$id", f.Folder.Id.ToString()));
    }

    public List<TrashItem> Trash()
    {
        using var tx = connection.BeginTransaction();
        PurgeExpired(tx);
        var items = Read<Shortcut>("SELECT body FROM shortcuts WHERE deleted=1", tx)
            .Select(s => new TrashItem(s.Id, s.Name, s.Trigger, s.Modified))
            .Concat(Removed(tx).Select(f => new TrashItem(f.Folder.Id, f.Folder.Name, null, f.DeletedAt)))
            .OrderByDescending(x => x.DeletedAt).ToList();
        tx.Commit();
        return items;
    }

    public void RestoreItem(TrashItem item)
    {
        using var tx = connection.BeginTransaction();
        var now = clock.GetUtcNow();
        var folders = Read<Category>("SELECT body FROM categories", tx);
        var rows = Read<Shortcut>("SELECT body FROM shortcuts", tx);
        if (item.Expires <= now) throw new ValidationException("TrashExpired");
        if (item.IsFolder)
        {
            var entry = Removed(tx).SingleOrDefault(x => x.Folder.Id == item.Id && x.DeletedAt == item.DeletedAt)
                ?? throw new ValidationException("TrashExpired");
            var folder = entry.Folder;
            if (folders.Any(x => x.Id == folder.Id || string.Equals(x.Name, folder.Name, StringComparison.OrdinalIgnoreCase)))
                throw new ValidationException("InvalidCategory");
            if (!folders.Any(x => x.Id == folder.ParentId)) folder = folder with { ParentId = null };
            Execute("INSERT INTO categories VALUES($id,$body)", tx, ("$id", folder.Id.ToString()), ("$body", JsonSerializer.Serialize(folder)));
            var members = entry.Members.ToHashSet();
            foreach (var s in rows.Where(s => s.CategoryId == null && members.Contains(s.Id)))
                Put(s with { CategoryId = folder.Id, Modified = s.Deleted ? s.Modified : now, Revision = s.Revision + 1 }, tx);
            Execute("DELETE FROM removed_folders WHERE id=$id", tx, ("$id", item.Id.ToString()));
        }
        else
        {
            var s = rows.SingleOrDefault(x => x.Id == item.Id && x.Deleted && x.Modified == item.DeletedAt)
                ?? throw new ValidationException("TrashExpired");
            s.Deleted = false;
            if (!folders.Any(f => f.Id == s.CategoryId)) s.CategoryId = null;
            Validation.Shortcut(s, rows);
            var settings = Read<Settings>("SELECT body FROM settings WHERE id=1", tx).FirstOrDefault();
            if (TriggerMatcher.Conflict(rows, settings ?? new Settings()) is string conflict) throw new ValidationException(conflict);
            Put(s with { Modified = now, Revision = s.Revision + 1 }, tx);
        }
        tx.Commit();
    }
}
