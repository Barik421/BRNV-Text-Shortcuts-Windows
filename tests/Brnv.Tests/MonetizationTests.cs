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
        Assert.True(new FreeFeatureAccess().Allows("all_implemented_features"));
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
