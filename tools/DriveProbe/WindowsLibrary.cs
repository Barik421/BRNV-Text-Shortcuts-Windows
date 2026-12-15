using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Brnv.Storage;

internal static class WindowsLibrary
{
    private sealed record Baseline(string Account,string Head);
    private sealed record Response(LibrarySnapshot Data,Baseline State);
    public static async Task<int> RunAsync(string database,string token,CancellationToken ct,bool background=false)
    {
        if (!File.Exists(database)) return 2;
        using var repo = new Repository(database);
        var before = repo.CaptureLibrary();
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var path = database + ".drive-state";
        var state = File.Exists(path) ? JsonSerializer.Deserialize<Baseline>(await File.ReadAllTextAsync(path,ct),options)
            ?? throw new InvalidDataException() : null;
        var decisions = new List<object>();
        Response result;
        while (true)
        {
            var (code,json) = await RunWorker(new {token,local=before,state,decisions},options,ct);
            if (code == 3 && !background && !string.IsNullOrEmpty(json))
            {
                var detail = JsonSerializer.Deserialize<JsonElement>(json);
                var choice = ConflictDialog.Choose(detail,repo.LoadSettings().Language);
                if (choice == null) return 3;
                decisions.Add(choice);
                continue;
            }
            if (code != 0) return code;
            result = JsonSerializer.Deserialize<Response>(json,options) ?? throw new InvalidDataException();
            break;
        }
        if (state == result.State && before.Folders.SequenceEqual(result.Data.Folders) &&
            before.Shortcuts.SequenceEqual(result.Data.Shortcuts)) return background ? 5 : 0;
        var temp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(result.State,options),ct);
        try {
            repo.ApplyLibrary(before,result.Data);
            File.Move(temp,path,true);
        } finally { File.Delete(temp); }
        return 0;
    }

    private static async Task<(int,string)> RunWorker(object request,JsonSerializerOptions options,CancellationToken ct)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe"))
        {UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8};
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"windows-sync.mjs"));
        using var worker = Process.Start(start) ?? throw new InvalidOperationException();
        using var registration = ct.Register(() => { try { worker.Kill(); } catch (InvalidOperationException) {} });
        var output = worker.StandardOutput.ReadToEndAsync(ct);
        await worker.StandardInput.WriteAsync(JsonSerializer.Serialize(request,options));
        worker.StandardInput.Close();
        await worker.WaitForExitAsync(ct);
        return (worker.ExitCode,await output);
    }
}
