namespace Brnv.Core;

public sealed record Shortcut
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Trigger { get; set; } = "";
    public string Text { get; set; } = "";
    public Guid? CategoryId { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Favorite { get; set; }
    public DateTimeOffset Created { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset Modified { get; set; } = DateTimeOffset.UtcNow;
    public long Revision { get; set; } = 1;
    public bool Deleted { get; set; }
    public long UsageCount { get; set; }
    public DateTimeOffset? LastUsed { get; set; }
}
public sealed record Category(Guid Id, string Name, Guid? ParentId = null)
{
    public bool Pinned { get; init; }
}
public sealed record UsageDay(string DeviceId, DateOnly Day, long Count, long Characters);
public sealed class Settings
{
    public string Theme { get; set; } = "System";
    public string Language { get; set; } = "System";
    public bool CloseToTray { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool Startup { get; set; }
    public bool Enabled { get; set; } = true;
    public bool DelimiterMode { get; set; }
    public string Delimiters { get; set; } = " \t\n";
    public string ExcludedApps { get; set; } = "keepass;1password;bitwarden";
    public string SearchKey { get; set; } = "Ctrl+Alt+Space";
    public string PauseKey { get; set; } = "F8";
    public bool ClipboardInsertion { get; set; }
    public bool AnalyticsConsent { get; set; }
    public bool AutomaticBackups { get; set; } = true;
    public bool NumberShortcuts { get; set; }
    public int CharactersPerMinute { get; set; } = 200;
    public bool WelcomePending { get; set; }
    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N");
    public string InstallationId { get; set; } = Guid.NewGuid().ToString("N");
    public void CopyFrom(Settings value)
    {
        Theme = value.Theme; Language = value.Language; CloseToTray = value.CloseToTray; MinimizeToTray = value.MinimizeToTray;
        Startup = value.Startup; Enabled = value.Enabled; DelimiterMode = value.DelimiterMode; Delimiters = value.Delimiters;
        ExcludedApps = value.ExcludedApps; PauseKey = value.PauseKey; SearchKey = value.SearchKey; ClipboardInsertion = value.ClipboardInsertion;
        AnalyticsConsent = value.AnalyticsConsent; CharactersPerMinute = value.CharactersPerMinute;
        AutomaticBackups = value.AutomaticBackups;
        NumberShortcuts = value.NumberShortcuts;
    }
}
public sealed record Archive(int SchemaVersion, List<Shortcut> Shortcuts, List<Category> Categories);
public sealed class ValidationException(string key) : Exception(key);
public static class Validation
{
    public static void Shortcut(Shortcut value, IEnumerable<Shortcut> existing)
    {
        if (string.IsNullOrWhiteSpace(value.Name) || string.IsNullOrWhiteSpace(value.Text) ||
            value.Trigger.Length is < 2 or > 64 || value.Trigger.Any(char.IsWhiteSpace) || value.Trigger.Any(char.IsControl))
            throw new ValidationException("InvalidShortcut");
        if (existing.Any(x => !x.Deleted && x.Id != value.Id && x.Trigger == value.Trigger))
            throw new ValidationException("DuplicateTrigger");
    }
}
public static class Statistics
{
    public static long Saved(Shortcut s) => Math.Max(0, s.Text.EnumerateRunes().Count() - s.Trigger.EnumerateRunes().Count());
    public static double Minutes(long characters, int speed) => characters / (double)Math.Max(1, speed);
}
