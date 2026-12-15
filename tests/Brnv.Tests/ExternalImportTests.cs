using Brnv.Core;
using System.IO.Compression;
using Xunit;

namespace Brnv.Tests;

public class ExternalImportTests
{
    [Fact]
    public void IncompleteRowsCanBeRepairedOrSkipped()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        try
        {
            File.WriteAllText(path, "abbreviation,snippet,label\n;a,Hello,A\n,World,B\n;c,,C");
            var preview = ShortcutExchange.ReadFile(path);
            Assert.Single(preview.Prepare([]).Shortcuts);
            Assert.False(preview.Rows[2].Included);
            preview.Rows[1].Trigger = ";b";
            preview.Rows[1].Included = true;
            Assert.Equal(2, preview.Prepare([]).Shortcuts.Count);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("label,abbreviation,snippet")]
    [InlineData("name,shortcut,contents")]
    public void ReadsHeadersInFileOrder(string headers)
    {
        var preview = ShortcutExchange.Read(headers + "\nHello,;h,\"👋,\nworld\"", true);
        var item = Assert.Single(preview.Prepare([]).Shortcuts);
        Assert.Equal("Hello", item.Name);
        Assert.Equal(";h", item.Trigger);
        Assert.Equal("👋,\nworld", item.Text);
    }

    [Fact]
    public void RaycastKeepsMissingKeywordsForReview()
    {
        var preview = ShortcutExchange.Read("""[{"name":"A","keyword":";a","text":"Hello"},{"name":"B","text":"{clipboard}"}]""", false);
        Assert.True(preview.TemplatesPresent);
        Assert.Empty(preview.Rows[1].Trigger);
        preview.Rows[1].Trigger = ";b";
        Assert.Equal(2, preview.Prepare([]).Shortcuts.Count);
    }

    [Fact]
    public void ReadsAlfredWithoutExtractingFiles()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".alfredsnippets");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry("hello.json").Open()))
                writer.Write("""{"alfredsnippet":{"name":"Hi","keyword":";hi","snippet":"hello","dontautoexpand":true}}""");
            var item = Assert.Single(ShortcutExchange.ReadFile(path).Prepare([]).Shortcuts);
            Assert.False(item.Enabled);
            Assert.Equal("hello", item.Text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadsAppleXmlAndRejectsBrokenPairs()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".plist");
        try
        {
            File.WriteAllText(path, "<plist><array><dict><key>phrase</key><string> Hi &amp; bye </string><key>shortcut</key><string>;hi</string></dict></array></plist>");
            Assert.Equal(" Hi & bye ", Assert.Single(ShortcutExchange.ReadFile(path).Rows).Text);
            File.WriteAllText(path, "<plist><array><dict><key>phrase</key></dict></array></plist>");
            Assert.Throws<ValidationException>(() => ShortcutExchange.ReadFile(path));
        }
        finally { File.Delete(path); }
    }
}
