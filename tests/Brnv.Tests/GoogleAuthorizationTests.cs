using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public sealed class GoogleAuthorizationTests
{
    [Fact] public void UsesDriveFileScopeAndRejectsMismatchedStateOrRedirect()
    {
        var redirect = new Uri("http://127.0.0.1:49152/callback/");
        var flow = GoogleAuthorization.Start("public-client-id", redirect);
        Assert.Contains("drive.file", Uri.UnescapeDataString(flow.AuthorizationUrl.Query));
        Assert.Contains("code_challenge_method=S256", flow.AuthorizationUrl.Query);
        Assert.Equal(43, flow.CodeVerifier.Length);
        Assert.Equal("test-code", flow.VerifyCallback(new Uri($"{redirect}?state={flow.State}&code=test-code")));
        Assert.Throws<InvalidOperationException>(() => flow.VerifyCallback(new Uri($"{redirect}?state=wrong&code=test-code")));
        Assert.Throws<InvalidOperationException>(() => flow.VerifyCallback(new Uri($"http://127.0.0.1:49153/callback/?state={flow.State}&code=test-code")));
        Assert.Throws<ArgumentException>(() => GoogleAuthorization.Start("public-client-id", new Uri("https://example.com/callback")));
    }
}
