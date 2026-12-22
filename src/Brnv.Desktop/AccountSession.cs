using Brnv.Core;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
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
    private static string? cachedToken;
    private static DateTimeOffset expires;
    private static int generation;
    internal static bool Business { get; private set; }
    private sealed record Receipt(DesktopGrant Grant, DateTimeOffset Verified);
    private static Receipt? receipt;
    private static string ReceiptPath => Path.Combine(App.DataDirectory,"desktop.dpapi");
    private static byte[] Binding() => SHA256.HashData(File.ReadAllBytes(SessionPath));
    internal static event Action? AccessChanged;
    internal static ProductPlan Plan => receipt?.Grant?.Resolve(receipt.Verified,DateTimeOffset.UtcNow) ?? ProductPlan.Free;
    internal static void RestoreAccess()
    {
        if (!Connected || !File.Exists(ReceiptPath)) return;
        try
        {
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(ReceiptPath),Binding(),DataProtectionScope.CurrentUser);
            receipt=JsonSerializer.Deserialize<Receipt>(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        { receipt=null; }
    }

    private static void SetAccess(DesktopGrant? grant)
    {
        receipt=grant == null ? null : new Receipt(grant,DateTimeOffset.UtcNow);
        try
        {
            if (Plan==ProductPlan.Free) File.Delete(ReceiptPath);
            else File.WriteAllBytes(ReceiptPath,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(receipt),
                Binding(),DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException) { }
        AccessChanged?.Invoke();
    }

    // DPAPI randomizes every interactive login. Domain-separate this handle from
    // the local receipt binding. It is never a substitute for Google authentication.
    private static string Device(byte[] encrypted) =>
        Convert.ToHexStringLower(SHA256.HashData([.."brnv-session-v1"u8, ..encrypted]));
    private static string Device() => Device(File.ReadAllBytes(SessionPath));
    internal static event Action? SignedOut;
    private static void End(int expected)
    {
        if (generation!=expected) return;
        Disconnect();
        SignedOut?.Invoke();
    }

    internal static async Task RevokeAsync(string configPath, Guid? accountId, string target, CancellationToken ct)
    {
        var session=generation;
        if (cachedToken==null || expires<=DateTimeOffset.UtcNow)
            await LoadAsync(configPath,false,ct);
        if (generation!=session || cachedToken==null) throw new OperationCanceledException();
        using var request=new HttpRequestMessage(HttpMethod.Post,AccountClient.Origin+"/v1/devices/revoke");
        request.Headers.Authorization=new("Bearer",cachedToken);
        request.Headers.Add("X-BRNV-Device",Device());
        request.Content=JsonContent.Create(new {accountId,target});
        using var response=await Http.SendAsync(request,ct);
        if (response.StatusCode==HttpStatusCode.Gone) { End(session); return; }
        response.EnsureSuccessStatusCode();
        if (target is "current" or "all") End(session);
    }

    public static void Disconnect()
    {
        File.Delete(SessionPath);
        generation++;
        cachedToken=null;
        Business=false;
        SetAccess(null);
    }

    private static readonly HttpClient LibraryHttp = new(new HttpClientHandler
    {
        AllowAutoRedirect=false, UseCookies=false
    }) { Timeout=TimeSpan.FromSeconds(15), MaxResponseContentBufferSize=16*1024*1024 };

    internal static async Task OpenAdminAsync(string configPath, Guid expectedAccount, CancellationToken ct)
    {
        var session=generation;
        if (!Connected) throw new InvalidOperationException();
        var profile=await LoadAsync(configPath,false,ct);
        if (session!=generation || cachedToken==null || profile.AccountId!=expectedAccount || profile.AdminRole==null)
            throw new InvalidOperationException();
        using var request=new HttpRequestMessage(HttpMethod.Post,AccountClient.Origin+"/v1/admin-ticket");
        request.Headers.Authorization=new("Bearer",cachedToken);
        request.Headers.Add("X-BRNV-Device",Device());
        using var response=await Http.SendAsync(request,ct);
        if(response.StatusCode==HttpStatusCode.Gone) End(session);
        response.EnsureSuccessStatusCode();
        var result=await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var code=result.GetProperty("code").GetString();
        if (code?.Length!=72 || code.Any(c=>c!='-' && !char.IsAsciiHexDigit(c)) || session!=generation)
            throw new InvalidDataException();
        ct.ThrowIfCancellationRequested();
        Process.Start(new ProcessStartInfo(AccountClient.Origin+"/admin#"+code) {UseShellExecute=true})?.Dispose();
    }

    public static async Task<SharedLibrary> SharedAsync(string configPath, object? command, CancellationToken ct)
    {
        var session = generation;
        if (cachedToken == null || expires <= DateTimeOffset.UtcNow)
            await LoadAsync(configPath,false,ct);
        async Task<HttpResponseMessage> Send(object? body)
        {
            if (session!=generation || !Connected || cachedToken==null) throw new OperationCanceledException();
            using var request=new HttpRequestMessage(body==null ? HttpMethod.Get : HttpMethod.Post, AccountClient.Origin+"/v1/shared");
            request.Headers.Add("X-BRNV-Shared-Version","2");
            request.Headers.Add("X-BRNV-Device",Device());
            request.Headers.Authorization=new("Bearer",cachedToken);
            if (body!=null) request.Content=JsonContent.Create(body);
            var response=await LibraryHttp.SendAsync(request,ct);
            if (response.StatusCode==HttpStatusCode.Gone) End(session);
            if (response.StatusCode==HttpStatusCode.Unauthorized && session==generation) cachedToken=null;
            if (response.IsSuccessStatusCode) return response;
            response.Dispose();
            throw new HttpRequestException(null,null,response.StatusCode);
        }
        if (command!=null) (await Send(command)).Dispose();
        using var snapshot=await Send(null);
        var data=await snapshot.Content.ReadFromJsonAsync<SharedLibrary>(ct);
        if (generation!=session || data?.Folders==null) throw new InvalidDataException();
        return data;
    }

    public static async Task<ProfileDashboard> LoadAsync(string configPath, bool connect, CancellationToken ct,
        ProfileChange? change = null)
    {
        var session=generation;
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
            var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(tokens.RefreshToken!), null, DataProtectionScope.CurrentUser);
            await new AccountClient(Http,Device(encrypted)).LoadAsync(idToken,true,ct);
            ct.ThrowIfCancellationRequested();
            if(session!=generation) throw new OperationCanceledException();
            File.WriteAllBytes(SessionPath, encrypted);
            generation++;
            SetAccess(null);
        }
        else if (session!=generation) throw new OperationCanceledException();
        cachedToken=idToken;
        expires=tokens.ExpiresAt.AddMinutes(-5);
        var current=generation;
        ProfileDashboard dashboard;
        try { dashboard=await new ProfileService(Http,Localization.SystemRegion,Device()).FetchAsync(idToken, change, ct); }
        catch(HttpRequestException ex) when (ex.StatusCode==HttpStatusCode.Gone) { End(current); throw; }
        if (current!=generation) throw new OperationCanceledException();
        Business=dashboard.Subscription.Plan=="Business" || dashboard.Team.Capacity>0;
        // Older Workers return only the authenticated subscription.
        var sub=dashboard.Subscription;
        SetAccess(dashboard.Desktop ?? (sub.Plan is "Pro" or "Business"
            ? new DesktopGrant(sub.Plan,sub.Status,sub.ValidUntil,new(null,null,null,true)) : null));
        return dashboard;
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
        return await LoginCallback.CompleteAsync(flow,new Uri(flow.RedirectUri,line[1]),stream,ct);
    }
}
