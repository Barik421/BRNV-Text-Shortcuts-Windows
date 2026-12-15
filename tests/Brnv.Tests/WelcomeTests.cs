using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public class WelcomeTests
{
    [Fact]
    public void FirstRunSurvivesBackgroundStartupAndDismissalPersists()
    {
        using var db = new Repository(":memory:");
        var settings = db.LoadSettings();
        Assert.True(settings.WelcomePending);
        db.SaveSettings(settings);
        Assert.True(db.LoadSettings().WelcomePending);
        settings.WelcomePending = false;
        db.SaveSettings(settings);
        Assert.False(db.LoadSettings().WelcomePending);
    }

    [Fact]
    public void ExistingInstallationsSkipWelcome()
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<Settings>("{}")!;
        Assert.False(settings.WelcomePending);
    }
}
