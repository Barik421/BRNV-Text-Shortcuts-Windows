using Brnv.Core;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Brnv.Desktop;

internal static class AccountSession
{
    private const string ClientId = "438456051592-rrs57v395f3a1jqb016krpk5msaqb643.apps.googleusercontent.com";
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 65536 };
    private static string SessionPath => Path.Combine(App.DataDirectory, "account.dpapi");
    public static bool Connected => File.Exists(SessionPath);
    public static void Disconnect() => File.Delete(SessionPath);

    public static async Task<ProfileDashboard> LoadAsync(string configPath, bool connect, CancellationToken ct,
        ProfileChange? change = null)
    {
        using var config = JsonDocument.Parse(await File.ReadAllTextAsync(configPath, ct));
        var installed = config.RootElement.GetProperty("installed");
        if (installed.GetProperty("client_id").GetString() != ClientId) throw new InvalidDataException();
        var secret = installed.GetProperty("client_secret").GetString();
        var google = new GoogleTokenClient(Http);
        GoogleTokens tokens;
        if (connect)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var flow = GoogleAuthorization.Start(ClientId, new Uri($"http://127.0.0.1:{port}/"), accountOnly:true);
            Process.Start(new ProcessStartInfo(flow.AuthorizationUrl.AbsoluteUri) { UseShellExecute = true })?.Dispose();
            var code = await ReceiveAsync(listener, flow, ct);
            listener.Stop();
            tokens = await google.ExchangeAsync(ClientId, flow, code, ct, secret);
            if (string.IsNullOrEmpty(tokens.RefreshToken)) throw new InvalidDataException();
        }
        else
        {
            var bytes = ProtectedData.Unprotect(await File.ReadAllBytesAsync(SessionPath, ct), null, DataProtectionScope.CurrentUser);
            try { tokens = await google.RefreshAsync(ClientId, Encoding.UTF8.GetString(bytes), secret, ct); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }

        var idToken = tokens.IdToken ?? throw new InvalidDataException();
        if (connect)
        {
            await new AccountClient(Http).LoadAsync(idToken, true, ct);
            var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(tokens.RefreshToken!), null, DataProtectionScope.CurrentUser);
            ct.ThrowIfCancellationRequested();
            File.WriteAllBytes(SessionPath, encrypted);
        }
        return await new ProfileService(Http).FetchAsync(idToken, change, ct);
    }

    private static async Task<string> ReceiveAsync(TcpListener listener, GoogleAuthorization flow, CancellationToken ct)
    {
        using var socket = await listener.AcceptTcpClientAsync(ct);
        var stream = socket.GetStream();
        var buffer = new byte[16384];
        int length = 0;
        while (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) < 0)
        {
            if (length == buffer.Length) throw new InvalidDataException();
            var count = await stream.ReadAsync(buffer.AsMemory(length), ct);
            if (count == 0) throw new EndOfStreamException();
            length += count;
        }
        var line = Encoding.ASCII.GetString(buffer, 0, length).Split("\r\n", 2)[0].Split(' ');
        if (line.Length != 3 || line[0] != "GET" || !line[1].StartsWith("/?", StringComparison.Ordinal))
            throw new InvalidDataException();
        await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nBRNV Text Shortcuts"u8.ToArray(), ct);
        return flow.VerifyCallback(new Uri(flow.RedirectUri, line[1]));
    }
}
