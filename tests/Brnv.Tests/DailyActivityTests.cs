using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class DailyActivityTests
{
    sealed class Handler : HttpMessageHandler
    {
        public List<string> Bodies = [];
        public bool Wait;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
        {
            Assert.Null(req.Headers.Authorization);
            Bodies.Add(await req.Content!.ReadAsStringAsync(token));
            if (Wait) await Task.Delay(Timeout.Infinite,token);
            return new();
        }
    }

    [Fact]
    public async Task OptInOnlyOnceAndWithdrawalCancels()
    {
        var handler=new Handler { Wait=true };
        using var client=new HttpClient(handler);
        var reporter=new DailyActivity(client);
        var id=Guid.NewGuid().ToString("N");
        Assert.False(await reporter.ExpandedAsync());
        reporter.Configure(true,id,default);
        var sending=reporter.ExpandedAsync();
        Assert.False(await reporter.ExpandedAsync());
        reporter.Stop();
        Assert.False(await sending);
        Assert.False(await reporter.ExpandedAsync());
        Assert.Equal("{\"platform\":\"windows\",\"installation\":\""+id+"\"}",Assert.Single(handler.Bodies));
        handler.Wait=false;
        reporter.Configure(true,id,default);
        Assert.True(await reporter.ExpandedAsync());
        Assert.False(await reporter.ExpandedAsync());
        var next=new DailyActivity(client);
        next.Configure(true,id,reporter.SentDay);
        Assert.False(await next.ExpandedAsync());
        Assert.Equal(2,handler.Bodies.Count);
    }
}
