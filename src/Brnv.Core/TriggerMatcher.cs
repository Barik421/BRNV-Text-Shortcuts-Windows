namespace Brnv.Core;

// Holds only a candidate prefix, never general typing history.
public sealed class TriggerMatcher
{
    private sealed class Node { public Dictionary<char, Node> Children { get; } = []; public Shortcut? Value { get; set; } }
    private Node root = new();
    private Node? candidate;
    private bool boundary = true;
    public void Configure(IEnumerable<Shortcut> values)
    {
        root = new();
        foreach (var value in values.Where(x => x.Enabled && !x.Deleted))
        {
            var node = root;
            foreach (var c in value.Trigger) { if (!node.Children.TryGetValue(c, out var next)) node.Children[c] = next = new(); node = next; }
            node.Value = value;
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
        if (!(candidate ?? root).Children.TryGetValue(c, out candidate))
        { candidate = null; boundary = char.IsWhiteSpace(c); return null; }
        if (!delimiterMode)
        {
            var result = candidate.Value;
            if (result != null) { Reset(); return result; }
        }
        return null;
    }
    public static bool HasOverlap(IEnumerable<Shortcut> values)
    {
        var active = values.Where(x => x.Enabled && !x.Deleted).OrderBy(x => x.Trigger, StringComparer.Ordinal).ToArray();
        for (var i = 1; i < active.Length; i++) if (active[i].Trigger.StartsWith(active[i - 1].Trigger, StringComparison.Ordinal)) return true;
        return false;
    }
}
