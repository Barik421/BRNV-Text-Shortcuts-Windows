using System.Windows;
using System.Windows.Controls;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private TextBlock? backupStatus;
    private Button? restoreAutomatic;
    private bool restoreInProgress;
    private void BuildBackupControls(Panel panel, Settings draft)
    {
        Check(panel, "Enabled", draft, nameof(draft.AutomaticBackups));
        Label(panel, "AutoBackupNote");
        backupStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 8) };
        panel.Children.Add(backupStatus);
        restoreAutomatic = new Button { Content = L["Restore"], HorizontalAlignment = HorizontalAlignment.Left };
        restoreAutomatic.Click += (_, _) => { if (app.AutomaticCopies.FirstOrDefault() is { } copy) RestoreBackup(copy.Path); };
        var actions = new WrapPanel(); panel.Children.Add(actions);
        actions.Children.Add(restoreAutomatic);
        Button(actions, "OpenBackupFolder", () => Run(App.OpenBackupDirectory));
        RefreshBackupStatus();
    }
    public void RefreshBackupStatus()
    {
        if (backupStatus == null || restoreAutomatic == null) return;
        var latest = app.AutomaticCopies.FirstOrDefault();
        backupStatus.Text = app.BackupFailed ? L["AutoBackupFailed"] : app.BackupRunning ? L["BackupRunning"] :
            latest == null ? L["NoAutomaticCopies"] : L["LastBackup"] + ": " + latest.Created.ToLocalTime().ToString("g");
        restoreAutomatic.IsEnabled = app.AutomaticCopies.Count > 0;
    }
    private async void RestoreBackup(string path)
    {
        if (restoreInProgress) return;
        if (!Confirm("ConfirmRestore")) return;
        restoreInProgress = true;
        try { await app.RestoreBackupAsync(path); MessageBox.Show(this, L["Restart"], Title); }
        catch (Exception ex) { MessageBox.Show(this, ErrorText(ex), Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { restoreInProgress = false; }
    }
}
