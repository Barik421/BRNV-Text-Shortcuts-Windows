namespace Brnv.Core;

// Holds only a candidate prefix, never general typing history.
public sealed class TriggerMatcher
{
    private sealed class Node { public Dictionary<char, Node> Children { get; } = []; public Shortcut? Value { get; set; } }
    private Node root = new();
    private Node? candidate;
    private bool boundary = true;
    private bool ignoreCase;
    private char Key(char c) => ignoreCase ? char.ToUpperInvariant(c) : c;
    public void Configure(IEnumerable<Shortcut> values, bool ignoreTriggerCase = false)
    {
        ignoreCase = ignoreTriggerCase;
        root = new();
        foreach (var value in values.Where(x => x.Enabled && !x.Deleted))
        foreach (var trigger in value.Triggers())
        {
            var node = root;
            foreach (var c in trigger)
            {
                var key = Key(c);
                if (!node.Children.TryGetValue(key, out var next)) node.Children[key] = next = new();
                node = next;
            }
            if (node.Value != null) throw new ValidationException("DuplicateTrigger");
            // Erase exactly what was typed, but keep the original ID for statistics.
            node.Value = trigger == value.Trigger ? value : value with { Trigger = trigger, Aliases = [] };
        }
        Reset();
    }
    public void Reset() { candidate = null; boundary = true; }
    public Shortcut? Feed(char c, bool delimiterMode = false, string delimiters = " \t\n", bool injected = false)
    {
        if (injected) return null;
        if (delimiterMode && delimiters.Contains(c))
        {
            var result = candidate?.Value;
            Reset();
            return result;
        }
        if (candidate == null && !boundary) { boundary = char.IsWhiteSpace(c); return null; }
        if (!(candidate ?? root).Children.TryGetValue(Key(c), out candidate))
        { candidate = null; boundary = char.IsWhiteSpace(c); return null; }
        if (!delimiterMode)
        {
            var result = candidate.Value;
            if (result != null) { Reset(); return result; }
        }
        return null;
    }
    public static bool HasOverlap(IEnumerable<Shortcut> values) => FindOverlap(values) != null;

    public static string? Conflict(IEnumerable<Shortcut> values, Settings settings)
    {
        var pair = FindOverlap(values, settings.IgnoreTriggerCase, settings.DelimiterMode);
        return pair is null ? null : pair.Value.Short.Length == pair.Value.Long.Length ? "DuplicateTrigger" : "Overlap";
    }

    public static (string Short, string Long)? FindOverlap(IEnumerable<Shortcut> values, bool ignoreCase = false, bool delimiterMode = false)
    {
        if (delimiterMode && !ignoreCase) return null;
        var active = values.Where(x => x.Enabled && !x.Deleted).SelectMany(x => x.Triggers())
            .Select(t => (Original:t, Key:ignoreCase ? new string(t.Select(char.ToUpperInvariant).ToArray()) : t))
            .OrderBy(t => t.Key, StringComparer.Ordinal).ToArray();
        for (var i = 1; i < active.Length; i++)
            if (delimiterMode ? active[i].Key == active[i-1].Key : active[i].Key.StartsWith(active[i - 1].Key, StringComparison.Ordinal))
                return (active[i - 1].Original, active[i].Original);
        return null;
    }
}
