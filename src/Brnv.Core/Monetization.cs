namespace Brnv.Core;

// Future policy only. The shipped FreeFeatureAccess provider remains unrestricted.
public enum ProductPlan { Free, Pro, Business }
public enum ProductFeature { LocalShortcuts, Expansion, ImportExport, PersonalStatistics, BasicSync, AdvancedTemplates, ExtendedHistory, SharedLibraries, TeamAdministration }
public enum WorkspaceRole { Viewer, Editor, Admin, Owner }
public enum WorkspaceAction { Read, Edit, ManageMembers, ManageBilling }
public enum QuotaResource { CloudBytes, HistoryVersions, TeamSeats, SharedLibraries }

public static class PlanPolicy
{
    public static bool Includes(ProductPlan plan, ProductFeature feature) => feature switch
    {
        ProductFeature.LocalShortcuts or ProductFeature.Expansion or ProductFeature.ImportExport or
            ProductFeature.PersonalStatistics or ProductFeature.BasicSync => true,
        ProductFeature.AdvancedTemplates or ProductFeature.ExtendedHistory => plan is ProductPlan.Pro or ProductPlan.Business,
        ProductFeature.SharedLibraries or ProductFeature.TeamAdministration => plan == ProductPlan.Business,
        _ => false
    };
}

// null means unlimited. Concrete cloud/team allowances require a separately agreed catalog.
// No local-shortcut or expansion quota exists. This helper never deletes existing content.
public sealed record ResourceAllowance
{
    public long? Maximum { get; }
    public ResourceAllowance(long? maximum)
    {
        if (maximum < 0) throw new ArgumentOutOfRangeException(nameof(maximum));
        Maximum = maximum;
    }
    public bool CanAdd(long current, long additional)
    {
        if (current < 0 || additional < 0) throw new ArgumentOutOfRangeException();
        return Maximum is not long max || (current <= max && additional <= max - current);
    }
}

// AccountId is an opaque BRNV subject, never an email, Google ID or analytics installation ID.
public sealed record AccountIdentity(string AccountId);
public sealed record WorkspaceMembership(string AccountId, Guid WorkspaceId, WorkspaceRole Role);
public sealed record LibraryScope(string AccountId, Guid? WorkspaceId);
public sealed record EntitlementSnapshot(string AccountId, ProductPlan Plan, DateTimeOffset ValidUntil,
    IReadOnlyDictionary<QuotaResource, ResourceAllowance> Allowances);

// Implementations must verify the issuer/signature and bind claims to the signed-in account.
// Desktop calls are presentation hints; a future service must enforce team/cloud authorization.
public interface IEntitlementService
{
    Task<EntitlementSnapshot?> GetVerifiedAsync(AccountIdentity account, CancellationToken cancellationToken);
    void ClearAccount();
}

public static class WorkspaceAccess
{
    public static bool Allows(AccountIdentity account, Guid workspaceId, WorkspaceMembership? membership, WorkspaceAction action)
    {
        if (string.IsNullOrWhiteSpace(account.AccountId) || membership == null || membership.AccountId != account.AccountId || membership.WorkspaceId != workspaceId)
            return false;
        return action switch
        {
            WorkspaceAction.Read => Enum.IsDefined(membership.Role),
            WorkspaceAction.Edit => membership.Role is WorkspaceRole.Editor or WorkspaceRole.Admin or WorkspaceRole.Owner,
            WorkspaceAction.ManageMembers => membership.Role is WorkspaceRole.Admin or WorkspaceRole.Owner,
            WorkspaceAction.ManageBilling => membership.Role == WorkspaceRole.Owner,
            _ => false
        };
    }
}
