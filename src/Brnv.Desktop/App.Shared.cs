using Brnv.Core;
using System.Windows.Threading;

namespace Brnv.Desktop;

public partial class App
{
    private readonly DispatcherTimer sharedTimer = new() { Interval=TimeSpan.FromSeconds(30) };
    private readonly SemaphoreSlim sharedLock = new(1,1);
    private readonly CancellationTokenSource sharedStop = new();
    internal SharedLibrary? Library { get; private set; }
    internal event Action? LibraryChanged;
    private List<Shortcut> activeShared = [];
    internal bool IsSharedActive(Guid id) => activeShared.Any(s=>s.Id==id);

    private void StartShared()
    {
        sharedTimer.Tick += (_,_) => { RefreshPlan(); if (sharedLock.CurrentCount>0) _=SyncShared(); };
        sharedTimer.Start();
        _=SyncShared();
    }

    internal void ForgetShared()
    {
        Library=null;
        if (Exiting) return;
        engine?.Reset();
        ReloadEngine();
        LibraryChanged?.Invoke();
    }

    internal async Task SyncShared(object? command=null)
    {
        var config=Brnv.Desktop.MainWindow.DriveClient;
        if (Exiting || !AccountSession.Connected || !File.Exists(config))
        {
            if (Library!=null) ForgetShared();
            if (command!=null) throw new InvalidOperationException();
            return;
        }
        await sharedLock.WaitAsync();
        try
        {
            if (Exiting) return;
            var data=await AccountSession.SharedAsync(config,command,sharedStop.Token);
            if (Exiting) return;
            sharedTimer.Interval=AccountSession.Business || data.Folders.Length>0
                ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(5);
            ApplyShared(data);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (command!=null) throw;
            ForgetShared();
        }
        finally { sharedLock.Release(); }
    }

    internal void ApplyShared(SharedLibrary data)
    {
        if (Library?.AccountId==data.AccountId &&
            Library.Folders.Select(f=>(f.Id,f.Revision,f.Role)).SequenceEqual(data.Folders.Select(f=>(f.Id,f.Revision,f.Role)))) return;
        Library=data;
        engine?.Reset();
        ReloadEngine();
        LibraryChanged?.Invoke();
    }
}
