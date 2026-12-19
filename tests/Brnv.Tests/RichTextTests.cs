using System.Text;
using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public class RichTextTests
{
    [Fact]
    public void TemplateFieldsKeepStyleWithoutFormattingDelimiter()
    {
        const string template = "A⟦name⟧⟦cursor⟧!";
        var result = RichText.Expand(template, [new(1,6,Emphasis.Bold,0), new(15,1,Emphasis.Italic,0)],
            new Dictionary<string,string> { ["name"] = "Оля👋" }, DateTime.Now);
        Assert.Equal([new FormatSpan(1,5,Emphasis.Bold,0),new FormatSpan(6,1,Emphasis.Italic,0)],result);
    }

    [Fact]
    public void HtmlUsesByteOffsetsAndEscapesUserContent()
    {
        var text = "Готово 👋\n\n  <script>& " + new string('я',20000);
        var html = RichText.ClipboardHtml(text,[new(0,6,Emphasis.Bold,Alignment.Center),new(12,8,Emphasis.Italic,0)]);
        var bytes = Encoding.UTF8.GetBytes(html);
        var offsets = html.Split("\r\n").Skip(1).Take(4).Select(x=>int.Parse(x.Split(':')[1])).ToArray();
        Assert.Equal(bytes.Length, offsets[1]);
        var fragment = Encoding.UTF8.GetString(bytes[offsets[2]..offsets[3]]);
        Assert.StartsWith("<div",fragment);
        Assert.EndsWith("</div>",fragment);
        Assert.Contains("font-weight:bold",fragment);
        Assert.Contains("text-align:center",fragment);
        Assert.Contains("<br>",fragment);
        Assert.DoesNotContain("<script>",fragment);
        var plain = System.Text.RegularExpressions.Regex.Replace(fragment.Replace("</div>", "\n"), "<[^>]*>", "");
        Assert.Equal(text + "\n", System.Net.WebUtility.HtmlDecode(plain));
    }

    [Fact]
    public void DatabaseAndPortableArchivesKeepFormatting()
    {
        var shortcut = new Shortcut { Name="Test", Trigger=";test", Text="Hello",
            Formatting=[new(0,5,Emphasis.Underline|Emphasis.Highlight,Alignment.Right)] };
        using var db = new Repository(":memory:");
        db.Save(shortcut);
        Assert.Equal(shortcut.Formatting,db.Shortcuts().Single().Formatting);
        foreach (var csv in new[]{true,false})
        {
            var data = csv ? ShortcutExchange.ExportCsv(db.Shortcuts(),[]) : db.Export();
            Assert.Equal(shortcut.Formatting,ShortcutExchange.Read(data,csv).Prepare([]).Shortcuts.Single().Formatting);
        }
        Assert.False(RichText.Valid("👋", [new(0,1,Emphasis.Bold,0)]));
        Assert.False(RichText.Valid("Hello", [new(1,int.MaxValue,0,0)]));
    }
}
