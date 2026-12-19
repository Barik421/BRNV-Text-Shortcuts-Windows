using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Brnv.Storage;

public sealed record BackupEntry(string Path, DateTimeOffset Created);
public sealed record BackupResult(IReadOnlyList<BackupEntry> Copies, bool Failed);

// Own connection per job: the UI's Repository/connection never crosses threads.
// Only completed, strictly named automatic copies participate in retention.
public sealed class AutomaticBackupService(string databasePath, string backupDirectory)
{
    private readonly object gate = new();
    private const string Format = "yyyyMMdd'T'HHmmssfffffff'Z'";
    public Task<BackupResult> CheckAsync(bool enabled, DateTimeOffset now) => Task.Run(() =>
    {
        lock (gate)
        {
            IReadOnlyList<BackupEntry> copies = [];
            string? pending = null;
            try
            {
                copies = ListCopies();
                if (!enabled || (copies.Count > 0 && now - copies[0].Created < TimeSpan.FromDays(1))) return new BackupResult(copies, false);
                Directory.CreateDirectory(backupDirectory);
                var name = "auto-" + now.UtcDateTime.ToString(Format, CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".brnvbackup";
                var destination = Path.Combine(backupDirectory, name);
                pending = destination + ".partial";
                using (var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 5 }.ToString()))
                using (var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = pending, Pooling = false }.ToString()))
                {
                    source.Open();
                    using var version = source.CreateCommand(); version.CommandText = "PRAGMA user_version";
                    if (Convert.ToInt32(version.ExecuteScalar()) is not (1 or 2)) throw new InvalidDataException();
                    target.Open(); source.BackupDatabase(target);
                    using var check = target.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
                    if (!Equals(check.ExecuteScalar(), "ok")) throw new InvalidDataException();
                }
                // Same-directory rename publishes only a completed, checked SQLite file.
                File.Move(pending, destination); pending = null;
                copies = ListCopies();
                foreach (var old in copies.Skip(2)) File.Delete(old.Path);
                return new BackupResult(ListCopies(), false);
            }
            catch { return new BackupResult(copies, true); }
            finally
            {
                if (pending != null) { try { File.Delete(pending); } catch { /* Leave an ignored partial file; never remove a completed copy. */ } }
            }
        }
    });

    private IReadOnlyList<BackupEntry> ListCopies()
    {
        if (!Directory.Exists(backupDirectory)) return [];
        var result = new List<BackupEntry>();
        foreach (var path in Directory.EnumerateFiles(backupDirectory, "auto-*.brnvbackup"))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
            var name = Path.GetFileNameWithoutExtension(path);
            var parts = name.Split('-');
            if (parts.Length != 3 || parts[0] != "auto" || !Guid.TryParseExact(parts[2], "N", out _) ||
                !DateTimeOffset.TryParseExact(parts[1], Format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var created)) continue;
            result.Add(new(path, created));
        }
        return result.OrderByDescending(c => c.Created).ThenBy(c => c.Path, StringComparer.Ordinal).ToArray();
    }
}
