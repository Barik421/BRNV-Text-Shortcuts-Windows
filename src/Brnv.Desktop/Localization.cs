using System.ComponentModel;
using System.Globalization;
using System.Text.Json;

namespace Brnv.Desktop;

public sealed class Localization : INotifyPropertyChanged
{
    public static Localization Current { get; } = new();
    private Dictionary<string, string> strings = [];
    public static IReadOnlyDictionary<string, string> Languages { get; } = new Dictionary<string, string>
    {
        ["en"] = "English", ["uk"] = "Українська", ["de"] = "Deutsch", ["pl"] = "Polski", ["es"] = "Español",
        ["fr"] = "Français", ["pt"] = "Português", ["it"] = "Italiano", ["ja"] = "日本語", ["ko"] = "한국어", ["zh-Hans"] = "简体中文"
    };
    // Capture the system region before the user selects an interface language.
    internal static readonly string SystemRegion = RegionInfo.CurrentRegion.TwoLetterISORegionName;
    private static readonly string SystemLanguage = CultureInfo.CurrentUICulture.Name;
    public event PropertyChangedEventHandler? PropertyChanged;
    public string this[string key] => strings.GetValueOrDefault(key, key);
    public void SetLanguage(string language)
    {
        var code = language == "System" ? SystemLanguage : language;
        code = code.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh-Hans" : code.Split('-')[0];
        if (!Languages.ContainsKey(code)) code = "en";
        using var stream = typeof(Localization).Assembly.GetManifestResourceStream($"Brnv.Desktop.Resources.{code}.json")!;
        strings = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(code);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(code);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }
}
