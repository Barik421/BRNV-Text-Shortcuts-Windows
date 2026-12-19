using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class CursorTests
{
    [Theory]
    [InlineData("⟦cursor⟧abc", "", "abc", 3)]
    [InlineData("abc⟦cursor⟧", " ", "abc ", 1)]
    [InlineData("abc", " ", "abc ", 0)]
    [InlineData("№ ⟦cursor⟧ 👩‍💻\r\nе́", "", "№  👩‍💻\r\nе́", 4)]
    [InlineData("⟦name⟧⟦cursor⟧⟦amount⟧", "", "⟦cursor⟧50", 2)]
    public void CountsRenderedTextElements(string source, string delimiter, string expected, int steps)
    {
        var answers = new Dictionary<string,string> { ["name"] = "⟦cursor⟧", ["amount"] = "50" };
        Assert.Equal((expected, steps), ShortcutTemplate.PrepareInsertion(source, answers, DateTime.Now, delimiter));
    }

    [Fact]
    public void ClickingAgainMovesMarkerWithoutDeletingText()
    {
        var first = ShortcutTemplate.PlaceCursor("abcd", 2);
        Assert.Equal("ab⟦cursor⟧cd", first.Text);
        var moved = ShortcutTemplate.PlaceCursor(first.Text, first.Text.Length);
        Assert.Equal("abcd⟦cursor⟧", moved.Text);
        Assert.Equal(moved.Text.Length, moved.Caret);
        Assert.Equal("⟦cursor⟧abcd", ShortcutTemplate.PlaceCursor(moved.Text, 0).Text);
    }
}
