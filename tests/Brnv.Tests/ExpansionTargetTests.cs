using Brnv.Desktop;
using Xunit;

namespace Brnv.Tests;

public sealed class ExpansionTargetTests
{
    [Theory]
    [InlineData("BRNV End938544", "938544", "BRNV End938544")]
    [InlineData("Hi ;ok⟦cursor⟧ next", ";ok", "Hi ;ok")]
    [InlineData("⟦name⟧ sent ;ok", ";ok", " sent ;ok")]
    [InlineData("first\r\nlast ;ok", ";ok", "last ;ok")]
    [InlineData("Hello", ";ok", null)]
    [InlineData("⟦amount⟧;ok", ";ok", null)]
    public void BrowserGuardUsesLiteralTextAtCaret(string text, string trigger, string? expected)
        => Assert.Equal(expected, ExpansionTargetPolicy.BrowserReplacementTail(text, trigger));

    [Fact] public void BrowserGuardBoundsLongReplacements()
        => Assert.Equal(27, ExpansionTargetPolicy.BrowserReplacementTail(new string('a',10000) + ";ok", ";ok")!.Length);

    [Fact] public void WindowlessRendererFieldCanBelongToForegroundWindow()
    {
        Assert.True(ExpansionTargetPolicy.Allows(true, false, 42, [0, 0, 42]));
        Assert.False(ExpansionTargetPolicy.Allows(true, false, 42, [0, 0, 73]));
        Assert.False(ExpansionTargetPolicy.Allows(true, false, 42, []));
    }
    [Fact] public void PasswordDisabledAndUnknownTargetsStayBlocked()
    {
        Assert.False(ExpansionTargetPolicy.Allows(true, true, 42, [42]));
        Assert.False(ExpansionTargetPolicy.Allows(false, false, 42, [42]));
        Assert.False(ExpansionTargetPolicy.Allows(true, false, 0, [0]));
    }
    [Fact] public void AncestorTraversalIsBounded()
    {
        Assert.True(ExpansionTargetPolicy.Allows(true, false, 42, Enumerable.Repeat((nint)0, 63).Append(42)));
        Assert.False(ExpansionTargetPolicy.Allows(true, false, 42, Enumerable.Repeat((nint)0, 64).Append(42)));
    }
}
