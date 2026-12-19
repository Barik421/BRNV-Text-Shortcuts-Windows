using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Brnv.Core;
using Brnv.Desktop;
using Brnv.Storage;
using System.Security.Cryptography;

const string clientId = "438456051592-rrs57v395f3a1jqb016krpk5msaqb643.apps.googleusercontent.com";
const string marker = "BRNV synthetic sync probe v1";
bool selfTest = args is ["--self-test"];
bool verifyChrome = args is ["--verify-chrome", _, _];
bool librarySync = args is ["--sync" or "--enable-auto" or "--auto" or "--profile", _, _];
if (!selfTest && !verifyChrome && !librarySync && args.Length > 1) return 2;
if (verifyChrome && !System.Text.RegularExpressions.Regex.IsMatch(args[1], @"\A[A-Za-z0-9_-]{1,200}\z")) return 2;
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
var ct = timeout.Token;
var stage = "opening local callback";
try
{
    string? desktopSecret = null;
    if (!selfTest && args.Length >= 1)
    {
        stage = "loading desktop client configuration";
        using var config = JsonDocument.Parse(await File.ReadAllTextAsync(args[^1], ct));
        var installed = config.RootElement.GetProperty("installed");
        if (installed.GetProperty("client_id").GetString() != clientId) return 2;
        desktopSecret = installed.GetProperty("client_secret").GetString();
    }
    using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
    var auth = new GoogleTokenClient(http);
    if (librarySync && args[0] is "--auto" or "--profile")
    {
        var encrypted = await File.ReadAllBytesAsync(args[1]+".drive-auth",ct);
        var refresh = ProtectedData.Unprotect(encrypted,null,DataProtectionScope.CurrentUser);
        var renewed = await auth.RefreshAsync(clientId,Encoding.UTF8.GetString(refresh),desktopSecret,ct);
        if (args[0] == "--profile")
        {
            if (!Console.IsOutputRedirected) return 2;
            using var state = JsonDocument.Parse(await File.ReadAllTextAsync(args[1]+".drive-state",ct));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",renewed.AccessToken);
            using var about = JsonDocument.Parse(await http.GetStringAsync(
                "https://www.googleapis.com/drive/v3/about?fields=user(permissionId,displayName,emailAddress)",ct));
            var user = about.RootElement.GetProperty("user");
            var permissionId = user.GetProperty("permissionId").GetString();
            if (string.IsNullOrEmpty(permissionId) || permissionId != state.RootElement.GetProperty("account").GetString()) return 4;
            var fields = new[]{"displayName","emailAddress"}.Where(key => user.TryGetProperty(key,out _))
                .Select(key => user.GetProperty(key).GetString()).Where(x => !string.IsNullOrWhiteSpace(x));
            var label = string.Join(Environment.NewLine,fields);
            if (label.Length == 0) return 2;
            Console.Write(Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(label),null,DataProtectionScope.CurrentUser)));
            return 0;
        }
        return await WindowsLibrary.RunAsync(args[1],renewed.AccessToken,ct,true);
    }
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    var flow = GoogleAuthorization.Start(clientId, new Uri($"http://127.0.0.1:{port}/"));
    stage = "browser authorization";
    Task<HttpResponseMessage>? simulated = null;
    if (selfTest)
        simulated = http.GetAsync(new Uri(flow.RedirectUri, $"?state={flow.State}&code=test"), ct);
    else
        Process.Start(new ProcessStartInfo(flow.AuthorizationUrl.AbsoluteUri + (args.FirstOrDefault()=="--enable-auto" ? "&prompt=consent" : "")) { UseShellExecute = true })?.Dispose();

    string code;
    using (var socket = await listener.AcceptTcpClientAsync(ct))
    {
        var stream = socket.GetStream();
        var buffer = new byte[16384];
        var length = 0;
        while (!Encoding.ASCII.GetString(buffer, 0, length).Contains("\r\n\r\n", StringComparison.Ordinal))
        {
            if (length == buffer.Length) throw new InvalidDataException();
            var count = await stream.ReadAsync(buffer.AsMemory(length), ct);
            if (count == 0) throw new EndOfStreamException();
            length += count;
        }
        var line = Encoding.ASCII.GetString(buffer, 0, length).Split("\r\n", 2)[0].Split(' ');
        if (line.Length != 3 || line[0] != "GET" || !line[1].StartsWith("/?", StringComparison.Ordinal))
            throw new InvalidDataException();
        code = flow.VerifyCallback(new Uri(flow.RedirectUri, line[1]));
        await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nReturn to BRNV."u8.ToArray(), ct);
    }
    listener.Stop();
    if (simulated != null)
    {
        using var result = await simulated;
        result.EnsureSuccessStatusCode();
        return code == "test" ? 0 : 1;
    }
    stage = "Google token exchange";
    var tokens = await new GoogleTokenClient(http).ExchangeAsync(clientId, flow, code, ct, desktopSecret);
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
    if (librarySync)
    {
        if (args[0]=="--enable-auto" && string.IsNullOrEmpty(tokens.RefreshToken)) return 1;
        var result = await WindowsLibrary.RunAsync(args[1],tokens.AccessToken,ct);
        if (result == 0 && args[0]=="--enable-auto")
        {
            var path=args[1]+".drive-auth";
            var blob=ProtectedData.Protect(Encoding.UTF8.GetBytes(tokens.RefreshToken!),null,DataProtectionScope.CurrentUser);
            await File.WriteAllBytesAsync(path+".tmp",blob,ct);
            File.Move(path+".tmp",path,true);
        }
        return result;
    }
    if (verifyChrome)
    {
        stage = "checking Chrome marker";
        var uri = "https://www.googleapis.com/drive/v3/files/" + args[1] + "?alt=media";
        while (true)
        {
            var observed = await http.GetStringAsync(uri, ct);
            if (observed == "BRNV synthetic sync probe v2 from Chrome") break;
            if (observed != marker) throw new InvalidDataException();
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
        }
        Console.WriteLine("Windows verified the Chrome marker on the existing Drive file.");
        return 0;
    }
    stage = "creating synthetic Drive file";
    using var body = new MultipartContent("related")
    {
        new StringContent("{\"name\":\"BRNV sync probe.txt\",\"mimeType\":\"text/plain\"}", Encoding.UTF8, "application/json"),
        new StringContent(marker, Encoding.UTF8, "text/plain")
    };
    using var created = await http.PostAsync("https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id", body, ct);
    created.EnsureSuccessStatusCode();
    using var metadata = JsonDocument.Parse(await created.Content.ReadAsStringAsync(ct));
    var id = metadata.RootElement.GetProperty("id").GetString();
    ArgumentException.ThrowIfNullOrEmpty(id);
    stage = "reading synthetic Drive file";
    var content = await http.GetStringAsync("https://www.googleapis.com/drive/v3/files/" + Uri.EscapeDataString(id) + "?alt=media", ct);
    if (content != marker) throw new InvalidDataException();
    Console.WriteLine($"Windows read-back passed. Synthetic Drive file ID: {id}");
    return 0;
}
catch (Exception ex) when (ex is not OutOfMemoryException)
{
    Console.Error.WriteLine($"Probe failed during {stage}.");
    return 1;
}
