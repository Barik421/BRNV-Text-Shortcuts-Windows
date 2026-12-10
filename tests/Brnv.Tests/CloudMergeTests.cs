using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public sealed class CloudMergeTests
{
    private static CloudDocument Doc(string account, string revision, params CloudShortcut[] shortcuts) =>
        new(1, account, revision, shortcuts, []);
    private static CloudShortcut Item(string id, string content = "Hello", bool deleted = false) =>
        new(id, id, ";" + id, content, null, true, false, deleted);

    [Fact] public void IndependentOfflineEditsMergeWithoutDuplication()
    {
        var baseline = Doc("account-a", "base", Item("one"));
        var local = Doc("account-a", "base", Item("one", "Local"));
        var remote = Doc("account-a", "etag-2", Item("one"), Item("two"));
        var merged = CloudMerge.ThreeWay(baseline, local, remote);
        Assert.Empty(merged.Conflicts);
        Assert.Equal("etag-2", merged.Document!.Revision);
        Assert.Equal(2, merged.Document.Shortcuts.Count);
        Assert.Equal("Local", merged.Document.Shortcuts.Single(x => x.Id == "one").Content);
        Assert.Equal(2, CloudMerge.ThreeWay(remote, merged.Document, remote).Document!.Shortcuts.Count);
    }

    [Fact] public void ConcurrentEditsAndDeleteVsEditStayUnresolved()
    {
        var baseline = Doc("account-a", "base", Item("one"));
        var edited = Doc("account-a", "base", Item("one", "Changed"));
        var otherEdit = Doc("account-a", "remote", Item("one", "Different"));
        var deleted = Doc("account-a", "remote", Item("one", deleted: true));
        Assert.Null(CloudMerge.ThreeWay(baseline, edited, otherEdit).Document);
        Assert.Equal("one", Assert.Single(CloudMerge.ThreeWay(baseline, edited, deleted).Conflicts).Id);
    }

    [Fact] public void AccountSwitchAndFutureSchemaCannotMerge()
    {
        var baseline = Doc("account-a", "base", Item("one"));
        Assert.Throws<InvalidOperationException>(() => CloudMerge.ThreeWay(baseline, baseline, Doc("account-b", "other")));
        Assert.Throws<InvalidOperationException>(() => CloudMerge.ThreeWay(baseline, baseline, baseline with { Schema = 2 }));
        Assert.Throws<InvalidOperationException>(() => CloudMerge.ThreeWay(baseline, baseline, Doc("account-a", "other")));
    }

    [Fact] public void TriggerAndFolderCollisionsAreRejected()
    {
        var baseline = Doc("account-a", "base");
        var local = Doc("account-a", "base", Item("one"));
        var remote = Doc("account-a", "remote", Item("two") with { Trigger = ";one" });
        Assert.Contains(CloudMerge.ThreeWay(baseline, local, remote).Conflicts, x => x.Kind == "duplicate-trigger");
        Assert.Contains(CloudMerge.ThreeWay(baseline,
            Doc("account-a", "base", Item("one") with { FolderId = "missing" }), baseline).Conflicts,
            x => x.Kind == "folder-reference");
    }
}
