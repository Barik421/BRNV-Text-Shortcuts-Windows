using Brnv.Core;
using Brnv.Storage;
using System.Text.Json;
using Xunit;

namespace Brnv.Tests;
public sealed class FolderSelectionTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), "brnv-folders-" + Guid.NewGuid(), "test.db");
    [Fact] public void PinningPersistsSortsFirstAndPreservesLegacyJsonCompatibility()
    {
        using (var db = new Repository(path))
        {
            db.CreateFolder("Alpha", []); var z = db.CreateFolder("Zulu", []);
            db.PinFolders([z.Id], true); Assert.Equal(z.Id, db.Categories()[0].Id);
            db.RenameFolder(z.Id, "Zulu renamed"); Assert.True(db.Categories()[0].Pinned);
            var exported = JsonSerializer.Deserialize<Archive>(db.Export())!;
            Assert.True(exported.Categories.Single(c => c.Id == z.Id).Pinned);
        }
        using var reopened = new Repository(path); Assert.True(reopened.Categories()[0].Pinned);
        reopened.PinFolders([reopened.Categories()[0].Id], false); Assert.Equal("Alpha", reopened.Categories()[0].Name);
        var old = JsonSerializer.Deserialize<Category>($"{{\"Id\":\"{Guid.NewGuid()}\",\"Name\":\"Legacy\",\"ParentId\":null}}")!;
        Assert.False(old.Pinned);
    }
    [Fact] public void DeletingFoldersPreservesShortcutsAndRejectsInvalidBatches()
    {
        using var db = new Repository(path); var a = db.CreateFolder("A", []); var b = db.CreateFolder("B", []);
        var shortcut = new Shortcut { Name = "Synthetic", Trigger = ";x", Text = "Synthetic", CategoryId = a.Id }; db.Save(shortcut);
        Assert.Throws<ValidationException>(() => db.PinFolders([a.Id, Guid.NewGuid()], true)); Assert.False(db.Categories()[0].Pinned);
        Assert.Throws<ValidationException>(() => db.DeleteFolders([a.Id, Guid.NewGuid()])); Assert.Equal(2, db.Categories().Count);
        db.DeleteFolders([a.Id, b.Id]); Assert.Empty(db.Categories());
        var remaining = Assert.Single(db.Shortcuts()); Assert.Equal(shortcut.Id, remaining.Id); Assert.Null(remaining.CategoryId); Assert.Equal(shortcut.Text, remaining.Text);
    }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); var directory = Path.GetDirectoryName(path)!; if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
