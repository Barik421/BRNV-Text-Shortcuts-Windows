namespace Brnv.Desktop;

// Match window ownership, not process equality: browser input providers can live
// in renderer processes. The caller supplies only UIA ancestor window roots.
public static class ExpansionTargetPolicy
{
    // A Chrome replacement can itself end in the trigger at the new caret.
    // Compare only a short literal tail, never template answers or clipboard data.
    public static string? BrowserReplacementTail(string template, string trigger, bool ignoreCase = false)
    {
        var cursor = template.IndexOf(Brnv.Core.ShortcutTemplate.Cursor, StringComparison.Ordinal);
        var before = template.AsSpan(0, cursor < 0 ? template.Length : cursor);
        if (trigger.Length == 0 || !before.EndsWith(trigger, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return null;
        var start = Math.Max(0, before.Length - trigger.Length - 24);
        var tail = before[start..];
        tail = tail[(tail.LastIndexOfAny('⟧', '\r', '\n') + 1)..];
        if (!tail.IsEmpty && char.IsLowSurrogate(tail[0])) tail = tail[1..];
        return tail.Length > trigger.Length ? tail.ToString() : null;
    }

    public static bool Allows(bool enabled, bool password, nint target, IEnumerable<nint> ancestorRoots)
    {
        if (!enabled || password || target == 0) return false;
        foreach (var root in ancestorRoots.Take(64))
            if (root == target) return true;
        return false;
    }
}
