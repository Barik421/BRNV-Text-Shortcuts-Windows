using System.IO.Pipes;

namespace Brnv.Desktop;

// Local, current-user-only protocol: process ID + one activation byte.
// No paths, shortcut content or command-line arguments are transferred.
public sealed class InstanceActivation : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly Task listener;
    public InstanceActivation(string name, Action activate)
    {
        listener = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await pipe.WaitForConnectionAsync(stop.Token);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(2));
                    await pipe.WriteAsync(BitConverter.GetBytes(Environment.ProcessId), timeout.Token);
                    var request = new byte[1];
                    await pipe.ReadExactlyAsync(request, timeout.Token);
                    if (request[0] == 1 && !stop.IsCancellationRequested) activate();
                    await pipe.WriteAsync(new byte[] { 1 }, timeout.Token);
                }
                catch (OperationCanceledException) { }
                catch (IOException) { if (!stop.IsCancellationRequested) await Task.Delay(50); }
            }
        });
    }
    public static async Task<bool> RequestAsync(string name, Action<int>? allowForeground = null)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(timeout.Token);
            var process = new byte[sizeof(int)]; await pipe.ReadExactlyAsync(process, timeout.Token);
            allowForeground?.Invoke(BitConverter.ToInt32(process));
            await pipe.WriteAsync(new byte[] { 1 }, timeout.Token);
            var reply = new byte[1]; await pipe.ReadExactlyAsync(reply, timeout.Token);
            return reply[0] == 1;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or UnauthorizedAccessException) { return false; }
    }
    public void Dispose() => stop.Cancel();
    public Task Completion => listener;
}
