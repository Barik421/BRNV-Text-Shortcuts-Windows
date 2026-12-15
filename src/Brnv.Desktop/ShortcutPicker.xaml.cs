using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class ShortcutPicker : Window
{
    private readonly IReadOnlyList<Shortcut> library;
    public Shortcut? Choice { get; private set; }

    private readonly nint target;
    public ShortcutPicker(IReadOnlyList<Shortcut> library, nint target)
    {
        this.target = target;
        this.library = library;
        InitializeComponent();
        Title = Localization.Current["SearchKey"];
        Hint.Text = Localization.Current["Search"];
        SourceInitialized += (_, _) => ((App)Application.Current).StyleWindow(this);
        Results.SelectionChanged += AnimateSelection;
        AutomationProperties.SetName(Query, Title);
        Loaded += (_, _) => { UpdateResults(); Query.Focus(); Motion.Reveal(PanelRoot); };
        Deactivated += (_, _) => { if (IsVisible && Choice == null) Dispatcher.BeginInvoke(new Action(() => { if (IsVisible && !IsActive) Close(); })); };
    }

    private void AnimateSelection(object sender, SelectionChangedEventArgs args)
    {
        if (!Motion.Enabled) return;
        foreach (var item in args.AddedItems)
        {
            if (Results.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem row &&
                row.Template?.FindName("Highlight", row) is Border highlight)
            {
                highlight.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(
                    0, 1, TimeSpan.FromMilliseconds(130)) { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
            }
        }
    }

    private void Refresh(object sender, TextChangedEventArgs e) => UpdateResults();
    private void UpdateResults()
    {
        if (Results == null) return;
        Hint.Visibility = Query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Results.ItemsSource = ShortcutSearch.Find(library, Query.Text).ToArray();
        if (Results.Items.Count > 0) Results.SelectedIndex = 0;
    }
    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: if (IsActive) SetForegroundWindow(target); Close(); break;
            case Key.Enter: Accept(); break;
            case Key.Up:
            case Key.Down:
                if (Results.Items.Count > 0)
                {
                    Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, Results.Items.Count - 1);
                    Results.ScrollIntoView(Results.SelectedItem);
                }
                break;
            default: return;
        }
        e.Handled = true;
    }
    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject item && ItemsControl.ContainerFromElement(Results, item) is ListBoxItem) Accept();
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);

    private void Accept()
    {
        if (IsActive && Results.SelectedItem is Shortcut item)
        {
            Choice = item;
            SetForegroundWindow(target);
            Close();
        }
    }
}
