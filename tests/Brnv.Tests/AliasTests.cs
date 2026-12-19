using System.Text.Json;
using Brnv.Core;
using Brnv.Storage;
using Xunit;

namespace Brnv.Tests;

public class AliasTests
{
    private static Shortcut Sample() => new() { Name = "Reply", Trigger = ";hello", Aliases = [";hi", ";привіт"], Text = "Hello there!" };

    [Fact]
    public void MatchedTriggerDeterminesEraseLengthAndSharesUsage()
    {
        using var db = new Repository(":memory:");
        var shortcut = Sample();
        db.Save(shortcut);
        var matcher = new TriggerMatcher();
        matcher.Configure(db.Shortcuts());
        foreach (var trigger in shortcut.Triggers())
        {
            Shortcut? match = null;
            foreach (var c in trigger) match = matcher.Feed(c);
            Assert.NotNull(match);
            Assert.Equal(trigger, match.Trigger);
            Assert.Equal(shortcut.Id, match.Id);
            db.RecordUsage(match.Id, "test", DateTimeOffset.Now, match.Trigger);
        }
        Assert.Equal(3, Assert.Single(db.Shortcuts()).UsageCount);
        Assert.Equal(20, db.Usage().Sum(x => x.Characters));
        Assert.Single(ShortcutSearch.Find(db.Shortcuts(), ";прив"));
    }

    [Fact]
    public void ReportsExactConflictingAliasAndIgnoresDisabledTriggers()
    {
        var other = Sample() with { Trigger = ";hello2", Aliases = [] };
        var first = Sample() with { Trigger = ";a", Aliases = [";hello"] };
        Assert.Equal((";hello", ";hello2"), TriggerMatcher.FindOverlap([other, first])!.Value);
        Assert.Null(TriggerMatcher.FindOverlap([first, other with { Enabled = false }]));
    }

    [Fact]
    public void DuplicateAliasesAndPrefixesAreChecked()
    {
        var s = Sample();
        Assert.Throws<ValidationException>(() => Validation.Shortcut(s with { Aliases = [";hello"] }, []));
        Assert.Throws<ValidationException>(() => Validation.Shortcut(s, [new Shortcut { Trigger = ";hi" }]));
        Assert.True(TriggerMatcher.HasOverlap([s, new Shortcut { Trigger = ";higher" }]));
        var matcher = new TriggerMatcher();
        matcher.Configure([s with { Enabled = false }]);
        Assert.All(";hi", c => Assert.Null(matcher.Feed(c)));
    }

    [Fact]
    public void AliasesRoundTripAndRemovalSyncs()
    {
        using var db = new Repository(":memory:");
        var s = Sample();
        db.Save(s);
        var csv = ShortcutExchange.ExportCsv(db.Shortcuts(), []);
        Assert.Equal(s.Aliases, ShortcutExchange.Read(csv,true).Prepare([]).Shortcuts.Single().Aliases);
        using var other = new Repository(":memory:");
        other.Import(db.Export());
        var before = other.CaptureLibrary();
        var copy = JsonSerializer.Deserialize<LibrarySnapshot>(JsonSerializer.Serialize(before))!;
        Assert.Equal(before.Shortcuts.Single(), copy.Shortcuts.Single());
        db.Save(s with { Aliases = [] });
        other.ApplyLibrary(before, db.CaptureLibrary());
        Assert.Empty(other.Shortcuts().Single().Aliases);
    }
}
