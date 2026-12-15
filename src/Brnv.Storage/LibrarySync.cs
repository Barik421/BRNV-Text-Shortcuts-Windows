using System.Text.Json;
using Brnv.Core;

namespace Brnv.Storage;

public sealed record LibraryFolder(Guid Id, string Name);
public sealed record LibraryShortcut(Guid Id,string Name,string Trigger,string Content,Guid? FolderId,bool Enabled);
public sealed record LibrarySnapshot(List<LibraryFolder> Folders,List<LibraryShortcut> Shortcuts);
public sealed partial class Repository
{
    private static LibrarySnapshot Project(List<Category> folders,List<Shortcut> shortcuts) => new(
        folders.OrderBy(x => x.Id).Select(x => new LibraryFolder(x.Id,x.Name)).ToList(),
        shortcuts.Where(x => !x.Deleted).OrderBy(x => x.Id).Select(x => new LibraryShortcut(x.Id,x.Name,x.Trigger,x.Text,x.CategoryId,x.Enabled)).ToList());

    public LibrarySnapshot CaptureLibrary()
    {
        using var tx = connection.BeginTransaction();
        return Project(Read<Category>("SELECT body FROM categories",tx),Read<Shortcut>("SELECT body FROM shortcuts",tx));
    }

    public void ApplyLibrary(LibrarySnapshot before, LibrarySnapshot after)
    {
        using var tx = connection.BeginTransaction();
        var folders = Read<Category>("SELECT body FROM categories",tx);
        var shortcuts = Read<Shortcut>("SELECT body FROM shortcuts",tx);
        var current = Project(folders,shortcuts);
        if (!before.Folders.SequenceEqual(current.Folders) || !before.Shortcuts.SequenceEqual(current.Shortcuts))
            throw new InvalidOperationException("LibraryChanged");
        var incoming = after.Shortcuts.ToDictionary(x => x.Id);
        var folderIds = after.Folders.Select(x => x.Id).ToHashSet();
        if (folderIds.Count != after.Folders.Count || after.Folders.Any(x => x.Id == Guid.Empty || string.IsNullOrWhiteSpace(x.Name)) ||
            incoming.ContainsKey(Guid.Empty) || incoming.Values.Select(x => x.Trigger).Distinct().Count() != incoming.Count)
            throw new InvalidDataException();
        var oldFolders = folders.ToDictionary(x => x.Id);
        foreach (var f in after.Folders)
        {
            var old = oldFolders.GetValueOrDefault(f.Id);
            var updated = old == null ? new Category(f.Id,f.Name) : old with { Name=f.Name, ParentId=old.ParentId is Guid p && folderIds.Contains(p) ? p : null };
            if (updated != old) Execute("INSERT OR REPLACE INTO categories VALUES($id,$body)",tx,("$id",f.Id.ToString()),("$body",JsonSerializer.Serialize(updated)));
        }
        foreach (var old in folders.Where(x => !folderIds.Contains(x.Id)))
            Execute("DELETE FROM categories WHERE id=$id",tx,("$id",old.Id.ToString()));

        var previous = current.Shortcuts.ToDictionary(x => x.Id);
        var oldRows = shortcuts.ToDictionary(x => x.Id);
        // Release changed triggers first, including swaps, inside this transaction.
        foreach (var old in shortcuts.Where(x => !x.Deleted && previous[x.Id] != incoming.GetValueOrDefault(x.Id)))
            Put(old with {Deleted=true,Revision=old.Revision+1,Modified=DateTimeOffset.UtcNow},tx);
        foreach (var s in incoming.Values.Where(x => x != previous.GetValueOrDefault(x.Id)))
        {
            if (s.FolderId is Guid f && !folderIds.Contains(f)) throw new InvalidDataException();
            var old = oldRows.GetValueOrDefault(s.Id) ?? new Shortcut {Id=s.Id};
            var updated = old with { Name=s.Name,Trigger=s.Trigger,Text=s.Content,CategoryId=s.FolderId,Enabled=s.Enabled,
                Deleted=false,Revision=old.Revision+1,Modified=DateTimeOffset.UtcNow };
            Validation.Shortcut(updated,[]);
            Put(updated,tx);
        }
        tx.Commit();
    }
}
