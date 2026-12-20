using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private Grid OptionInput(TextBox input, string hintKey)
    {
        var host = new Grid();
        host.Children.Add(input);
        var hint = new TextBlock
        {
            Text = L[hintKey], IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(input.Padding.Left + 2, 0, input.Padding.Right + 2, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13
        };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryBrush");
        System.Windows.Automation.AutomationProperties.SetHelpText(input, hint.Text);
        host.Children.Add(hint);
        void RefreshHint() => hint.Visibility = input.Visibility == Visibility.Visible && input.Text.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        input.TextChanged += (_, _) => RefreshHint();
        input.IsVisibleChanged += (_, _) => RefreshHint();
        RefreshHint();
        return host;
    }

    private Border AddFieldMenu(Panel content, WrapPanel fields, FormattedEditor text, Dictionary<string, TemplateField> custom, bool shared)
    {
        var add = new Button { Content = "＋ " + L["AddField"] };
        fields.Children.Add(add);
        var host = new Border { Visibility = Visibility.Collapsed, Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 6, 0, 6) };
        host.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        host.BorderThickness = new Thickness(1);
        content.Children.Add(host);
        void Insert(string token)
        {
            if (token == ShortcutTemplate.Cursor) text.ReplaceMarker(token, "");
            text.Selection.Text = token;
            text.CaretPosition = text.Selection.End;
            text.Focus();
        }
        void CloseForm()
        {
            host.Visibility = Visibility.Collapsed;
            host.Child = null;
            add.IsEnabled = true;
            text.IsReadOnly = false;
            text.Focus();
        }
        host.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; CloseForm(); }
        };
        void Configure(bool list, TemplateField? old = null)
        {
            add.IsEnabled = false;
            text.IsReadOnly = true;
            var form = new StackPanel();
            host.Child = form;
            host.Visibility = Visibility.Visible;
            TextBox Input(Panel panel, string key, string value)
            {
                Label(panel, key);
                var input = new TextBox { Text = value };
                CompactInput(input);
                System.Windows.Automation.AutomationProperties.SetName(input, L[key]);
                panel.Children.Add(input);
                return input;
            }
            var name = Input(form, "FieldName", old?.Label ?? "");
            var rows = new List<(TextBox Label, TextBox Text)>();
            TextBox? initial = null;
            if (!list) initial = Input(form, "FieldDefault", old?.Default ?? "");
            else
            {
                SettingsHint(form, "OptionHint");
                var options = new StackPanel();
                form.Children.Add(options);
                void Option(FieldOption? option = null)
                {
                    var group = new StackPanel { Margin = new Thickness(0, 3, 0, 3) };
                    options.Children.Add(group);
                    var line = new DockPanel();
                    group.Children.Add(line);
                    var label = new TextBox { Text = option?.Label ?? "" };
                    CompactInput(label);
                    System.Windows.Automation.AutomationProperties.SetName(label, L["OptionLabelHint"]);
                    var fragment = new TextBox { Text = option?.Text ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                        Visibility = option?.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 4) };
                    System.Windows.Automation.AutomationProperties.SetName(fragment, L["OptionText"]);
                    rows.Add((label, fragment));
                    var remove = new Button { Content = Brnv.Desktop.Icon.Create("Close", 14), ToolTip = L["Delete"],
                        Style = (Style)FindResource("IconButton"), MinHeight = 32, Width = 32, Height = 32 };
                    remove.Click += (_, _) => { rows.Remove((label, fragment)); options.Children.Remove(group); };
                    var more = new Button { Content = L["OptionText"], Padding = new Thickness(8, 3, 8, 3), MinHeight = 32,
                        Margin = new Thickness(6, 0, 4, 0) };
                    more.Click += (_, _) => { fragment.Visibility = Visibility.Visible; fragment.Focus(); };
                    DockPanel.SetDock(remove, Dock.Right);
                    DockPanel.SetDock(more, Dock.Right);
                    line.Children.Add(remove);
                    line.Children.Add(more);
                    line.Children.Add(OptionInput(label, "OptionLabelHint"));
                    group.Children.Add(OptionInput(fragment, "OptionReplyHint"));
                    label.Focus();
                }
                if (old == null) { Option(); Option(); }
                else foreach (var option in old.Options) Option(option);
                Button(form, "AddOption", () => Option());
            }
            var required = new CheckBox { Content = L["FieldRequired"], IsChecked = old?.Required ?? true };
            form.Children.Add(required);
            var actions = new WrapPanel();
            form.Children.Add(actions);
            Button(actions, old == null ? "AddField" : "Save", () => Run(() =>
            {
                var options = rows.Where(r => r.Label.Text.Length + r.Text.Text.Length > 0)
                    .Select(r => new FieldOption(r.Label.Text.Trim(), r.Text.Text)).ToArray();
                var field = new TemplateField(name.Text.Trim(), required.IsChecked == true, initial?.Text ?? "", options);
                if ((list && options.Length == 0) || custom.Values.Any(f => f != old && string.Equals(f.Label, field.Label, StringComparison.OrdinalIgnoreCase)))
                    throw new ValidationException("FieldInvalid");
                field.Encode();
                if (old != null) custom.Remove(old.Key);
                custom[field.Key] = field;
                CloseForm();
                if (old == null) Insert(field.Marker);
                else
                {
                    if (old.Marker != field.Marker) text.ReplaceMarker(old.Marker, field.Marker);
                    text.RaiseEvent(new TextChangedEventArgs(TextBoxBase.TextChangedEvent, UndoAction.None));
                }
            }));
            ((Button)actions.Children[0]).IsDefault = false;
            Button(actions, "Cancel", CloseForm);
            name.Focus();
            name.BringIntoView();
        }
        add.Click += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = add, Placement = PlacementMode.Bottom };
            void Item(string label, Action click)
            {
                var entry = new MenuItem { Header = label };
                entry.Click += (_, _) => click();
                menu.Items.Add(entry);
            }
            Item(L["FieldText"], () => Configure(false));
            Item(L["FieldList"], () => Configure(true));
            foreach (var field in custom.Values)
                Item("＋ " + field.Label, () => Insert(field.Marker));
            menu.Items.Add(new Separator());
            foreach (var key in ShortcutTemplate.Fields.Where(k=>!shared || k!="clipboard"))
                Item(L["Template_" + key], () => Insert("⟦" + key + "⟧"));
            if (custom.Count > 0) menu.Items.Add(new Separator());
            foreach (var field in custom.Values)
                Item(L["Edit"] + " · " + field.Label, () => Configure(field.Options.Length > 0, field));
            menu.IsOpen = true;
        };
        return host;
    }
}
