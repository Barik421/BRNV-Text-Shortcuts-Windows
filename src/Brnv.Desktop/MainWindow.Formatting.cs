using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private (FormattedEditor Editor, Border Form) BuildTemplateEditor(StackPanel content, Shortcut value,
        Dictionary<string, TemplateField> custom, ScrollViewer? scroll=null, Grid? inputs=null)
    {
        var textHeader = new DockPanel { Margin=new Thickness(0,14,0,8) };
        var fields = new WrapPanel();
        DockPanel.SetDock(fields,Dock.Right);
        textHeader.Children.Add(fields);
        textHeader.Children.Add(new TextBlock { Text=L["Text"], FontWeight=FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap });
        content.Children.Add(textHeader);
        var panes = new Grid();
        panes.ColumnDefinitions.Add(new ColumnDefinition());
        panes.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(0) });
        panes.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        panes.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var writing = new StackPanel();
        panes.Children.Add(writing);
        content.Children.Add(panes);
        var text = ReplacementEditor(writing, value, scroll!=null && !vm.Access.Advanced);
        bool shared=scroll==null;
        if (shared) text.Height=180;
        bool resized=false;
        void FitText()
        {
            if (!resized && scroll!=null && inputs!=null) text.Height=Math.Max(text.MinHeight,scroll.ActualHeight-inputs.ActualHeight-textHeader.ActualHeight-144);
        }
        if (scroll!=null) scroll.SizeChanged+=(_,_)=>FitText();
        if (inputs!=null) inputs.SizeChanged+=(_,_)=>FitText();
        textHeader.SizeChanged+=(_,_)=>FitText();
        var grip = new System.Windows.Controls.Primitives.Thumb
        {
            Style = (Style)FindResource("EditorGrip"), ToolTip = L["ResizeText"]
        };
        System.Windows.Automation.AutomationProperties.SetName(grip, L["ResizeText"]);
        writing.Children.Add(grip);
        grip.DragDelta += (_, e) =>
        {
            resized=true;
            text.Height = Math.Max(text.MinHeight, text.ActualHeight + e.VerticalChange);
        };
        grip.MouseDoubleClick += (_, _) => { resized=true; text.Height=double.NaN; };
        if (text.PlainOnly)
        {
            fields.Children.Add(StatusBadge("Pro · "+L["AddField"]));
            fields.ToolTip=L["PlanPro"];
            return (text,new Border { Visibility=Visibility.Collapsed });
        }
        var fieldForm = AddFieldMenu(content, fields, text, custom, shared);
        content.Children.Remove(fieldForm);
        content.Children.Insert(content.Children.IndexOf(panes),fieldForm);
        var preview = new Button();
        fields.Children.Add(preview);
        foreach (var button in fields.Children.OfType<Button>())
        {
            button.MinHeight = 28;
            button.Padding = new Thickness(10, 3, 10, 3);
            button.FontSize = 13;
            button.Margin = new Thickness(0, 2, 6, 2);
        }
        fields.Children.Add(TemplateHelpButton(shared));
        AddTemplatePreview(panes, text, preview, custom);
        return (text,fieldForm);
    }

    private FormattedEditor ReplacementEditor(Panel panel, Shortcut draft, bool plainOnly=false)
    {
        var editor = new DockPanel();
        var toolbar = new WrapPanel { Margin = new Thickness(7, 5, 7, 5) };
        var tools = new Border { Child = toolbar, BorderThickness = new Thickness(0,0,0,1), CornerRadius = new CornerRadius(10,10,0,0) };
        tools.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
        tools.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");
        DockPanel.SetDock(tools,Dock.Top);
        editor.Children.Add(tools);
        var text = new FormattedEditor(draft.Text, draft.Formatting)
        {
            MinHeight = 112, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(14, 12, 14, 12), BorderThickness = new Thickness(0),
            Background = Brushes.Transparent
        };
        System.Windows.Automation.AutomationProperties.SetName(text, L["Text"]);
        text.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        text.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "TextBrush");
        editor.Children.Add(text);
        var frame = new Border { Child = editor, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1) };
        frame.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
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
        if (plainOnly)
        {
            tools.Visibility=Visibility.Collapsed;
            text.PlainOnly=true;
            text.PreviewKeyDown += (_,e) =>
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key is Key.B or Key.I or Key.U)
                    e.Handled=true;
            };
            return text;
        }
        var states = new List<(Button Button, Func<bool> Active)>();
        bool Has(DependencyProperty property, object value) => Equals(text.Selection.GetPropertyValue(property), value);
        void Refresh()
        {
            foreach (var (button, active) in states)
            {
                var on = active();
                if (button.Tag is bool previous && previous == on) continue;
                button.Tag = on;
                button.SetResourceReference(BackgroundProperty, on ? "AccentSoftBrush" : "SurfaceBrush");
                button.SetResourceReference(ForegroundProperty, on ? "AccentBrush" : "TextBrush");
            }
        }
        void Tool(string label, Action action, Func<bool>? active = null, string? key = null)
        {
            var button = new Button
            {
                Content = Brnv.Desktop.Icon.Create(label, 17), Focusable = false, Background=Brushes.Transparent,
                UseLayoutRounding = true, BorderThickness = new Thickness(1), BorderBrush=Brushes.Transparent,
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
