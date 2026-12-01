using System.ComponentModel;
using System.Globalization;
using System.Text.Json;

namespace Brnv.Desktop;

public sealed class Localization : INotifyPropertyChanged
{
    public static Localization Current { get; } = new();
    private Dictionary<string, string> strings = [];
    public event PropertyChangedEventHandler? PropertyChanged;
    public string this[string key] => strings.GetValueOrDefault(key, key);
    public void SetLanguage(string language)
    {
        var code = language == "System" ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : language;
        if (code != "uk") code = "en";
        using var stream = typeof(Localization).Assembly.GetManifestResourceStream($"Brnv.Desktop.Resources.{code}.json")!;
        strings = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }
}
