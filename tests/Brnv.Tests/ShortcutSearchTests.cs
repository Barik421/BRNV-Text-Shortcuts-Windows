using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class ShortcutSearchTests
{
    [Fact]
    public void SearchesActiveItemsAndRanksExactTriggerFirst()
    {
        var exact = new Shortcut { Trigger = "test" };
        var body = new Shortcut { Text = "A TEST", Favorite = true };
        var name = new Shortcut { Name = "Testing" };
        Shortcut[] items = [body, name, exact, exact with { Enabled = false }, name with { Deleted = true }];
        Assert.Equal(new[] { exact, body, name }, ShortcutSearch.Find(items, " TEST "));
    }
}
