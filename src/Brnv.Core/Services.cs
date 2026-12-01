namespace Brnv.Core;

public interface IAuthenticationService { bool Available { get; } }
public sealed class UnavailableAuthentication : IAuthenticationService { public bool Available => false; }
public interface ISyncService { bool Available { get; } Task SyncAsync(CancellationToken cancellationToken); }
public sealed class UnavailableSync : ISyncService
{
    public bool Available => false;
    public Task SyncAsync(CancellationToken cancellationToken) => Task.FromException(new NotSupportedException("CloudUnavailable"));
}
public interface IFeatureAccessService { bool Allows(string feature); }
public sealed class FreeFeatureAccess : IFeatureAccessService { public bool Allows(string feature) => true; }
public interface IAnalyticsService { void SetConsent(bool consent); void Track(string name, IReadOnlyDictionary<string, object> properties); }
public sealed class PrivateAnalytics : IAnalyticsService
{
    private bool consent;
    public static readonly string[] Events = ["app_first_launch", "app_active_daily", "shortcut_created", "shortcut_deleted", "expansion_daily_summary", "import_completed", "export_completed", "sync_enabled", "sync_completed", "sync_failed", "application_error"];
    public void SetConsent(bool value) => consent = value;
    public static Dictionary<string, object> Sanitize(IReadOnlyDictionary<string, object> properties) => properties
        .Where(x => (x.Key is "count" or "duration_ms") && x.Value is int or long)
        .ToDictionary(x => x.Key, x => x.Value);
    public void Track(string name, IReadOnlyDictionary<string, object> properties)
    {
        _ = Prepare(name, properties); // No transport or queue in Phase 1. No content can leave this process.
    }
    public IReadOnlyDictionary<string, object>? Prepare(string name, IReadOnlyDictionary<string, object> properties) => consent && Events.Contains(name) ? Sanitize(properties) : null;
}
public sealed record AnalyticsOptions(string? EuEndpoint = null, string? PublicProjectToken = null)
{
    // Configuration alone must never enable transmission. A future provider also requires consent.
    public bool Configured => Uri.TryCreate(EuEndpoint, UriKind.Absolute, out var uri) && uri.Scheme == "https" && !string.IsNullOrWhiteSpace(PublicProjectToken);
}
