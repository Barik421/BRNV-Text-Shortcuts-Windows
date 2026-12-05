namespace Brnv.Desktop;

// Match window ownership, not process equality: browser input providers can live
// in renderer processes. The caller supplies only UIA ancestor window roots.
public static class ExpansionTargetPolicy
{
    public static bool Allows(bool enabled, bool password, nint target, IEnumerable<nint> ancestorRoots)
    {
        if (!enabled || password || target == 0) return false;
        foreach (var root in ancestorRoots.Take(64))
            if (root == target) return true;
        return false;
    }
}
