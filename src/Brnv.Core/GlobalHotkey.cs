namespace Brnv.Core;

public sealed record GlobalHotkey(string Prefix, string Name, uint Modifiers, uint Key)
{
    public static readonly string[] Prefixes = ["Ctrl+Alt", "Ctrl+Shift", "Alt+Shift", "Ctrl+Alt+Shift"];
    public static readonly string[] Keys = ["Space", .. Enumerable.Range(1, 12).Select(i => $"F{i}"),
        .. "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(c => c.ToString())];

    public static GlobalHotkey? Parse(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        // Older versions saved only the pause function key.
        if (!value.Contains('+') && value.StartsWith('F')) value = "Ctrl+Alt+" + value;
        var split = value.LastIndexOf('+');
        if (split < 0) return null;
        var prefix = value[..split];
        var name = value[(split + 1)..];
        uint flags = prefix switch
        {
            "Ctrl+Alt" => 3, "Ctrl+Shift" => 6, "Alt+Shift" => 5, "Ctrl+Alt+Shift" => 7, _ => 0
        };
        if (flags == 0 || !Keys.Contains(name)) return null;
        uint key = name switch
        {
            "Space" => 0x20,
            { Length: 1 } => name[0],
            _ => 0x6F + uint.Parse(name[1..])
        };
        return new(prefix, name, flags | 0x4000, key);
    }
}
