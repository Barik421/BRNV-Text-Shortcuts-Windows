using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Brnv.Core;

public sealed record TeamMember(int Slot, Guid MemberId, bool Active, string? Email = null);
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
public sealed record PriceList(PersonalRate Pro, TeamRates Business);
public sealed record ProfileDashboard(Guid AccountId, AccountPlan Subscription, OwnedTeam Team,
    PriceList Catalog, bool CanTryPro, bool CanTryBusiness, string? Email = null, Invitations? Invitations = null,
    bool MailReady = false, DesktopGrant? Desktop = null);

public abstract record ProfileChange
{
    private ProfileChange() {}
    public sealed record Trial(bool Business) : ProfileChange;
    public sealed record Seat(int Slot, Guid? Previous, Guid? MemberId) : ProfileChange;
    public sealed record Invite(int Slot, Guid? Previous, string Email) : ProfileChange;
    public sealed record RetryMail(Guid Id) : ProfileChange;
    public sealed record Reply(Guid Id, string Action) : ProfileChange;
}

public sealed class ProfileService(HttpClient http)
{
    public async Task<ProfileDashboard> FetchAsync(string token, ProfileChange? change, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        async Task<HttpResponseMessage> Send(HttpMethod method, string path, HttpContent? body = null)
        {
            using var request = new HttpRequestMessage(method, AccountClient.Origin + path) { Content = body };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await http.SendAsync(request, ct);
        }

        if (change != null)
        {
            var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            using var result = change switch
            {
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
