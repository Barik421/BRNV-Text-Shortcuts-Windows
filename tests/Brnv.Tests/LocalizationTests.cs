using System.Globalization;
using System.Text.Json;
using Brnv.Desktop;
using Xunit;

namespace Brnv.Tests;

[CollectionDefinition("Localization", DisableParallelization = true)]
public sealed class LocalizationCollection { }

[Collection("Localization")]
public sealed class LocalizationTests
{
    [Fact] public void EveryLocaleHasAllKeysAndNonemptyTranslations()
    {
        var assembly = typeof(Localization).Assembly;
        Dictionary<string, string> Read(string code)
        {
            using var stream = assembly.GetManifestResourceStream($"Brnv.Desktop.Resources.{code}.json");
            Assert.NotNull(stream);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(stream!)!;
        }
        var baseline = Read("en");
        Assert.Equal(11, Localization.Languages.Count); Assert.DoesNotContain("ru", Localization.Languages.Keys);
        foreach (var code in Localization.Languages.Keys)
        {
            var strings = Read(code);
            Assert.Equal(baseline.Keys.Order(), strings.Keys.Order());
            Assert.All(strings.Values, s => Assert.False(string.IsNullOrWhiteSpace(s)));
            Assert.Contains("{0}", strings["About"]);
            Assert.Contains("0.2.0", string.Format(strings["About"], "0.2.0"));
            if (code != "en") Assert.NotEqual(baseline["All"], strings["All"]);
        }
    }
    [Theory]
    [InlineData("de-DE", "Alle Shortcuts")]
    [InlineData("pt-BR", "Todos os atalhos")]
    [InlineData("zh-CN", "所有快捷短语")]
    [InlineData("uk-UA", "Усі шорткати")]
    [InlineData("ru-RU", "All shortcuts")]
    [InlineData("unknown", "All shortcuts")]
    public void LocaleSelectionHandlesRegionsAndFallback(string code, string expected)
    {
        var culture = CultureInfo.CurrentCulture; var ui = CultureInfo.CurrentUICulture;
        try { var l = new Localization(); l.SetLanguage(code); Assert.Equal(expected, l["All"]); }
        finally { CultureInfo.CurrentCulture = culture; CultureInfo.CurrentUICulture = ui; }
    }
}
