using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Brnv.Core;

public sealed record TeamMember(int Slot, Guid MemberId, bool Active, string? Email = null, string? DisplayName = null)
{
    public string Label(string? fallbackEmail = null)
    {
        var email = Email ?? fallbackEmail;
        return DisplayName is null ? email ?? MemberId.ToString() : $"{DisplayName} · {email ?? MemberId.ToString()[..8]}";
    }
}
public sealed record TeamInvitation(Guid Id, string Email, long Expires, int Slot = 0, string MailStatus = "pending");
public sealed record Invitations(TeamInvitation[] Sent, TeamInvitation[] Inbox);
public sealed record OwnedTeam(int Capacity, DateTimeOffset? ValidUntil, TeamMember[] Members)
{
    public int FirstVacancy(IEnumerable<TeamInvitation>? pending = null)
    {
        var occupied = Members.Select(m => m.Slot).ToHashSet();
        if (pending != null) occupied.UnionWith(pending.Select(i=>i.Slot));
        return Enumerable.Range(1, Capacity).FirstOrDefault(n => !occupied.Contains(n));
    }
}
public sealed record PersonalRate(int Monthly, int Yearly, int TrialDays);
public sealed record SeatRate(int From, int Monthly, int Yearly);
public sealed record TeamRates(int MinimumSeats, int TrialDays, int TrialSeats, SeatRate[] Tiers)
{
    public decimal Total(int seats, bool yearly)
    {
        if (seats < MinimumSeats || Tiers.Length == 0 || Tiers[0].From != 1)
            throw new ArgumentOutOfRangeException(nameof(seats));
        decimal cents = 0;
        for (int i = 0; i < Tiers.Length && Tiers[i].From <= seats; i++)
        {
            var tier = Tiers[i];
            int last = i + 1 == Tiers.Length ? seats : Math.Min(seats, Tiers[i+1].From - 1);
            cents += (last - tier.From + 1m) * (yearly ? tier.Yearly : tier.Monthly);
        }
        return cents / 100;
    }
}
public sealed record PriceList(PersonalRate Pro, TeamRates Business, string Currency = "USD")
{
    public string Format(decimal amount) => Currency switch
    {
        "USD" => $"$ {amount:N2}",
        "EUR" => $"{amount:N2} €",
        "UAH" => $"{amount:#,0.##} ₴",
        _ => $"{amount:N2} {Currency}"
    };
}
public sealed record PlanPreview(int Revision, string? Plan, string? Period, int Seats, DateTimeOffset ExpiresAt);
public sealed record DeviceSession(Guid Id, string Platform, long Started, long Seen, bool Current);

public sealed record ProfileDashboard(Guid AccountId, AccountPlan Subscription, OwnedTeam Team,
    PriceList Catalog, bool CanTryPro, bool CanTryBusiness, string? Email = null, Invitations? Invitations = null,
    bool MailReady = false, DesktopGrant? Desktop = null, string? DisplayName = null,
    string? Avatar = null, string? GooglePicture = null, PlanPreview? Preview = null, string? AdminRole = null, DeviceSession[]? Devices = null)
{
    public int LastReservedSeat => Team.Members.Select(m=>m.Slot)
        .Concat(Invitations?.Sent.Select(i=>i.Slot) ?? []).DefaultIfEmpty().Max();

    public ProfileChange.Switch? PrepareSwitch(string plan, int seats, bool yearly)
    {
        if (Preview is not {} p || plan is not ("Free" or "Pro" or "Business")) return null;
        bool team = plan=="Business";
        if ((team && seats<Catalog.Business.MinimumSeats) || (team ? seats : 0)<LastReservedSeat) return null;
        var period = yearly && plan!="Free" ? "yearly" : "monthly";
        if (plan==(p.Plan ?? Subscription.Plan) && (plan=="Free" ||
            (p.Period==period && (!team || p.Seats==seats)))) return null;
        var cents = plan switch {
            "Business" => checked((long)(Catalog.Business.Total(seats,yearly)*100)),
            "Pro" => yearly ? Catalog.Pro.Yearly : Catalog.Pro.Monthly,
            _ => 0L
        };
        return new(AccountId,p.Revision,plan,period,team ? seats : 1,Catalog.Currency,cents);
    }
}

public abstract record ProfileChange
{
    private ProfileChange() {}
    public sealed record Switch(Guid AccountId, int Revision, string Plan, string Period,
        int Seats, string Currency, long TotalCents) : ProfileChange;
    public sealed record Photo(Guid AccountId, string? Avatar) : ProfileChange;
    public sealed record Rename(Guid AccountId, string DisplayName) : ProfileChange;
    public sealed record Trial(bool Business) : ProfileChange;
    public sealed record Seat(int Slot, Guid? Previous, Guid? MemberId) : ProfileChange;
    public sealed record Invite(int Slot, Guid? Previous, string Email) : ProfileChange;
    public sealed record RetryMail(Guid Id) : ProfileChange;
    public sealed record Reply(Guid Id, string Action) : ProfileChange;
}

public sealed class ProfileService(HttpClient http, string? market = null, string? device = null)
{
    public async Task<ProfileDashboard> FetchAsync(string token, ProfileChange? change, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        async Task<HttpResponseMessage> Send(HttpMethod method, string path, HttpContent? body = null)
        {
            using var request = new HttpRequestMessage(method, AccountClient.Origin + path) { Content = body };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (device != null) request.Headers.Add("X-BRNV-Device",device);
            if ((path == "/v1/profile" || path == "/v1/profile/plan") && market?.Length==2)
                request.Headers.Add("X-BRNV-Market", market);
            return await http.SendAsync(request, ct);
        }

        if (change != null)
        {
            var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            using var result = change switch
            {
                ProfileChange.Switch choice => await Send(HttpMethod.Put, "/v1/profile/plan",JsonContent.Create(choice)),
                ProfileChange.Photo photo => await Send(HttpMethod.Put, "/v1/profile/avatar",
                    JsonContent.Create(new {photo.AccountId,photo.Avatar},options:new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
                    { Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })),
                ProfileChange.Rename name => await Send(HttpMethod.Put, "/v1/profile/name",
                    JsonContent.Create(new {name.AccountId,name.DisplayName})),
                ProfileChange.Trial trial => await Send(HttpMethod.Post, trial.Business ? "/v1/trials/Business" : "/v1/trials/Pro"),
                ProfileChange.Seat seat => await Send(HttpMethod.Put, "/v1/team/seat",
                    JsonContent.Create(new {seat.Slot,seat.Previous,seat.MemberId})),
                ProfileChange.Invite invite => await Send(HttpMethod.Post, "/v1/team/invite",
                    JsonContent.Create(new {invite.Slot,invite.Previous,invite.Email,language})),
                ProfileChange.RetryMail retry => await Send(HttpMethod.Post, "/v1/team/retry",
                    JsonContent.Create(new {retry.Id,language})),
                ProfileChange.Reply reply => await Send(HttpMethod.Post, "/v1/team/respond",
                    JsonContent.Create(new {reply.Id,reply.Action})),
                _ => throw new ArgumentOutOfRangeException(nameof(change))
            };
            result.EnsureSuccessStatusCode();
        }
        using var response = await Send(HttpMethod.Get, "/v1/profile");
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadFromJsonAsync<ProfileDashboard>(ct);
        if (data is not { Subscription.Plan: "Free" or "Pro" or "Business", Team.Members: not null,
            Team.Capacity: >= 0, Catalog.Pro: not null, Catalog.Business.Tiers.Length: > 0 } ||
            data.AccountId == Guid.Empty) throw new InvalidDataException();
        return data;
    }
}
