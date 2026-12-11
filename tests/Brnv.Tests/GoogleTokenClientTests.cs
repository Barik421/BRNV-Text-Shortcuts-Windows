using System.Net;
using Brnv.Core;
using Brnv.Desktop;
using Xunit;

namespace Brnv.Tests;

public sealed class GoogleTokenClientTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string? Body;
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Request = request; Body = await request.Content!.ReadAsStringAsync(token);
            return new(Status) { Content = new StringContent("{\"access_token\":\"synthetic-access\",\"expires_in\":3600}") };
        }
    }

    [Fact] public async Task ExchangesVerifiedCodeWithPkceAndNoClientSecret()
    {
        var handler = new Handler(); using var http = new HttpClient(handler);
        var flow = GoogleAuthorization.Start("public-client", new Uri("http://127.0.0.1:49152/callback/"));
        var code = flow.VerifyCallback(new Uri($"{flow.RedirectUri}?state={flow.State}&code=synthetic-code"));
        var tokens = await new GoogleTokenClient(http).ExchangeAsync("public-client", flow, code, CancellationToken.None);
        Assert.Equal("synthetic-access", tokens.AccessToken);
        Assert.Equal("https://oauth2.googleapis.com/token", handler.Request!.RequestUri!.AbsoluteUri);
        Assert.Contains("code_verifier=" + flow.CodeVerifier, handler.Body);
        Assert.DoesNotContain("client_secret", handler.Body);
    }

    [Fact] public async Task FailureDoesNotExposeResponseBody()
    {
        using var http = new HttpClient(new Handler { Status = HttpStatusCode.BadRequest });
        var flow = GoogleAuthorization.Start("public-client", new Uri("http://127.0.0.1:49152/callback/"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GoogleTokenClient(http).ExchangeAsync("public-client", flow, "synthetic-code", CancellationToken.None));
        Assert.Equal("GoogleOAuthFailed", error.Message);
    }
}
