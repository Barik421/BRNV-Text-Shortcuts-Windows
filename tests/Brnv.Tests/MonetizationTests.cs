using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public sealed class MonetizationTests
{
    [Fact] public void LocalBasicsAndBasicSyncStayFree()
    {
        foreach (var feature in new[] { ProductFeature.LocalShortcuts, ProductFeature.Expansion, ProductFeature.ImportExport, ProductFeature.PersonalStatistics, ProductFeature.BasicSync })
            Assert.True(PlanPolicy.Includes(ProductPlan.Free, feature));
        Assert.False(PlanPolicy.Includes(ProductPlan.Free, ProductFeature.AdvancedTemplates));
        Assert.True(PlanPolicy.Includes(ProductPlan.Pro, ProductFeature.AdvancedTemplates));
        Assert.False(PlanPolicy.Includes(ProductPlan.Pro, ProductFeature.SharedLibraries));
        Assert.True(PlanPolicy.Includes(ProductPlan.Business, ProductFeature.SharedLibraries));
    }
    [Fact] public void FiveFoldersRemainWritableWithoutDeletingExtras()
    {
        var folders=Enumerable.Range(1,6).Select(i=>new Category(Guid.NewGuid(),i.ToString())).ToArray();
        var access=new LibraryAccess(ProductPlan.Free,new Settings(),[],folders);
        var extra=folders.Single(x=>!access.Folders.Contains(x.Id));
        Assert.Throws<ValidationException>(access.CheckCreateFolder);
        Assert.Throws<ValidationException>(()=>access.CheckFolder(extra.Id));
        new LibraryAccess(ProductPlan.Free,new Settings {FreeFolders=[extra.Id]},[],folders).CheckFolder(extra.Id);
        new LibraryAccess(ProductPlan.Free,new Settings(),[],folders.Take(4)).CheckCreateFolder();
        new LibraryAccess(ProductPlan.Pro,new Settings(),[],folders).CheckCreateFolder();
    }

    [Fact] public void OfflinePlanExpiresAtEarlierOfGrantOrSevenDays()
    {
        var now=DateTimeOffset.UtcNow;
        var grant=new DesktopGrant("Pro","trial",now.AddDays(14),new(null,null,null,true));
        Assert.Equal(ProductPlan.Pro,grant.Resolve(now,now.AddDays(6)));
        Assert.Equal(ProductPlan.Free,grant.Resolve(now,now.AddDays(7)));
        Assert.Equal(ProductPlan.Free,grant.Resolve(now,now.AddSeconds(-1)));
        Assert.Equal(ProductPlan.Free,(grant with {ValidUntil=now}).Resolve(now,now));
        Assert.Equal(ProductPlan.Free,(grant with {Status="revoked"}).Resolve(now,now));
    }

    [Fact] public void QuotasHandleBoundariesWithoutOverflow()
    {
        var allowance = new ResourceAllowance(10);
        Assert.True(allowance.CanAdd(9, 1)); Assert.False(allowance.CanAdd(10, 1));
        Assert.False(allowance.CanAdd(11, 0));
        Assert.True(new ResourceAllowance(null).CanAdd(long.MaxValue, long.MaxValue));
        Assert.False(new ResourceAllowance(long.MaxValue).CanAdd(long.MaxValue, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceAllowance(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => allowance.CanAdd(-1, 1));
    }
    [Fact] public void WorkspaceRolesAreBoundToAccountAndWorkspace()
    {
        var account = new AccountIdentity("synthetic-account"); var workspace = Guid.NewGuid();
        var owner = new WorkspaceMembership(account.AccountId, workspace, WorkspaceRole.Owner);
        Assert.True(WorkspaceAccess.Allows(account, workspace, owner, WorkspaceAction.ManageBilling));
        Assert.False(WorkspaceAccess.Allows(new("other"), workspace, owner, WorkspaceAction.Read));
        Assert.False(WorkspaceAccess.Allows(account, Guid.NewGuid(), owner, WorkspaceAction.Read));
        Assert.False(WorkspaceAccess.Allows(account, workspace, null, WorkspaceAction.Read));
        Assert.False(WorkspaceAccess.Allows(account, workspace, owner with { Role = WorkspaceRole.Admin }, WorkspaceAction.ManageBilling));
        Assert.False(WorkspaceAccess.Allows(account, workspace, owner with { Role = WorkspaceRole.Viewer }, WorkspaceAction.Edit));
        Assert.True(WorkspaceAccess.Allows(account, workspace, owner with { Role = WorkspaceRole.Editor }, WorkspaceAction.Edit));
    }
}
