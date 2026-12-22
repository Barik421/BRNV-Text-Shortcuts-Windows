using System.Net.Http.Json;

namespace Brnv.Core;

// Owned by the application dispatcher. The only input event is a successful expansion.
// No shortcut identifier, text or account token is accepted by this service.
public sealed class DailyActivity(HttpClient client, TimeProvider? clock=null)
{
    private CancellationTokenSource? consent;
    private Guid installation;
    private DateTimeOffset retryAfter;
    private bool pending;
    public DateOnly SentDay { get; private set; }

    public void Configure(bool enabled, string id, DateOnly sentDay)
    {
        if (enabled && Guid.TryParseExact(id,"N",out var parsed) && parsed!=Guid.Empty)
        {
            if (consent!=null && installation==parsed) return;
            Stop();
            installation=parsed;
            consent=new();
            SentDay=sentDay;
        }
        else Stop();
    }

    public void Stop()
    {
        var old=consent;
        consent=null;
        old?.Cancel();
        old?.Dispose();
        installation=Guid.Empty;
        retryAfter=default;
        pending=false;
    }

    public async Task<bool> ExpandedAsync()
    {
        var current=consent;
        if (current==null || pending) return false;
        var now=(clock??TimeProvider.System).GetUtcNow();
        var day=DateOnly.FromDateTime(now.UtcDateTime);
        if (day<=SentDay || now<retryAfter) return false;
        pending=true;
        retryAfter=now.AddMinutes(15);
        try
        {
            using var response=await client.PostAsJsonAsync(AccountClient.Origin+"/v1/activity",
                new { platform="windows", installation=installation.ToString("N") },current.Token);
            if (!response.IsSuccessStatusCode || consent!=current) return false;
            SentDay=day;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
        finally { if (current==consent) pending=false; }
    }
}