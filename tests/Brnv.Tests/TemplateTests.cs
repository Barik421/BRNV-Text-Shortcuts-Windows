using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class TemplateTests
{
    [Fact]
    public void ClipboardReadIsLazyAndCopiedTokensStayLiteral()
    {
        var answers = new Dictionary<string, string> { ["name"] = "Alex" };
        Assert.True(ShortcutTemplate.TryFillClipboard("⟦name⟧", answers, () => throw new Exception()));
        const string template = "⟦name⟧: ⟦clipboard⟧⟦cursor⟧⟦clipboard⟧";
        const string copied = "  👋\n⟦cursor⟧ ⟦time⟧  ";
        Assert.Equal(["name"], ShortcutTemplate.Questions(template));
        Assert.False(ShortcutTemplate.TryFillClipboard(template, answers, () => ""));
        var reads = 0;
        Assert.True(ShortcutTemplate.TryFillClipboard(template, answers, () => { reads++; return copied; }));
        var result = ShortcutTemplate.PrepareInsertion(template, answers, DateTime.Now, "");
        Assert.Equal(1, reads);
        Assert.Equal("Alex: " + copied + copied, result.Text);
        Assert.Equal(new System.Globalization.StringInfo(copied).LengthInTextElements, result.MoveLeft);
    }

    [Fact]
    public void PreviewUsesInsertionRulesAndShowsCaretAfterUnicode()
    {
        const string template = "⟦name⟧👋⟦cursor⟧\n⟦date⟧ ⟦amount⟧";
        var answers = new Dictionary<string, string> { ["name"] = "Оля", ["amount"] = "50" };
        var now = new DateTime(2026, 1, 5);
        var preview = ShortcutTemplate.Preview(template, answers, now);
        Assert.Equal(ShortcutTemplate.PrepareInsertion(template, answers, now, "").Text, preview.Text);
        Assert.Equal("Оля👋".Length, preview.Caret);
        Assert.True(ShortcutTemplate.HasFields("⟦time⟧"));
        Assert.True(ShortcutTemplate.HasFields(ShortcutTemplate.Cursor));
        Assert.False(ShortcutTemplate.HasFields("Hello ⟦unknown⟧"));
    }

    [Fact]
    public void ReusesAnswersWithoutInterpretingThem()
    {
        const string text = "⟦name⟧ 👋 ⟦amount⟧\n⟦name⟧ ⟦date⟧ ⟦time⟧";
        Assert.Equal(new[] { "name", "amount" }, ShortcutTemplate.Questions(text));
        var answers = new Dictionary<string, string> { ["name"] = "Оля ⟦time⟧", ["amount"] = "50,00" };
        Assert.Equal("Оля ⟦time⟧ 👋 50,00\nОля ⟦time⟧ 05.01.2026 03:04",
            ShortcutTemplate.Render(text, answers, new DateTime(2026,1,5,3,4,0)));
    }

    [Fact]
    public void LegacyAndUnknownTokensStayLiteral()
    {
        const string text = "{name} {{date}} ⟦unknown⟧";
        Assert.Empty(ShortcutTemplate.Questions(text));
        Assert.Equal(text, ShortcutTemplate.Render(text, new Dictionary<string,string>(), DateTime.Now));
    }
}
