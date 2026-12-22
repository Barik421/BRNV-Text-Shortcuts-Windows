using System.Net;
using System.Net.Http.Json;
using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public sealed class AccountClientTests
{
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(respond(request));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BrowserReplyRemovesQueryAndDoesNotReflectCode(bool accepted)
    {
        var flow=GoogleAuthorization.Start("client",new Uri("http://127.0.0.1:23456/"),accountOnly:true);
        using var buffer=new MemoryStream();
        var uri=new Uri(flow.RedirectUri,"?state="+(accepted?flow.State:"wrong")+"&code=privateFixture");
        var result=LoginCallback.CompleteAsync(flow,uri,buffer,default);
        if(accepted) Assert.Equal("privateFixture",await result);
        else await Assert.ThrowsAsync<InvalidOperationException>(()=>result);
        var html=System.Text.Encoding.UTF8.GetString(buffer.ToArray());
        Assert.Contains("history.replaceState",html);
        Assert.Contains("Cache-Control: no-store",html);
        Assert.Contains(accepted?"if(true)":"if(false)",html);
        Assert.DoesNotContain(flow.State,html);
        Assert.DoesNotContain("privateFixture",html);
    }

    [Fact]
    public void ProfileDoesNotAskForDrive()
    {
        var flow = GoogleAuthorization.Start("client", new Uri("http://127.0.0.1:23456/"), accountOnly:true);
        Assert.Contains("scope=openid email profile&", Uri.UnescapeDataString(flow.AuthorizationUrl.Query));
        Assert.DoesNotContain("drive", flow.AuthorizationUrl.Query);
        Assert.Contains("code_challenge_method=S256", flow.AuthorizationUrl.Query);
    }

    [Theory]
    [InlineData(true,"POST","/v1/account")]
    [InlineData(false,"GET","/v1/me")]
    public async Task OnlyExplicitConnectionRegisters(bool connect, string method, string path)
    {
        var id = Guid.NewGuid();
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal(method, request.Method.Method);
            Assert.Equal(AccountClient.Origin + path, request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer fixture",request.Headers.Authorization?.ToString());
            Assert.Null(request.Content);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                accountId = id, subscription = new {plan="Pro",status="trial",validUntil="2030-01-01T00:00:00Z"}
            }) };
        }));
        var profile = await new AccountClient(http).LoadAsync("fixture",connect,default);
        Assert.Equal(id,profile.AccountId);
        Assert.Equal("trial",profile.Subscription.Status);
    }

    [Fact]
    public async Task FailureDoesNotImplyFreeOrRegisterAgain()
    {
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            return new(HttpStatusCode.ServiceUnavailable);
        }));
        await Assert.ThrowsAsync<HttpRequestException>(() => new AccountClient(http).LoadAsync("fixture",false,default));
    }
}
