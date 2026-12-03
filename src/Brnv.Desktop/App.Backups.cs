using System.Windows.Threading;
using Brnv.Storage;

namespace Brnv.Desktop;

public partial class App
{
    public static string BackupDirectory => Path.Combine(DataDirectory, "backups");
    public static void OpenBackupDirectory()
    {
        Directory.CreateDirectory(BackupDirectory);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(BackupDirectory) { UseShellExecute = true });
    }
    private AutomaticBackupService? backupService;
    private DispatcherTimer? backupTimer;
    private Task<BackupResult>? backupJob;
    private bool restoringBackup;
    private bool backupSuspendedForRestart;
    public IReadOnlyList<BackupEntry> AutomaticCopies { get; private set; } = [];
    public bool BackupFailed { get; private set; }
    public bool BackupRunning => backupJob is { IsCompleted: false };

    private void StartBackups()
    {
        backupService = new(Path.Combine(DataDirectory, "library.db"), BackupDirectory);
        backupTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        backupTimer.Tick += (_, _) => _ = CheckBackupsAsync();
        backupTimer.Start(); _ = CheckBackupsAsync();
    }
    private async Task CheckBackupsAsync()
    {
        if (Exiting || restoringBackup || backupSuspendedForRestart || backupService == null || BackupRunning) return;
        var enabled = settings.AutomaticBackups;
        backupJob = backupService.CheckAsync(enabled, DateTimeOffset.UtcNow);
        window?.RefreshBackupStatus();
        var result = await backupJob;
        AutomaticCopies = result.Copies;
        var notify = result.Failed && !BackupFailed;
        BackupFailed = result.Failed;
        if (Exiting) return;
        window?.RefreshBackupStatus();
        if (notify) Notify("AutoBackupFailed");
        if (enabled != settings.AutomaticBackups) _ = CheckBackupsAsync();
    }
    public async Task RestoreBackupAsync(string path)
    {
        if (restoringBackup || Exiting) return;
        restoringBackup = true;
        try
        {
            // Prevent automatic copy/pruning from racing with the selected restore.
            if (backupJob != null) await backupJob;
            repository!.Restore(path); PauseForRestore(); vm!.Reload();
            backupSuspendedForRestart = true;
            backupTimer?.Stop(); // Restored preferences take effect on restart.
        }
        finally { restoringBackup = false; }
    }
}
