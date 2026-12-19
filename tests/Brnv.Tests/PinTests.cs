using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public class PinTests
{
    [Fact]
    public void PinsPreserveSortAndSurviveBulkFolderMoves()
    {
        using var db = new Repository(":memory:");
        var a = new Shortcut { Name = "A", Text = "one", Trigger = ";aa" };
        var b = new Shortcut { Name = "B", Text = "two", Trigger = ";bb", Pinned = true };
        var c = new Shortcut { Name = "C", Text = "three", Trigger = ";cc", Pinned = true };
        db.Save(a); db.Save(b); db.Save(c);
        var first = db.CreateFolder("First", [a.Id, b.Id]);
        var second = db.CreateFolder("Second", []);
        db.MoveToFolder([a.Id, b.Id], second.Id);
        var rows = db.Shortcuts();
        Assert.Equal(2, rows.Count(s => s.CategoryId == second.Id));
        Assert.DoesNotContain(rows, s => s.CategoryId == first.Id);
        Assert.Equal(["C","B","A"], ShortcutSearch.PinsFirst(rows.OrderByDescending(s => s.Name)).Select(s => s.Name));
        Assert.Equal(["B","C","A"], ShortcutSearch.PinsFirst(rows.OrderBy(s => s.Name)).Select(s => s.Name));
        Assert.Equal(a.Id, ShortcutSearch.Find(rows, ";aa").First().Id);
        db.MoveToFolder([b.Id], null);
        var moved = db.Shortcuts().Single(s => s.Id == b.Id);
        Assert.True(moved.Pinned);
        Assert.Null(moved.CategoryId);
        db.Save(moved with { Pinned = false });
        Assert.Equal(c.Id, ShortcutSearch.PinsFirst(db.Shortcuts()).First().Id);
    }
}
