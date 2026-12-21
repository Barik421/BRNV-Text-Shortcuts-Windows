using System.Security.Cryptography;
using System.Text;

namespace Brnv.Core;

// First stage of a desktop OAuth code flow. The UI must open AuthorizationUrl
// in the system browser and listen only on a loopback redirect for this request.
// Tokens are never persisted by this class.
public sealed record GoogleAuthorization(Uri AuthorizationUrl, string CodeVerifier, string State, Uri RedirectUri)
{
    public static GoogleAuthorization Start(string clientId, Uri redirectUri, bool accountOnly = false)
    {
        if (string.IsNullOrWhiteSpace(clientId) || redirectUri.Scheme != Uri.UriSchemeHttp ||
            redirectUri.Host is not ("127.0.0.1" or "localhost") || redirectUri.Port <= 0)
            throw new ArgumentException("InvalidOAuthConfiguration");
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var state = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var query = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri.AbsoluteUri,
            ["response_type"] = "code",
            ["scope"] = accountOnly ? "openid email profile" : "openid https://www.googleapis.com/auth/drive.file",
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["access_type"] = "offline"
        };
        if (accountOnly) query["prompt"] = "select_account consent";
        var uri = new Uri("https://accounts.google.com/o/oauth2/v2/auth?" +
            string.Join("&", query.Select(x => Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value))));
        return new(uri, verifier, state, redirectUri);
    }

    public string VerifyCallback(Uri callback)
    {
        if (callback.GetLeftPart(UriPartial.Path) != RedirectUri.GetLeftPart(UriPartial.Path))
            throw new InvalidOperationException("InvalidOAuthRedirect");
        var values = callback.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('=', 2)).Where(x => x.Length == 2)
            .ToDictionary(x => Uri.UnescapeDataString(x[0]), x => Uri.UnescapeDataString(x[1]), StringComparer.Ordinal);
        if (!values.TryGetValue("state", out var returnedState) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(State), Encoding.UTF8.GetBytes(returnedState)) ||
            values.ContainsKey("error") || !values.TryGetValue("code", out var code) || string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("InvalidOAuthResponse");
        return code;
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
