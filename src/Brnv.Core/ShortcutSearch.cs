namespace Brnv.Core;

public static class ShortcutSearch
{
    public static IEnumerable<Shortcut> PinsFirst(IEnumerable<Shortcut> sorted) =>
        sorted.OrderByDescending(s => s.Pinned);

    public static IEnumerable<Shortcut> Find(IEnumerable<Shortcut> library, string query)
    {
        query = query.Trim();
        return library.Where(s => s.Enabled && !s.Deleted &&
            (s.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             s.Triggers().Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
             s.Text.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(s => query.Length > 0 && s.Triggers().Contains(query, StringComparer.OrdinalIgnoreCase))
            .ThenByDescending(s => s.Pinned).ThenByDescending(s => s.Favorite).ThenByDescending(s => s.LastUsed)
            .ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase);
    }
}
