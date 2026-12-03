using System.Windows;
using System.Windows.Controls;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private TextBlock? backupStatus;
    private ComboBox? backupPicker;
    private Button? restoreAutomatic;
    private bool restoreInProgress;
    private sealed record BackupOption(string Path, string Label);
    private void BuildBackupControls(Panel panel, Settings draft)
    {
        Check(panel, "AutomaticBackups", draft, nameof(draft.AutomaticBackups));
        Label(panel, "AutoBackupNote");
        backupStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 8) };
        panel.Children.Add(backupStatus);
        Label(panel, "AutomaticCopies");
        backupPicker = new ComboBox { DisplayMemberPath = "Label", SelectedValuePath = "Path", MinWidth = 240, HorizontalAlignment = HorizontalAlignment.Left };
        System.Windows.Automation.AutomationProperties.SetName(backupPicker, L["AutomaticCopies"]);
        panel.Children.Add(backupPicker);
        restoreAutomatic = new Button { Content = L["Restore"], HorizontalAlignment = HorizontalAlignment.Left };
        restoreAutomatic.Click += (_, _) => { if (backupPicker.SelectedValue is string path) RestoreBackup(path); };
        panel.Children.Add(restoreAutomatic); RefreshBackupStatus();
    }
    public void RefreshBackupStatus()
    {
        if (backupStatus == null || backupPicker == null || restoreAutomatic == null) return;
        var latest = app.AutomaticCopies.FirstOrDefault();
        backupStatus.Text = (app.BackupFailed ? L["AutoBackupFailed"] : app.BackupRunning ? L["BackupRunning"] :
            !vm.Preferences.AutomaticBackups ? L["DisabledStatus"] : L["AutomaticBackups"]) + "\n" +
            L["LastBackup"] + ": " + (latest == null ? L["NoAutomaticCopies"] : latest.Created.ToLocalTime().ToString("g"));
        var selected = backupPicker.SelectedValue as string;
        backupPicker.ItemsSource = app.AutomaticCopies.Select(c => new BackupOption(c.Path, c.Created.ToLocalTime().ToString("g"))).ToArray();
        backupPicker.SelectedValue = selected;
        if (backupPicker.SelectedIndex < 0 && app.AutomaticCopies.Count > 0) backupPicker.SelectedIndex = 0;
        backupPicker.IsEnabled = app.AutomaticCopies.Count > 0;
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
