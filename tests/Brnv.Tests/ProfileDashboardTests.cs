using Brnv.Core;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Brnv.Tests;

public sealed class ProfileDashboardTests
{
    private static readonly TeamRates Rates = new(5,30,5,[new(1,549,4999),new(20,499,4499),new(50,449,3999),new(100,399,3499)]);

    [Fact]
    public void QuotesAndVacancies()
    {
        var local = new PriceList(new(9900,99000,14),Rates,"UAH");
        Assert.Equal("99 ₴",local.Format(99));
        Assert.StartsWith("$ ",(local with {Currency="USD"}).Format(99));
        Assert.EndsWith(" €",(local with {Currency="EUR"}).Format(99));
        Assert.Equal(109.30m,Rates.Total(20,false));
        Assert.Equal(2339.50m,Rates.Total(50,true));
        Assert.Throws<ArgumentOutOfRangeException>(()=>Rates.Total(4,true));
        Assert.Equal(2,new OwnedTeam(3,null,[new(3,Guid.NewGuid(),true),new(1,Guid.NewGuid(),true)]).FirstVacancy());
        Assert.Equal(0,new OwnedTeam(0,null,[]).FirstVacancy());
    }

    [Fact]
    public void ChangesRequirePreviewAndRespectReservedSlots()
    {
        var profile=new ProfileDashboard(Guid.NewGuid(),new("Pro","trial",null),
            new(20,null,[new(8,Guid.NewGuid(),true)]),new(new(399,3499,14),Rates),false,false);
        Assert.Null(profile.PrepareSwitch("Business",20,false));
        profile=profile with {Preview=new(3,"Business","yearly",20,DateTimeOffset.UtcNow.AddDays(1)),
            Invitations=new([new(Guid.NewGuid(),"test@example.org",123,12)],[])};
        Assert.Null(profile.PrepareSwitch("Business",20,true));
        Assert.Null(profile.PrepareSwitch("Business",11,false));
        Assert.Null(profile.PrepareSwitch("Pro",1,false));
        Assert.Equal(10930L,profile.PrepareSwitch("Business",20,false)!.TotalCents);
        Assert.Null((profile with { Invitations=null }).PrepareSwitch("Business",7,false));
    }

    private sealed class Handler : HttpMessageHandler
    {
        public readonly List<string> Calls=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Assert.Equal("Bearer test", request.Headers.Authorization?.ToString());
            Calls.Add(request.Method+" "+request.RequestUri!.AbsolutePath);
            if(request.Method==HttpMethod.Put)
            {
                var body=await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
                Assert.Equal(2,body.GetProperty("slot").GetInt32());
                Assert.Equal(JsonValueKind.Null,body.GetProperty("previous").ValueKind);
            }
            return new(HttpStatusCode.OK) { Content=JsonContent.Create(new ProfileDashboard(Guid.NewGuid(),
                new("Free","free",null),new(5,null,[]),new(new(399,3499,14),Rates),true,false)) };
        }
    }

    [Fact]
    public async Task InvitesUsePostAndReserveOnlyTheirSlots()
    {
        var id=Guid.NewGuid();
        var team=new OwnedTeam(3,null,[]);
        Assert.Equal(2,team.FirstVacancy([new(id,"employee@example.org",123,1)]));
        var handler=new Handler();
        using var http=new HttpClient(handler);
        var api=new ProfileService(http);
        await api.FetchAsync("test",new ProfileChange.Invite(1,null,"employee@example.org"),default);
        await api.FetchAsync("test",new ProfileChange.Reply(id,"accept"),default);
        Assert.Equal(["POST /v1/team/invite","GET /v1/profile","POST /v1/team/respond","GET /v1/profile"],handler.Calls);
    }

    [Fact]
    public async Task OnlyExplicitChangesWriteAndRefresh()
    {
        var handler=new Handler();
        using var http=new HttpClient(handler);
        var api=new ProfileService(http);
        await api.FetchAsync("test",null,default);
        await api.FetchAsync("test",new ProfileChange.Trial(false),default);
        await api.FetchAsync("test",new ProfileChange.Seat(2,null,Guid.NewGuid()),default);
        Assert.Equal(["GET /v1/profile","POST /v1/trials/Pro","GET /v1/profile","PUT /v1/team/seat","GET /v1/profile"],handler.Calls);
    }
}
