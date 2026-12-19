using Brnv.Core;
using Brnv.Desktop;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public class TriggerCaseTests
{
    private static Shortcut Sample(string trigger) => new() { Name = "Example", Trigger = trigger, Text = "Hello, Київ!" };

    [Theory]
    [InlineData(";hi",false)]
    [InlineData(";Hi",false)]
    [InlineData(";HI",true)]
    [InlineData(";ПРИВІТ",true)]
    [InlineData(";ПрИвІт",false)]
    public void MixedCaseWorksForPrimaryAndAlias(string input, bool delimiter)
    {
        var row = Sample(";hi") with { Aliases = [";привіт"] };
        var matcher = new TriggerMatcher();
        matcher.Configure([row], true);
        var typed = delimiter ? input + " " : input;
        foreach (var c in typed[..^1]) Assert.Null(matcher.Feed(c, delimiter));
        var result = matcher.Feed(typed[^1], delimiter);
        Assert.Equal(row.Id, result?.Id);
        Assert.Equal("Hello, Київ!", result?.Text);
        Assert.Equal(input.Length, result?.Trigger.Length);
    }

    [Fact]
    public void CaseSensitivityIsDefaultAndPreferencePersists()
    {
        using var repo = new Repository(":memory:");
        var settings = repo.LoadSettings();
        Assert.False(settings.IgnoreTriggerCase);
        var matcher = new TriggerMatcher();
        matcher.Configure([Sample(";hi")]);
        foreach (var c in ";HI") Assert.Null(matcher.Feed(c));
        settings.CopyFrom(new Settings { IgnoreTriggerCase=true });
        repo.SaveSettings(settings);
        Assert.True(repo.LoadSettings().IgnoreTriggerCase);
        Assert.Equal("Done ;HI",ExpansionTargetPolicy.BrowserReplacementTail("Done ;HI",";hi",true));
    }

    [Fact]
    public void CaseCollisionsAreDetectedEvenWithDelimiters()
    {
        var first = Sample(";hi");
        var second = Sample(";ok") with { Aliases=[";HI"] };
        var settings = new Settings { IgnoreTriggerCase = true, DelimiterMode = true };
        Assert.Equal("DuplicateTrigger", TriggerMatcher.Conflict([first,second], settings));
        Assert.Null(TriggerMatcher.Conflict([first,second with { Enabled=false }],settings));
        Assert.Null(TriggerMatcher.Conflict([first,Sample(";HIGH")], settings));
        settings.DelimiterMode=false;
        Assert.Equal("Overlap", TriggerMatcher.Conflict([first,Sample(";HIGH")], settings));
        settings.IgnoreTriggerCase=false;
        Assert.Null(TriggerMatcher.Conflict([first,second],settings));
    }
}
