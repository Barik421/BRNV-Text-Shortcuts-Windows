using System.Windows;
using System.Windows.Input;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private IInputElement? previousFocus;

    internal void ShowWelcome()
    {
        previousFocus = Keyboard.FocusedElement;
        Workspace.IsEnabled = false;
        WelcomeOverlay.Visibility = Visibility.Visible;
        Motion.Reveal(WelcomeCard);
        WelcomeImport.Focus();
    }

    private void CloseWelcome()
    {
        WelcomeOverlay.Visibility = Visibility.Collapsed;
        Workspace.IsEnabled = true;
        previousFocus?.Focus();
        previousFocus = null;
    }

    private void DismissWelcome(object sender, RoutedEventArgs args) => CloseWelcome();

    private void ImportFromWelcome(object sender, RoutedEventArgs args)
    {
        CloseWelcome();
        ImportFile(null);
    }

    private void CreateFromWelcome(object sender, RoutedEventArgs args)
    {
        CloseWelcome();
        CreateShortcut();
    }
}
