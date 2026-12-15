using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class HotkeyTests
{
    [Fact]
    public void LegacyPauseAndNewSearchSurviveSettingsCopy()
    {
        var settings = new Settings();
        Assert.Equal(GlobalHotkey.Parse("Ctrl+Alt+F8"), GlobalHotkey.Parse(settings.PauseKey));
        Assert.Equal(0x20u, GlobalHotkey.Parse(settings.SearchKey)!.Key);
        settings.CopyFrom(new Settings { SearchKey = "Ctrl+Shift+F" });
        Assert.Equal(new GlobalHotkey("Ctrl+Shift", "F", 0x4006, 70), GlobalHotkey.Parse(settings.SearchKey));
        Assert.Null(GlobalHotkey.Parse("Ctrl+Alt+F13"));
        Assert.Null(GlobalHotkey.Parse("Space"));
    }
}
