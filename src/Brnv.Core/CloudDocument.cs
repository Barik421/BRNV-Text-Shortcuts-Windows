namespace Brnv.Core;

// Transport-neutral v1 document. IDs are strings because the existing Chrome
// extension uses "shortcut-<uuid>" and "folder-<uuid>", not bare GUIDs.
// Personal usage, local preferences and credentials are deliberately excluded.
public sealed record CloudShortcut(string Id, string Name, string Trigger, string Content,
    string? FolderId, bool Enabled, bool Favorite, bool Deleted);
public sealed record CloudFolder(string Id, string Name, bool Pinned, bool Deleted);
public sealed record CloudDocument(int Schema, string AccountId, string Revision,
    IReadOnlyList<CloudShortcut> Shortcuts, IReadOnlyList<CloudFolder> Folders);
public sealed record CloudConflict(string Kind, string Id);
public sealed record CloudMergeResult(CloudDocument? Document, IReadOnlyList<CloudConflict> Conflicts);

public static class CloudMerge
{
    public static CloudMergeResult ThreeWay(CloudDocument baseline, CloudDocument local, CloudDocument remote)
    {
        foreach (var document in new[] { baseline, local, remote }) Validate(document);
        if (baseline.AccountId != local.AccountId || baseline.AccountId != remote.AccountId)
            throw new InvalidOperationException("AccountMismatch");
        // Removal without a tombstone could be an incomplete/stale snapshot.
        foreach (var document in new[] { local, remote })
            if (baseline.Shortcuts.Select(x => x.Id).Except(document.Shortcuts.Select(x => x.Id), StringComparer.Ordinal).Any() ||
                baseline.Folders.Select(x => x.Id).Except(document.Folders.Select(x => x.Id), StringComparer.Ordinal).Any())
                throw new InvalidOperationException("MissingTombstone");
        var conflicts = new List<CloudConflict>();
        var shortcuts = MergeRecords("shortcut", baseline.Shortcuts, local.Shortcuts, remote.Shortcuts, x => x.Id, conflicts);
        var folders = MergeRecords("folder", baseline.Folders, local.Folders, remote.Folders, x => x.Id, conflicts);
        if (conflicts.Count != 0) return new(null, conflicts);
        var activeFolders = folders.Where(x => !x.Deleted).Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        if (shortcuts.Any(x => !x.Deleted && x.FolderId != null && !activeFolders.Contains(x.FolderId)))
            conflicts.Add(new("folder-reference", ""));
        if (shortcuts.Where(x => !x.Deleted).GroupBy(x => x.Trigger, StringComparer.Ordinal).Any(g => g.Count() > 1))
            conflicts.Add(new("duplicate-trigger", ""));
        return conflicts.Count == 0
            ? new(new(1, local.AccountId, remote.Revision, shortcuts, folders), conflicts)
            : new(null, conflicts);
    }

    public static void Validate(CloudDocument document)
    {
        if (document.Schema != 1 || string.IsNullOrWhiteSpace(document.AccountId) ||
            string.IsNullOrWhiteSpace(document.Revision) || document.Shortcuts == null || document.Folders == null ||
            document.Shortcuts.Any(x => string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Trigger) ||
                (!x.Deleted && (string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.Content)))) ||
            document.Folders.Any(x => string.IsNullOrWhiteSpace(x.Id) || (!x.Deleted && string.IsNullOrWhiteSpace(x.Name))) ||
            document.Shortcuts.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != document.Shortcuts.Count ||
            document.Folders.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != document.Folders.Count)
            throw new InvalidOperationException("InvalidCloudDocument");
    }

    private static List<T> MergeRecords<T>(string kind, IReadOnlyList<T> baseline, IReadOnlyList<T> local,
        IReadOnlyList<T> remote, Func<T, string> id, List<CloudConflict> conflicts) where T : class
    {
        var b = baseline.ToDictionary(id, StringComparer.Ordinal);
        var l = local.ToDictionary(id, StringComparer.Ordinal);
        var r = remote.ToDictionary(id, StringComparer.Ordinal);
        var result = new List<T>();
        foreach (var key in b.Keys.Concat(l.Keys).Concat(r.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            b.TryGetValue(key, out var before); l.TryGetValue(key, out var left); r.TryGetValue(key, out var right);
            var localChanged = !Equals(before, left);
            var remoteChanged = !Equals(before, right);
            if (localChanged && remoteChanged && !Equals(left, right)) { conflicts.Add(new(kind, key)); continue; }
            var winner = localChanged ? left : right;
            if (winner != null) result.Add(winner);
        }
        return result;
    }
}
