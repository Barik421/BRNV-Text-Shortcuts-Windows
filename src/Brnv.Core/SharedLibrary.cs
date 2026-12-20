namespace Brnv.Core;

public sealed record SharedItem(Guid Id, string Name, string Trigger, string Text,
    FormatSpan[]? Formatting=null, int Version=1)
{
    public Shortcut? ToShortcut()
    {
        if (Version is not (1 or 2) || string.IsNullOrWhiteSpace(Text) || Text.Length>32000 ||
            Version==1 && (Text.IndexOfAny(['⟦','⟧'])>=0 || Formatting is {Length:>0}) ||
            Version==2 && (Formatting is null or {Length:>4096})) return null;
        try
        {
            var fields=new Dictionary<string,TemplateField>();
            var display=TemplateField.Unpack(Text,fields);
            if (display.Contains(ShortcutTemplate.ClipboardToken) || TemplateField.Pack(display,fields)!=Text) return null;
            var shortcut=new Shortcut {Id=Id,Name=Name,Trigger=Trigger,Text=Text,Formatting=Formatting??[]};
            Validation.Shortcut(shortcut,[]);
            return shortcut;
        }
        catch (ValidationException) { return null; }
    }
}
public sealed record SharedFolder(Guid Id, string Name, long Revision, string Role,
    SharedItem[] Items, Dictionary<Guid,string> Grants);
public sealed record SharedLibrary(Guid AccountId, SharedFolder[] Folders)
{
    // Team data stays outside the personal repository, export and Drive sync.
    public List<Shortcut> Active(IEnumerable<Shortcut> personal, Settings settings)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var prefixes = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<Guid>();
        var result = new List<Shortcut>();
        string Key(string t) => settings.IgnoreTriggerCase ? new string(t.Select(char.ToUpperInvariant).ToArray()) : t;
        void Add(string key)
        {
            used.Add(key);
            if (!settings.DelimiterMode)
                for (int i=1;i<key.Length;i++) prefixes.Add(key[..i]);
        }
        foreach (var s in personal)
        {
            ids.Add(s.Id);
            if (s.Enabled && !s.Deleted) foreach (var t in s.Triggers()) Add(Key(t));
        }
        foreach (var item in Folders.OrderBy(f=>f.Id).SelectMany(f=>f.Items))
        {
            if (item.Id == Guid.Empty || !ids.Add(item.Id) || item.ToShortcut() is not {} shortcut) continue;
            var key = Key(item.Trigger);
            if (used.Contains(key) || prefixes.Contains(key) || !settings.DelimiterMode &&
                Enumerable.Range(1,key.Length-1).Any(i=>used.Contains(key[..i]))) continue;
            Add(key);
            result.Add(shortcut);
        }
        return result;
    }
}
