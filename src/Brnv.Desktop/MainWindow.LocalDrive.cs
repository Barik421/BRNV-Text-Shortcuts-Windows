using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    internal static string? DriveClient => Environment.GetEnvironmentVariable("BRNV_TEST_GOOGLE_CLIENT");
    private static string DriveHelper => Path.Combine(AppContext.BaseDirectory,"DriveProbe","DriveProbe.exe");
    private bool syncingLibrary;
    private string? autoStatus;
    private DateTime? lastDriveSuccess;
    private string DriveStatusText => string.Join(" · ", new[]{autoStatus==null ? null : L[autoStatus],lastDriveSuccess?.ToString("g")}.Where(s=>s!=null));
    private TextBlock? driveStatus;
    private void AddLocalDriveSync()
    {
        var client = DriveClient;
        var helper = DriveHelper;
        if (!File.Exists(client) || !File.Exists(helper)) return;
        var panel = SettingsCard("DriveTitle","Globe");
        var actions = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
        var help = HelpButton("DriveHelp");
        DockPanel.SetDock(help, Dock.Right);
        actions.Children.Add(help);
        var button = new Button
        {
            Content = new TextBlock { Text = L["DriveLibrary"], TextWrapping = TextWrapping.Wrap },
            Margin = new Thickness(0)
        };
        actions.Children.Add(button);
        panel.Children.Add(actions);

        var auto = new CheckBox
        {
            Content = new TextBlock { Text = L["DriveAuto"], TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold },
            Margin = new Thickness(0), IsChecked = File.Exists(AuthPath)
        };
        var strip = new Border
        {
            Child = auto, CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 12, 0, 6)
        };
        strip.SetResourceReference(Border.BackgroundProperty, "MutedBrush");
        panel.Children.Add(strip);
        driveStatus = SettingsHint(panel, "DriveDone");
        driveStatus.Text = DriveStatusText;
        driveStatus.Visibility = autoStatus == null ? Visibility.Collapsed : Visibility.Visible;
        button.Click += async (_,_) => await RunDriveAsync("--sync",true);
        auto.Click += async (_,_) =>
        {
            if (syncingLibrary) { auto.IsChecked=File.Exists(AuthPath); return; }
            if (auto.IsChecked == true) await RunDriveAsync("--enable-auto",true);
            else File.Delete(AuthPath);
            auto.IsChecked=File.Exists(AuthPath);
        };
        // The guard in RunDriveAsync also covers navigation during a sync.
        button.IsEnabled = auto.IsEnabled = true;
    }
    private static string AuthPath => Path.Combine(App.DataDirectory,"library.db.drive-auth");
    private readonly System.Windows.Threading.DispatcherTimer driveTimer = new() { Interval=TimeSpan.FromMinutes(1) };
    private void StartDriveTimer()
    {
        driveTimer.Tick += async (_,_) => {
            if (File.Exists(AuthPath) && vm.Section != "Editor") await RunDriveAsync("--auto",false);
        };
        driveTimer.Start();
        Closed += (_,_) => driveTimer.Stop();
    }
    private async Task RunDriveAsync(string mode,bool notify)
    {
        var client = DriveClient;
        var helper = DriveHelper;
        if (syncingLibrary || app.Exiting || !File.Exists(client) || !File.Exists(helper)) return;
        syncingLibrary=true;
        var message="DriveFailed";
        try
        {
            var start=new ProcessStartInfo(helper){ UseShellExecute=false,CreateNoWindow=true };
            start.ArgumentList.Add(mode);
            start.ArgumentList.Add(Path.Combine(App.DataDirectory,"library.db"));
            start.ArgumentList.Add(client);
            using var process=Process.Start(start) ?? throw new InvalidOperationException();
            await process.WaitForExitAsync();
                message=process.ExitCode switch {0 or 5 => "DriveDone",3 => "DriveConflict",4 => "DriveAccount",_ => "DriveFailed"};
            if (process.ExitCode==0 && !app.Exiting) vm.Reload();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { message="DriveFailed"; }
        finally { syncingLibrary=false; }
        autoStatus=message;
        if (message=="DriveDone") lastDriveSuccess=DateTime.Now;
        if (driveStatus != null) { driveStatus.Text = DriveStatusText; driveStatus.Visibility = Visibility.Visible; }
        if (notify && !app.Exiting) MessageBox.Show(this,L[message],"BRNV Text Shortcuts");
    }
}
