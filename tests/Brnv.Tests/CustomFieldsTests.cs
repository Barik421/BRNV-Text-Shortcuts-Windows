using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public class CustomFieldsTests
{
    [Fact]
    public void SyncedFormattingTracksDisplayedFieldsAndCanBeRemoved()
    {
        using var db = new Repository(":memory:");
        using var second = new Repository(":memory:");
        var field = new TemplateField("Client", true, "Alice", []);
        var text = field.Encode() + " 🙂";
        var start = field.Marker.Length + 1;
        db.Save(new Shortcut { Name="Welcome", Trigger=";welcome", Text=text,
            Formatting=[new(start,2,Emphasis.Bold | Emphasis.Italic,Alignment.Center)] });
        var snapshot = db.CaptureLibrary();
        second.ApplyLibrary(second.CaptureLibrary(), snapshot);
        var before = second.CaptureLibrary();
        Assert.Equal(snapshot.Shortcuts.Single(), before.Shortcuts.Single());
        var row = before.Shortcuts.Single();
        Assert.Equal(text,row.Content);
        Assert.NotEmpty(row.Formatting!);
        Assert.Throws<ValidationException>(() => second.ApplyLibrary(before,new([], [row with {
            Formatting=[new(start,1,Emphasis.Bold,Alignment.Center)] }])));
        Assert.Equal(row,second.CaptureLibrary().Shortcuts.Single());
        second.ApplyLibrary(before,new([], [row with { Formatting=null }]));
        Assert.Empty(second.Shortcuts().Single().Formatting);
    }
    [Fact]
    public void RepeatedQuestionsAndSelectedFragmentsStayLiteralThroughExchange()
    {
        var name = new TemplateField("Клієнт", true, "Олена", []);
        var status = new TemplateField("Статус", false, "", [
            new("Очікує", ""), new("Банк", "A|B=100%7C\r\n⟦cursor⟧ ⟦clipboard⟧ 👋")]);
        var definitions = new[] { name, status }.ToDictionary(f => f.Key);
        var source = $"{name.Marker} {status.Marker} {name.Marker}";
        var packed = TemplateField.Pack(source, definitions);
        using var db = new Repository(":memory:");
        db.Save(new Shortcut { Name = "Example", Trigger = ";example", Text = packed });
        var archived = ShortcutExchange.Read(ShortcutExchange.ExportCsv(db.Shortcuts(), []), true).Prepare([]).Shortcuts.Single();
        Assert.Equal(packed, archived.Text);
        Assert.Equal(packed, db.CaptureLibrary().Shortcuts.Single().Content);
        var parsed = new Dictionary<string, TemplateField>();
        Assert.Equal(source, TemplateField.Unpack(archived.Text, parsed));
        Assert.Equal(source, TemplateField.Display(packed));
        Assert.Equal([name.Key, status.Key], ShortcutTemplate.Questions(source));
        Assert.Equal("Олена", parsed[name.Key].Default);
        Assert.True(parsed[name.Key].Required);
        Assert.False(parsed[status.Key].Required);
        Assert.Equal("Очікує", parsed[status.Key].Example);
        var answers = parsed.ToDictionary(p => p.Key, p => p.Value.Example);
        answers[status.Key] = parsed[status.Key].Options[1].Value;
        var result = ShortcutTemplate.PrepareInsertion(source, answers, DateTime.Now, "");
        Assert.Equal($"Олена {status.Options[1].Text} Олена", result.Text);
        Assert.Equal(0, result.MoveLeft);
    }

    [Fact]
    public void RejectsUnknownAndConflictingFields()
    {
        var field = new TemplateField("ID", true, "", []);
        Assert.Throws<ValidationException>(() => TemplateField.Pack(field.Marker, new Dictionary<string, TemplateField>()));
        Assert.Throws<ValidationException>(() => TemplateField.Unpack(field.Encode() + (field with { Default = "X" }).Encode(), new Dictionary<string, TemplateField>()));
        Assert.Throws<ValidationException>(() => (field with { Options = [new("abc",""),new("ABC","")] }).Encode());
    }
}
