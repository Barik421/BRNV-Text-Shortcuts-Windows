using Brnv.Desktop;
using Xunit;

namespace Brnv.Tests;

public sealed class ExpansionTargetTests
{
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
