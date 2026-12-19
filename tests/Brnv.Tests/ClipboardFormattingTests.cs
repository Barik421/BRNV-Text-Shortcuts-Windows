using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class ClipboardFormattingTests
{
    [Fact]
    public void BrowserStylesRespectUnicodeWhitespaceAndNestedOverrides()
    {
        const string html = """
            <html><body><p style="text-align:center"><!--StartFragment--><strong>Привіт&nbsp;👋</strong>
            <script>ignored</script><em>OK</em><u>!</u></p><p><mark>more</mark><!--EndFragment--></p></body></html>
            """;
        const string text = "Привіт  👋\nOK!\n\nmore";
        var spans = ClipboardFormatting.FromHtml(html,text);
        Assert.Equal(["Привіт  👋","OK","!","more"],spans.Select(s=>text.Substring(s.Start,s.Length)));
        Assert.Equal([Emphasis.Bold,Emphasis.Italic,Emphasis.Underline,Emphasis.Highlight],spans.Select(s=>s.Style));
        Assert.Equal(Alignment.Center,spans[0].Align);
        Assert.Equal(Alignment.Left,spans[^1].Align);
    }

    [Fact]
    public void WordInlineStylesAndUnformattedGaps()
    {
        var spans = ClipboardFormatting.FromHtml("<p><span style='font-weight:700'>A</span> plain <b>B</b></p>","A plain B");
        Assert.Equal(2,spans.Length);
        Assert.Equal(8,spans[1].Start);
        Assert.Empty(ClipboardFormatting.FromHtml("<b>wrong</b>","original"));
        Assert.Empty(ClipboardFormatting.FromHtml("<img src='http://invalid/'>",""));
    }

    [Fact]
    public void LargeStyledTextKeepsPositions()
    {
        var text = new string('я', 20000) + "👋";
        Assert.Equal(new FormatSpan(0,text.Length,Emphasis.Italic|Emphasis.Bold,Alignment.Right),
            Assert.Single(ClipboardFormatting.FromHtml("<div align=right><strong><i>"+text+"</i></strong></div>",text)));
    }
}
