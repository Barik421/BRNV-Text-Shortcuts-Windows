using Brnv.Core;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Brnv.Desktop;

internal sealed class TemplatePrompt : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);

    public Dictionary<string, string> Answers { get; } = new();

    public TemplatePrompt(string title, string[] fields, nint target, IReadOnlyDictionary<string, TemplateField> custom)
    {
        var labels = Localization.Current;
        Title = title;
        Style = (Style)FindResource(typeof(Window));
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = custom.Count == 0 ? 326 : 410;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Topmost = true;

        var panel = new StackPanel();
        var card = new Border
        {
            Child = panel, Padding = new Thickness(16, 12, 16, 14),
            CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1)
        };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        Content = card;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var cancel = new Button
        {
            Content = Brnv.Desktop.Icon.Create("Close", 15), Style = (Style)FindResource("IconButton"),
            IsCancel = true, ToolTip = labels["Cancel"], Width = 28, Height = 28,
            MinHeight = 28, Margin = new Thickness(0), BorderThickness = new Thickness(0)
        };
        System.Windows.Automation.AutomationProperties.SetName(cancel, labels["Cancel"]);
        DockPanel.SetDock(cancel, Dock.Right);
        header.Children.Add(cancel);
        var icon = Brnv.Desktop.Icon.Create("Text", 17);
        icon.SetResourceReference(Brnv.Desktop.Icon.ForegroundProperty, "AccentBrush");
        icon.Margin = new Thickness(0, 0, 8, 0);
        header.Children.Add(icon);
        header.Children.Add(new TextBlock
        {
            Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = title
        });
        panel.Children.Add(header);
        var inputs = new Dictionary<string, Control>();
        var form = new StackPanel();
        panel.Children.Add(new ScrollViewer { Content = form, MaxHeight = SystemParameters.WorkArea.Height * .55, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        foreach (var field in fields)
        {
            var definition = custom.GetValueOrDefault(field);
            var label = definition?.Label ?? labels["Template_" + field];
            if (definition?.Required == true) label += " *";
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(custom.Count == 0 ? 76 : 126) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var caption = new TextBlock { Text = label, FontSize = 13, TextWrapping = TextWrapping.Wrap };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryBrush");
            row.Children.Add(caption);
            Control box = definition is { Options.Length: > 0 }
                ? new ComboBox { ItemsSource = definition.Required ? definition.Options : definition.Options.Prepend(new FieldOption("", "")).ToArray(),
                    DisplayMemberPath = "Label", SelectedIndex = 0, Margin = new Thickness(0) }
                : new TextBox
            {
                Margin = new Thickness(0), Height = 34, MinHeight = 34, Padding = new Thickness(9, 3, 9, 3),
                Text = definition?.Default ?? "", VerticalContentAlignment = VerticalAlignment.Center
            };
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            inputs.Add(field, box);
            Grid.SetColumn(box, 1);
            row.Children.Add(box);
            form.Children.Add(row);
        }
        var insert = new Button
        {
            Content = labels["TemplateInsert"], IsDefault = true, Style = (Style)FindResource("Primary"),
            Margin = new Thickness(0, 2, 0, 0), Padding = new Thickness(10, 4, 10, 4), MinHeight = 34
        };
        panel.Children.Add(insert);
        Loaded += (_, _) => { inputs[fields[0]].Focus(); Motion.Reveal(panel); };
        cancel.Click += (_, _) => SetForegroundWindow(target);
        Deactivated += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (IsVisible && !IsActive) Close();
        }));
        insert.Click += (_, _) =>
        {
            if (!IsActive) return;
            foreach (var (key, box) in inputs)
            {
                var answer = box is TextBox input ? input.Text : (((ComboBox)box).SelectedItem as FieldOption)?.Value ?? "";
                if (custom.GetValueOrDefault(key)?.Required != false && string.IsNullOrWhiteSpace(answer)) { box.Focus(); return; }
                Answers[key] = answer;
            }
            DialogResult = SetForegroundWindow(target);
        };
    }
}
