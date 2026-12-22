using System.Text.Json;
using Brnv.Core;
using Microsoft.Data.Sqlite;

namespace Brnv.Storage;

public sealed partial class Repository : IDisposable
{
    private readonly SqliteConnection connection;
    public Repository(string path) : this(path, TimeProvider.System) { }
    public Repository(string path, TimeProvider clock)
    {
        this.clock = clock;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        try
        {
        connection.Open();
        using var version = connection.CreateCommand(); version.CommandText = "PRAGMA user_version";
        if (Convert.ToInt32(version.ExecuteScalar()) > 2) throw new InvalidDataException("NewerDatabase");
        using var tx = connection.BeginTransaction();
        Execute("CREATE TABLE IF NOT EXISTS shortcuts(id TEXT PRIMARY KEY, trigger TEXT NOT NULL, deleted INTEGER NOT NULL, body TEXT NOT NULL); CREATE UNIQUE INDEX IF NOT EXISTS unique_trigger ON shortcuts(trigger) WHERE deleted=0; CREATE TABLE IF NOT EXISTS categories(id TEXT PRIMARY KEY, body TEXT NOT NULL); CREATE TABLE IF NOT EXISTS settings(id INTEGER PRIMARY KEY CHECK(id=1), body TEXT NOT NULL); CREATE TABLE IF NOT EXISTS usage(device TEXT NOT NULL, day TEXT NOT NULL, count INTEGER NOT NULL, characters INTEGER NOT NULL, PRIMARY KEY(device,day));", tx);
        Execute(TrashMigration, tx);
        PurgeExpired(tx);
        tx.Commit();
        }
        catch { connection.Dispose(); throw; }
    }
    private void Execute(string sql, SqliteTransaction? tx = null, params (string, object?)[] values)
    {
        using var command = connection.CreateCommand(); command.CommandText = sql; command.Transaction = tx;
        foreach (var (key, value) in values) command.Parameters.AddWithValue(key, value ?? DBNull.Value);
        command.ExecuteNonQuery();
    }
    private List<T> Read<T>(string sql, SqliteTransaction? tx = null)
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = sql; cmd.Transaction = tx;
        using var reader = cmd.ExecuteReader(); var values = new List<T>();
        while (reader.Read()) values.Add(JsonSerializer.Deserialize<T>(reader.GetString(0))!);
        return values;
    }
    public List<Shortcut> Shortcuts(bool includeDeleted = false) => Read<Shortcut>("SELECT body FROM shortcuts" + (includeDeleted ? "" : " WHERE deleted=0"));
    public List<Category> Categories() => Read<Category>("SELECT body FROM categories").OrderByDescending(c => c.Pinned).ThenBy(c => c.Name).ToList();
    public Settings LoadSettings() => Read<Settings>("SELECT body FROM settings WHERE id=1").FirstOrDefault() ?? new Settings { WelcomePending = true };
    public void SaveSettings(Settings value) => Execute("INSERT OR REPLACE INTO settings VALUES(1,$body)", null, ("$body", JsonSerializer.Serialize(value)));
    public void Save(Shortcut value)
    {
        Validation.Shortcut(value, Shortcuts());
        if (value.CategoryId is Guid category && !Categories().Any(x => x.Id == category)) throw new ValidationException("InvalidArchive");
        value.Modified = DateTimeOffset.UtcNow; value.Revision++;
        using var tx = connection.BeginTransaction(); Put(value, tx); tx.Commit();
    }
    private void Put(Shortcut value, SqliteTransaction tx) => Execute("INSERT OR REPLACE INTO shortcuts VALUES($id,$trigger,$deleted,$body)", tx,
        ("$id", value.Id.ToString()), ("$trigger", value.Trigger), ("$deleted", value.Deleted ? 1 : 0), ("$body", JsonSerializer.Serialize(value)));
    public void Delete(Shortcut value) { value.Deleted = true; value.Modified = clock.GetUtcNow(); value.Revision++; using var tx = connection.BeginTransaction(); Put(value, tx); tx.Commit(); }
    public void DeleteMany(IEnumerable<Guid> shortcutIds)
    {
        var ids = shortcutIds.ToHashSet();
        using var tx = connection.BeginTransaction();
        var values = Read<Shortcut>("SELECT body FROM shortcuts WHERE deleted=0", tx).Where(s => ids.Contains(s.Id)).ToArray();
        if (values.Length != ids.Count) throw new ValidationException("InvalidArchive");
        var now = clock.GetUtcNow();
        foreach (var value in values) Put(value with { Deleted = true, Modified = now, Revision = value.Revision + 1 }, tx);
        tx.Commit();
    }
    public void SaveCategory(Category value)
    {
        if (string.IsNullOrWhiteSpace(value.Name) || value.ParentId == value.Id || (value.ParentId.HasValue && !Categories().Any(x => x.Id == value.ParentId))) throw new ValidationException("InvalidCategory");
        Execute("INSERT OR REPLACE INTO categories VALUES($id,$body)", null, ("$id", value.Id.ToString()), ("$body", JsonSerializer.Serialize(value)));
    }
    public Category CreateFolder(string name, IEnumerable<Guid> shortcutIds)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || Categories().Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))) throw new ValidationException("InvalidCategory");
        var folder = new Category(Guid.NewGuid(), name);
        AssignFolder(shortcutIds, folder.Id, folder);
        return folder;
    }
    public void MoveToFolder(IEnumerable<Guid> shortcutIds, Guid? folderId) => AssignFolder(shortcutIds, folderId, null);
    public void RenameFolder(Guid id, string name)
    {
        var folders = Categories(); var folder = folders.FirstOrDefault(c => c.Id == id);
        name = name.Trim();
        if (folder == null || name.Length is < 1 or > 120 || folders.Any(c => c.Id != id && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))) throw new ValidationException("InvalidCategory");
        using var tx = connection.BeginTransaction();
        Execute("UPDATE categories SET body=$body WHERE id=$id", tx, ("$body", JsonSerializer.Serialize(folder with { Name = name })), ("$id", id.ToString()));
        tx.Commit();
    }
    public void PinFolders(IEnumerable<Guid> folderIds, bool pinned)
    {
        var ids = folderIds.ToHashSet();
        using var tx = connection.BeginTransaction();
        var folders = Read<Category>("SELECT body FROM categories", tx).Where(c => ids.Contains(c.Id)).ToArray();
        if (folders.Length != ids.Count) throw new ValidationException("InvalidCategory");
        foreach (var folder in folders)
            Execute("UPDATE categories SET body=$body WHERE id=$id", tx, ("$body", JsonSerializer.Serialize(folder with { Pinned = pinned })), ("$id", folder.Id.ToString()));
        tx.Commit();
    }
    public void DeleteFolder(Guid id) => DeleteFolders([id]);
    public void DeleteFolders(IEnumerable<Guid> folderIds)
    {
        var ids = folderIds.ToHashSet();
        using var tx = connection.BeginTransaction();
        var folders = Read<Category>("SELECT body FROM categories", tx);
        if (folders.Count(c => ids.Contains(c.Id)) != ids.Count) throw new ValidationException("InvalidCategory");
        var shortcuts = Read<Shortcut>("SELECT body FROM shortcuts", tx).Where(s => s.CategoryId.HasValue && ids.Contains(s.CategoryId.Value));
        var members = shortcuts.ToArray();
        foreach (var f in folders.Where(f => ids.Contains(f.Id))) ArchiveFolder(f, members, tx);
        foreach (var s in members) { s.CategoryId = null; if (!s.Deleted) s.Modified = DateTimeOffset.UtcNow; s.Revision++; Put(s, tx); }
        foreach (var child in folders.Where(c => !ids.Contains(c.Id) && c.ParentId.HasValue && ids.Contains(c.ParentId.Value)))
            Execute("UPDATE categories SET body=$body WHERE id=$id", tx, ("$body", JsonSerializer.Serialize(child with { ParentId = null })), ("$id", child.Id.ToString()));
        foreach (var id in ids) Execute("DELETE FROM categories WHERE id=$id", tx, ("$id", id.ToString()));
        tx.Commit();
    }
    private void AssignFolder(IEnumerable<Guid> shortcutIds, Guid? folderId, Category? created)
    {
        if (created == null && folderId.HasValue && !Categories().Any(c => c.Id == folderId)) throw new ValidationException("InvalidCategory");
        var ids = shortcutIds.ToHashSet();
        var values = Shortcuts().Where(s => ids.Contains(s.Id)).ToArray();
        if (values.Length != ids.Count) throw new ValidationException("InvalidArchive");
        using var tx = connection.BeginTransaction();
        if (created != null) Execute("INSERT INTO categories VALUES($id,$body)", tx, ("$id", created.Id.ToString()), ("$body", JsonSerializer.Serialize(created)));
        foreach (var value in values)
        {
            if (value.CategoryId == folderId) continue;
            value.CategoryId = folderId; value.Modified = DateTimeOffset.UtcNow; value.Revision++; Put(value, tx);
        }
        tx.Commit();
    }
    public void RecordUsage(Guid id, string device, DateTimeOffset now, string? matchedTrigger = null)
    {
        using var select = connection.CreateCommand(); select.CommandText = "SELECT body FROM shortcuts WHERE id=$id AND deleted=0"; select.Parameters.AddWithValue("$id", id.ToString());
        if (select.ExecuteScalar() is not string body) return;
        var shortcut = JsonSerializer.Deserialize<Shortcut>(body)!;
        shortcut.UsageCount++; shortcut.LastUsed = now;
        using var tx = connection.BeginTransaction(); Put(shortcut, tx);
        Execute("INSERT INTO usage VALUES($device,$day,1,$chars) ON CONFLICT(device,day) DO UPDATE SET count=count+1,characters=characters+$chars", tx,
            ("$device", device), ("$day", DateOnly.FromDateTime(now.LocalDateTime).ToString("yyyy-MM-dd")), ("$chars", Statistics.Saved(matchedTrigger == null ? shortcut : shortcut with { Trigger = matchedTrigger })));
        tx.Commit();
    }
    public List<UsageDay> Usage()
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT device,day,count,characters FROM usage";
        using var reader = cmd.ExecuteReader(); var result = new List<UsageDay>();
        while (reader.Read()) result.Add(new(reader.GetString(0), DateOnly.Parse(reader.GetString(1)), reader.GetInt64(2), reader.GetInt64(3)));
        return result;
    }
    public void ResetStatistics()
    {
        var values = Shortcuts(true); using var tx = connection.BeginTransaction(); Execute("DELETE FROM usage", tx);
        foreach (var s in values) { s.UsageCount = 0; s.LastUsed = null; Put(s, tx); } tx.Commit();
    }
    public string Export() => JsonSerializer.Serialize(new Archive(1, Shortcuts(), Categories()), new JsonSerializerOptions { WriteIndented = true });
    public void Import(string json)
    {
        if (json.Length > 20_000_000) throw new ValidationException("InvalidArchive");
        Archive data;
        try { data = JsonSerializer.Deserialize<Archive>(json) ?? throw new ValidationException("InvalidArchive"); }
        catch (JsonException) { throw new ValidationException("InvalidArchive"); }
        if (data.SchemaVersion != 1 || data.Shortcuts == null || data.Categories == null || data.Shortcuts.Any(x => x is null) || data.Categories.Any(x => x is null)) throw new ValidationException("InvalidArchive");
        var existing = Shortcuts(true); var categories = Categories();
        if (data.Shortcuts.Select(x => x.Id).Distinct().Count() != data.Shortcuts.Count || data.Categories.Select(x => x.Id).Distinct().Count() != data.Categories.Count) throw new ValidationException("InvalidArchive");
        foreach (var category in data.Categories)
        {
            if (category.Id == Guid.Empty || string.IsNullOrWhiteSpace(category.Name)) throw new ValidationException("InvalidArchive");
            var old = categories.FirstOrDefault(x => x.Id == category.Id);
            if (old != null && old != category) throw new ValidationException("ImportConflict");
        }
        var mergedCategories = categories.Concat(data.Categories).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
        foreach (var category in mergedCategories.Values)
        {
            var seen = new HashSet<Guid> { category.Id }; var parent = category.ParentId;
            while (parent.HasValue) { if (!seen.Add(parent.Value) || !mergedCategories.TryGetValue(parent.Value, out var item)) throw new ValidationException("InvalidArchive"); parent = item.ParentId; }
        }
        var incoming = new List<Shortcut>();
        var byId = existing.ToDictionary(s => s.Id);
        var triggers = existing.Where(s => !s.Deleted).SelectMany(s => s.Triggers()).ToHashSet(StringComparer.Ordinal);
        foreach (var s in data.Shortcuts)
        {
            if (s.Id == Guid.Empty || s.Name == null || s.Trigger == null || s.Text == null || s.Deleted || (s.CategoryId.HasValue && !mergedCategories.ContainsKey(s.CategoryId.Value))) throw new ValidationException("InvalidArchive");
            var old = byId.GetValueOrDefault(s.Id);
            if (old != null) { if (old.Name == s.Name && old.Trigger == s.Trigger && s.Aliases != null && old.Aliases.SequenceEqual(s.Aliases) && old.Text == s.Text && s.Formatting != null && old.Formatting.SequenceEqual(s.Formatting) && old.Enabled == s.Enabled && old.Favorite == s.Favorite && old.CategoryId == s.CategoryId && !old.Deleted) continue; throw new ValidationException("ImportConflict"); }
            Validation.Shortcut(s, []);
            if (s.Triggers().Any(t => !triggers.Add(t))) throw new ValidationException("DuplicateTrigger");
            incoming.Add(s with { UsageCount = 0, LastUsed = null });
        }
        using var tx = connection.BeginTransaction();
        foreach (var c in data.Categories) Execute("INSERT OR IGNORE INTO categories VALUES($id,$body)", tx, ("$id", c.Id.ToString()), ("$body", JsonSerializer.Serialize(c)));
        foreach (var s in incoming) Put(s, tx); tx.Commit();
    }
    public void Backup(string path)
    {
        if (Path.GetFullPath(path).Equals(Path.GetFullPath(connection.DataSource), StringComparison.OrdinalIgnoreCase)) throw new ValidationException("InvalidArchive");
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()); target.Open(); connection.BackupDatabase(target);
    }
    public void Restore(string path)
    {
        if (Path.GetFullPath(path).Equals(Path.GetFullPath(connection.DataSource), StringComparison.OrdinalIgnoreCase)) throw new ValidationException("InvalidArchive");
        var currentSettings = LoadSettings(); var device = currentSettings.DeviceId;
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly }.ToString()); source.Open();
        using var check = source.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
        if (!Equals(check.ExecuteScalar(), "ok")) throw new ValidationException("InvalidArchive");
        check.CommandText = "PRAGMA user_version";
        var schema = Convert.ToInt32(check.ExecuteScalar());
        if (schema is not (1 or 2)) throw new ValidationException("InvalidArchive");
        if (schema == 2)
        {
            check.CommandText = "SELECT id,body FROM removed_folders";
            using var reader = check.ExecuteReader();
            while (reader.Read())
            {
                var entry = JsonSerializer.Deserialize<RemovedFolder>(reader.GetString(1));
                if (entry?.Folder == null || entry.Folder.Id == Guid.Empty || reader.GetString(0) != entry.Folder.Id.ToString()
                    || string.IsNullOrWhiteSpace(entry.Folder.Name) || entry.Members == null
                    || entry.DeletedAt > DateTimeOffset.MaxValue.AddDays(-30))
                    throw new ValidationException("InvalidArchive");
            }
        }
        var restoredShortcuts = new List<Shortcut>(); var restoredCategories = new List<Category>();
        check.CommandText = "SELECT body FROM shortcuts";
        using (var reader = check.ExecuteReader()) while (reader.Read()) restoredShortcuts.Add(JsonSerializer.Deserialize<Shortcut>(reader.GetString(0)) ?? throw new ValidationException("InvalidArchive"));
        check.CommandText = "SELECT body FROM categories";
        using (var reader = check.ExecuteReader()) while (reader.Read()) restoredCategories.Add(JsonSerializer.Deserialize<Category>(reader.GetString(0)) ?? throw new ValidationException("InvalidArchive"));
        var folderMap = new Dictionary<Guid, Category>();
        foreach (var c in restoredCategories)
            if (c.Id == Guid.Empty || string.IsNullOrWhiteSpace(c.Name) || !folderMap.TryAdd(c.Id, c)) throw new ValidationException("InvalidArchive");
        foreach (var c in restoredCategories)
        {
            var seen = new HashSet<Guid> { c.Id }; var parent = c.ParentId;
            while (parent.HasValue) { if (!seen.Add(parent.Value) || !folderMap.TryGetValue(parent.Value, out var item)) throw new ValidationException("InvalidArchive"); parent = item.ParentId; }
        }
        foreach (var s in restoredShortcuts)
        {
            if (s.Name == null || s.Trigger == null || s.Text == null || s.UsageCount < 0 || s.Id == Guid.Empty || (s.CategoryId.HasValue && !restoredCategories.Any(x => x.Id == s.CategoryId))) throw new ValidationException("InvalidArchive");
            Validation.Shortcut(s, s.Deleted ? [] : restoredShortcuts);
        }
        check.CommandText = "SELECT body FROM settings WHERE id=1";
        if (check.ExecuteScalar() is string body)
        {
            var preferences = JsonSerializer.Deserialize<Settings>(body) ?? throw new ValidationException("InvalidArchive");
            if (preferences.CharactersPerMinute < 1 || preferences.Delimiters == null || preferences.ExcludedApps == null || preferences.PauseKey == null) throw new ValidationException("InvalidArchive");
        }
        check.CommandText = "SELECT device,day,count,characters FROM usage";
        using (var reader = check.ExecuteReader()) while (reader.Read())
            if (string.IsNullOrEmpty(reader.GetString(0)) || !DateOnly.TryParse(reader.GetString(1), out _) || reader.GetInt64(2) < 0 || reader.GetInt64(3) < 0) throw new ValidationException("InvalidArchive");
        // Every caller gets a recovery copy, not only the desktop restore button.
        // Keep older copies; a failed backup prevents replacement of the library.
        var recovery = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(connection.DataSource))!, "recovery");
        Directory.CreateDirectory(recovery);
        Backup(Path.Combine(recovery, $"before-restore-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.brnvbackup"));
        source.BackupDatabase(connection);
        using (var migration = connection.BeginTransaction()) { Execute(TrashMigration, migration); PurgeExpired(migration); migration.Commit(); }
        var restoredSettings = LoadSettings(); restoredSettings.WelcomePending = currentSettings.WelcomePending; restoredSettings.DeviceId = device; restoredSettings.InstallationId = currentSettings.InstallationId; restoredSettings.AnalyticsConsent = false; restoredSettings.ShareDailyActivity = false; restoredSettings.ActivitySentDay = currentSettings.ActivitySentDay; SaveSettings(restoredSettings);
    }
    public void Dispose() => connection.Dispose();
}
