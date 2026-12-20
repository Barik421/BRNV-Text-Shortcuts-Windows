using Brnv.Core;
using Brnv.Desktop;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public sealed class SelectionTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "brnv-selection-" + Guid.NewGuid());
    private Repository Open() => new(Path.Combine(directory, "test.db"));
    private static Shortcut Sample(string name, string trigger) => new() { Name = name, Trigger = trigger, Text = "Synthetic" };
    [Fact] public void DowngradeAndReselectionPreserveRecordsAndRichContent()
    {
        using var db = Open();
        var settings = new Settings();
        var vm = new MainViewModel(db,settings,ProductPlan.Pro);
        for (int i=0;i<31;i++) db.Save(Sample("Basic", $";b{i:00}") with { UsageCount=100000 });
        var rich=Sample("Rich",";rich") with { Formatting=[new(0,3,Emphasis.Bold,Alignment.Left)] };
        db.Save(rich);
        db.Save(Sample("Dynamic",";dynamic") with { Text=ShortcutTemplate.ClipboardToken });
        db.Save(Sample("Aliases",";alias") with { Aliases=[";extra"] });
        db.Save(Sample("Disabled",";off") with { Enabled=false });
        vm.SetPlan(ProductPlan.Free);
        Assert.Equal(35,vm.Items.Count);
        Assert.Equal(30,vm.Items.Count(x=>x.Enabled));
        Assert.DoesNotContain(rich.Id,vm.Access.Active);
        Assert.Throws<ValidationException>(()=>vm.Save(Sample("New",";new")));
        Assert.Throws<ValidationException>(()=>vm.Save(rich));
        var overflow=vm.Items.Single(x=>x.Name=="Basic" && !x.Enabled);
        settings.FreeShortcuts=[overflow.Model.Id];
        db.SaveSettings(settings);
        vm.Reload();
        Assert.Contains(overflow.Model.Id,vm.Access.Active);
        Assert.Equal(30,vm.Access.Active.Count);
        Assert.Contains(overflow.Model.Id,new MainViewModel(db,db.LoadSettings()).Access.Active);
        vm.SetPlan(ProductPlan.Business);
        Assert.Equal(34,vm.Access.Active.Count);
        Assert.Equal(rich.Formatting,db.Shortcuts().Single(x=>x.Id==rich.Id).Formatting);
    }

    [Fact] public void RowIdentityMustNotChangeWhenMarkedOrSubscribed()
    {
        var row = new MainViewModel.ShortcutRow(Sample("Alpha", ";a"), "Folder");
        var lookup = new HashSet<MainViewModel.ShortcutRow> { row };
        row.PropertyChanged += (_, _) => { };
        row.Marked = true;
        Assert.True(lookup.TryGetValue(row, out var found)); Assert.Same(row, found);
        row.Marked = false;
        Assert.True(lookup.Remove(row));
    }
    [Fact] public void SelectionModeStartsOffAndLeavingItClearsMarks()
    {
        using var db = Open(); db.Save(Sample("Alpha", ";a"));
        var vm = new MainViewModel(db, new Settings()); Assert.False(vm.IsSelecting);
        vm.IsSelecting = true; vm.MarkAll(true); vm.Refresh();
        Assert.True(vm.IsSelecting); Assert.Single(vm.MarkedIds);
        vm.IsSelecting = false; Assert.False(vm.HasMarked);
        vm.IsSelecting = true; Assert.False(vm.HasMarked);
    }
    [Fact] public void SelectAllRespectsFiltersAndRefreshPreservesOnlyVisibleSelection()
    {
        using var db = Open(); db.Save(Sample("Alpha", ";a")); db.Save(Sample("Beta", ";b"));
        var vm = new MainViewModel(db, new Settings()); vm.MarkAll(true); Assert.Equal(2, vm.MarkedCount);
        vm.Refresh(); Assert.Equal(2, vm.MarkedCount);
        vm.Search = "Alpha"; Assert.Single(vm.MarkedIds);
        vm.MarkAll(false); vm.MarkAll(true); Assert.Single(vm.MarkedIds);
        vm.Search = ""; Assert.Equal(1, vm.MarkedCount);
        vm.MarkAll(false); Assert.False(vm.HasMarked);
    }
    [Fact] public void BulkDeleteIsAtomicAndKeepsTombstonesAndIdentity()
    {
        using var db = Open(); var a = Sample("Alpha", ";a"); var b = Sample("Beta", ";b"); db.Save(a); db.Save(b);
        var revision = db.Shortcuts().Single(x => x.Id == a.Id).Revision;
        Assert.Throws<ValidationException>(() => db.DeleteMany([a.Id, Guid.NewGuid()]));
        Assert.Equal(2, db.Shortcuts().Count);
        db.DeleteMany([a.Id, a.Id]); Assert.Equal(b.Id, Assert.Single(db.Shortcuts()).Id);
        var deleted = db.Shortcuts(true).Single(x => x.Id == a.Id);
        Assert.True(deleted.Deleted); Assert.Equal(revision + 1, deleted.Revision); Assert.Equal(a.Text, deleted.Text);
    }
    [Fact] public void BulkMoveUsesOnlyMarkedRowsAndUpdatesEngineThroughReload()
    {
        using var db = Open(); var a = Sample("Alpha", ";a"); var b = Sample("Beta", ";b"); db.Save(a); db.Save(b);
        var folder = db.CreateFolder("Synthetic folder", []);
        var vm = new MainViewModel(db, new Settings()); var changes = 0; vm.Changed += () => changes++;
        vm.Items.Single(x => x.Model.Id == a.Id).Marked = true; vm.MoveMarked(folder.Id);
        Assert.Equal(folder.Id, db.Shortcuts().Single(x => x.Id == a.Id).CategoryId);
        Assert.Null(db.Shortcuts().Single(x => x.Id == b.Id).CategoryId); Assert.False(vm.HasMarked); Assert.Equal(1, changes);
        vm.Items.Single(x => x.Model.Id == a.Id).Marked = true; vm.DeleteMarked();
        Assert.Equal(b.Id, Assert.Single(db.Shortcuts()).Id); Assert.Equal(2, changes);
    }
    [Fact] public void DatabaseFailureRollsBackEarlierDeletesInTheBatch()
    {
        using var db = Open(); var a = Sample("Alpha", ";a"); var b = Sample("Beta", ";b"); db.Save(a); db.Save(b);
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(directory, "test.db")}"); connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"CREATE TRIGGER reject_second BEFORE INSERT ON shortcuts WHEN NEW.id='{b.Id}' BEGIN SELECT RAISE(ABORT, 'synthetic failure'); END;";
        command.ExecuteNonQuery();
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => db.DeleteMany([a.Id, b.Id]));
        Assert.Equal(2, db.Shortcuts().Count);
        Assert.All(db.Shortcuts(true), row => Assert.False(row.Deleted));
    }
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
