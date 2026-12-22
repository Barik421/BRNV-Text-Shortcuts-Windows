namespace Brnv.Core;

public sealed record DesktopLimits(int? ActiveShortcuts, int? Folders, int? Expansions, bool Advanced);
public sealed record DesktopGrant(string Plan, string Status, DateTimeOffset? ValidUntil, DesktopLimits Limits)
{
    public ProductPlan Resolve(DateTimeOffset verified, DateTimeOffset now)
    {
        if (now < verified || now - verified >= TimeSpan.FromDays(7) || ValidUntil is not {} end ||
            now >= end || Limits is not { Advanced:true, ActiveShortcuts:null, Folders:null, Expansions:null } ||
            Status is not ("active" or "trial" or "canceled" or "grace")) return ProductPlan.Free;
        return Plan switch {
            "Business" when Status != "grace" => ProductPlan.Business,
            "Pro" => ProductPlan.Pro,
            _ => ProductPlan.Free
        };
    }
}

// Free selection is device-local. Never change Enabled or delete data during a plan change.
public sealed class LibraryAccess
{
    public const int ShortcutLimit = 40, FolderLimit = 5;
    public bool Advanced { get; }
    public IReadOnlySet<Guid> Active { get; }
    public IReadOnlySet<Guid> Folders { get; }
    public static bool NeedsPro(Shortcut item) => item.Aliases.Length != 0 || item.Formatting.Length != 0 ||
        ShortcutTemplate.HasFields(TemplateField.Display(item.Text));

    public LibraryAccess(ProductPlan plan, Settings settings, IEnumerable<Shortcut> items, IEnumerable<Category> folders)
    {
        Advanced = PlanPolicy.Includes(plan, ProductFeature.AdvancedTemplates);
        var eligible = items.Where(s => s.Enabled && !s.Deleted);
        Active = Advanced ? eligible.Select(s=>s.Id).ToHashSet() :
            Select(eligible.Where(s=>!NeedsPro(s)).OrderBy(s=>s.Created).ThenBy(s=>s.Id).Select(s=>s.Id),
                settings.FreeShortcuts, ShortcutLimit);
        Folders = Advanced ? folders.Select(f=>f.Id).ToHashSet() :
            Select(folders.OrderBy(f=>f.Id).Select(f=>f.Id), settings.FreeFolders, FolderLimit);
    }

    private static HashSet<Guid> Select(IEnumerable<Guid> candidates, Guid[]? preferred, int limit)
    {
        var ids = candidates.ToArray();
        return (preferred ?? []).Intersect(ids).Concat(ids).Distinct().Take(limit).ToHashSet();
    }

    public void CheckFolder(Guid? destination)
    {
        if (!Advanced && destination.HasValue && !Folders.Contains(destination.Value))
            throw new ValidationException("FolderLimit");
    }
    public void CheckCreateFolder()
    {
        if (!Advanced && Folders.Count >= FolderLimit) throw new ValidationException("FolderLimit");
    }
    public void CheckSave(Shortcut item, Shortcut? previous)
    {
        if (Advanced) return;
        if (previous?.CategoryId != item.CategoryId) CheckFolder(item.CategoryId);
        if (NeedsPro(item)) throw new ValidationException("PlanPro");
        if (item.Enabled && !Active.Contains(item.Id) && Active.Count >= ShortcutLimit)
            throw new ValidationException("ShortcutLimit");
    }
}
