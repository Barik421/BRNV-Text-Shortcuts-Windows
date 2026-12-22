using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Brnv.Core;

public sealed record AccountPlan(string Plan, string Status, DateTimeOffset? ValidUntil);
public sealed record AccountProfile(Guid AccountId, AccountPlan Subscription);

public sealed class AccountClient(HttpClient http, string? device = null)
{
    public const string Origin = "https://brnv-accounts.brnv-accounts.workers.dev";

    public async Task<AccountProfile> LoadAsync(string idToken, bool register, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idToken);
        using var request = new HttpRequestMessage(register ? HttpMethod.Post : HttpMethod.Get,
            Origin + (register ? "/v1/account" : "/v1/me"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", idToken);
        if (device != null)
        {
            request.Headers.Add("X-BRNV-Device",device);
            if (register) request.Headers.Add("X-BRNV-Login","1");
        }
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var profile = await response.Content.ReadFromJsonAsync<AccountProfile>(ct);
        if (profile is null || profile.AccountId == Guid.Empty || profile.Subscription is not
            ({ Plan: "Free", Status: "free", ValidUntil: null } or
             { Plan: "Pro" or "Business", Status: "trial" or "active" or "canceled", ValidUntil: not null }))
            throw new InvalidDataException();
        return profile;
    }
}
