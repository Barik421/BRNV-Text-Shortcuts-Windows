using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private FormattedEditor ReplacementEditor(Panel panel, Shortcut draft)
    {
        Label(panel, "Text");
        var toolbar = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        panel.Children.Add(toolbar);
        var text = new FormattedEditor(draft.Text, draft.Formatting)
        {
            MinHeight = 104, MaxHeight = Math.Max(240, EditorHost.ActualHeight * .65),
            Padding = new Thickness(10, 6, 10, 6), BorderThickness = new Thickness(0),
            Background = Brushes.Transparent
        };
        System.Windows.Automation.AutomationProperties.SetName(text, L["Text"]);
        text.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        text.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "TextBrush");
        var frame = new Border { Child = text, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
        frame.SetResourceReference(Border.BackgroundProperty, "MutedBrush");
        void FocusBorder() => frame.SetResourceReference(Border.BorderBrushProperty, text.IsKeyboardFocusWithin ? "AccentBrush" : "BorderBrush");
        text.IsKeyboardFocusWithinChanged += (_, _) => FocusBorder();
        FocusBorder();
        panel.Children.Add(frame);
        var hint = SettingsHint(panel, "FormatHint");
        void UpdateHint()
        {
            var rich = text.Capture().Length > 0;
            var clipboard = text.Text.Contains(ShortcutTemplate.ClipboardToken);
            hint.Text = L[rich && !clipboard ? "FormatHint" : "ClipboardHint"];
            hint.Visibility = (rich && !clipboard) || (!rich && !clipboard && text.Text.Length >= 1024 && vm.Preferences.ClipboardInsertion)
                ? Visibility.Visible : Visibility.Collapsed;
        }
        UpdateHint();
        text.ContentSettled += UpdateHint;
        var states = new List<(Button Button, Func<bool> Active)>();
        bool Has(DependencyProperty property, object value) => Equals(text.Selection.GetPropertyValue(property), value);
        void Refresh()
        {
            foreach (var (button, active) in states)
            {
                var on = active();
                if (button.Tag is bool previous && previous == on) continue;
                button.Tag = on;
                button.SetResourceReference(BackgroundProperty, on ? "AccentSoftBrush" : "MutedBrush");
                button.SetResourceReference(ForegroundProperty, on ? "AccentBrush" : "TextBrush");
            }
        }
        void Tool(string label, Action action, Func<bool>? active = null, string? key = null)
        {
            var button = new Button
            {
                Content = Brnv.Desktop.Icon.Create(label, 18), Focusable = false,
                UseLayoutRounding = true, BorderThickness = new Thickness(0),
                Width = 32, MinHeight = 32, Height = 32, Padding = new Thickness(0),
                Margin = new Thickness(label is "AlignLeft" or "ClearFormat" ? 8 : 0, 0, 3, 0), ToolTip = L[label] + (key == null ? "" : " (Ctrl+" + key + ")")
            };
            System.Windows.Automation.AutomationProperties.SetName(button, L[label]);
            button.Click += (_, _) => { text.Focus(); action(); Refresh(); };
            toolbar.Children.Add(button);
            if (active != null) states.Add((button, active));
        }
        Tool("Bold", () => EditingCommands.ToggleBold.Execute(null, text), () => Has(TextElement.FontWeightProperty, FontWeights.Bold), "B");
        Tool("Italic", () => EditingCommands.ToggleItalic.Execute(null, text), () => Has(TextElement.FontStyleProperty, FontStyles.Italic), "I");
        Tool("Underline", () => EditingCommands.ToggleUnderline.Execute(null, text),
            () => text.Selection.GetPropertyValue(Inline.TextDecorationsProperty) is TextDecorationCollection d && d.Count > 0, "U");
        bool Highlighted() => text.Selection.GetPropertyValue(TextElement.BackgroundProperty) is SolidColorBrush brush && brush.Color.A > 0;
        Tool("Highlight", () =>
        {
            var remove = Highlighted();
            text.Selection.ApplyPropertyValue(TextElement.BackgroundProperty, remove ? Brushes.Transparent : FormattedEditor.Marker);
            text.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, remove ? text.Foreground : Brushes.Black);
        }, Highlighted);
        Tool("AlignLeft", () => EditingCommands.AlignLeft.Execute(null,text), () => Has(Paragraph.TextAlignmentProperty, TextAlignment.Left));
        Tool("AlignCenter", () => EditingCommands.AlignCenter.Execute(null,text), () => Has(Paragraph.TextAlignmentProperty, TextAlignment.Center));
        Tool("AlignRight", () => EditingCommands.AlignRight.Execute(null,text), () => Has(Paragraph.TextAlignmentProperty, TextAlignment.Right));
        Tool("ClearFormat", () => { text.Selection.ClearAllProperties(); EditingCommands.AlignLeft.Execute(null,text); });
        text.SelectionChanged += (_, _) => Refresh();
        Refresh();
        return text;
    }
}
