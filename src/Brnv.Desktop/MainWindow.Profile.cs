using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void OpenProfile(object sender, RoutedEventArgs e) => ShowPage("Account");

    private void BuildProfile()
    {
        var dashboard = new StackPanel { Margin = new Thickness(0,0,0,20) };
        Page.Children.Add(dashboard);
        BuildDashboard(dashboard);
        var account = SettingsCard("DriveTitle", "Shield");
        var configured = File.Exists(DriveClient) && File.Exists(DriveHelper);
        var connected = File.Exists(AuthPath);
        var identity = SettingsHint(account, configured ? connected ? "ProfileLoading" : "LocalOnly" : "ProfileUnavailable");
        if (connected && configured) _ = LoadProfileAsync(identity);
        if (configured || connected)
        {
            var action = new Button {
                Content = new TextBlock { Text = L[connected ? "DisconnectDrive" : "ConnectDrive"], TextWrapping = TextWrapping.Wrap },
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,12,0,0)
            };
            account.Children.Add(action);
            action.Click += async (_,_) =>
            {
                if (syncingLibrary) return;
                action.IsEnabled = false;
                try
                {
                    if (connected)
                    {
                        File.Delete(AuthPath);
                        lastDriveSuccess = null;
                        autoStatus = null;
                    }
                    else await RunDriveAsync("--enable-auto",true);
                    if (!app.Exiting && vm.Section == "Account") ShowPage("Account");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    identity.Text = L["ProfileUnavailable"];
                }
                finally { action.IsEnabled = true; }
            };
        }
        if (connected)
        {
            driveStatus = SettingsHint(account,"DriveAuto");
            driveStatus.Text = autoStatus == null ? L["DriveAuto"] : DriveStatusText;
        }
    }

    private async Task LoadProfileAsync(TextBlock label)
    {
        try
        {
            var start = new ProcessStartInfo(DriveHelper) { UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true };
            start.ArgumentList.Add("--profile");
            start.ArgumentList.Add(Path.Combine(App.DataDirectory,"library.db"));
            start.ArgumentList.Add(DriveClient!);
            using var process = Process.Start(start) ?? throw new InvalidOperationException();
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            label.Text = process.ExitCode switch
            {
                0 => Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(output),null,DataProtectionScope.CurrentUser)),
                4 => L["DriveAccount"],
                _ => L["ProfileUnavailable"]
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { label.Text = L["ProfileUnavailable"]; }
    }
}
