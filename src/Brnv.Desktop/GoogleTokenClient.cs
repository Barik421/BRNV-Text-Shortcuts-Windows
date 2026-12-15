using System.Net.Http;
using System.Text.Json;
using Brnv.Core;

namespace Brnv.Desktop;

// Used only after a verified loopback callback. This class never persists tokens.
public sealed class GoogleTokenClient(HttpClient http)
{
    private static readonly Uri Endpoint = new("https://oauth2.googleapis.com/token");

    public async Task<GoogleTokens> ExchangeAsync(string clientId, GoogleAuthorization flow,
        string code, CancellationToken cancellationToken, string? desktopClientSecret = null)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("InvalidOAuthResponse");
        var fields = new Dictionary<string, string>
            {
                ["client_id"] = clientId,
                ["code"] = code,
                ["code_verifier"] = flow.CodeVerifier,
                ["redirect_uri"] = flow.RedirectUri.AbsoluteUri,
                ["grant_type"] = "authorization_code"
            };
        if (!string.IsNullOrEmpty(desktopClientSecret)) fields.Add("client_secret", desktopClientSecret);
        return await RequestAsync(fields,cancellationToken);
    }

    public Task<GoogleTokens> RefreshAsync(string clientId,string refresh,string? secret,CancellationToken ct)
    {
        var fields = new Dictionary<string,string>{{"client_id",clientId},{"refresh_token",refresh},{"grant_type","refresh_token"}};
        if (!string.IsNullOrEmpty(secret)) fields.Add("client_secret",secret);
        return RequestAsync(fields,ct);
    }

    private async Task<GoogleTokens> RequestAsync(Dictionary<string,string> fields,CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = new FormUrlEncodedContent(fields) };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("GoogleOAuthFailed");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = json.RootElement;
        if (!root.TryGetProperty("access_token", out var access) || string.IsNullOrWhiteSpace(access.GetString()) ||
            !root.TryGetProperty("expires_in", out var expiry) || !expiry.TryGetInt32(out var seconds) || seconds <= 0)
            throw new InvalidOperationException("GoogleOAuthFailed");
        return new GoogleTokens(access.GetString()!,
            root.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : null,
            root.TryGetProperty("id_token", out var id) ? id.GetString() : null,
            DateTimeOffset.UtcNow.AddSeconds(seconds));
    }
}

public sealed record GoogleTokens(string AccessToken, string? RefreshToken, string? IdToken, DateTimeOffset ExpiresAt);
