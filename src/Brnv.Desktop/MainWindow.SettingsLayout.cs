using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private static StackPanel SaveCaption(string label)
    {
        var check = Brnv.Desktop.Icon.Create("Check",16);
        check.Margin = new Thickness(0,0,8,0);
        return new StackPanel { Orientation=Orientation.Horizontal, Children={check,new TextBlock { Text=label }} };
    }

    private void SettingRow(Panel section, string glyph, string key, FrameworkElement control, string? hint = null)
    {
        if (section.Children.Count > 0)
        {
            var line = new Border { Height=1 };
            line.SetResourceReference(Border.BackgroundProperty,"BorderBrush");
            section.Children.Add(line);
        }
        var row = new DockPanel { Margin=new Thickness(0,10,0,10), MinHeight=28 };
        var icon = Brnv.Desktop.Icon.Create(glyph,17);
        icon.SetResourceReference(Brnv.Desktop.Icon.ForegroundProperty,"SecondaryBrush");
        icon.Margin = new Thickness(0,0,12,0);
        row.Children.Add(icon);
        DockPanel.SetDock(control,Dock.Right);
        control.VerticalAlignment=VerticalAlignment.Center;
        control.Margin=new Thickness(12,0,0,0);
        row.Children.Add(control);
        var labels = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text=L[key], FontWeight=FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap });
        if (hint!=null) SettingsHint(labels,hint).Margin=new Thickness(0,3,0,0);
        row.Children.Add(labels);
        section.Children.Add(row);
    }

    private CheckBox SettingSwitch(Panel section, string glyph, string key, Settings draft, string property, string? hint=null)
    {
        var toggle = new CheckBox();
        toggle.SetBinding(CheckBox.IsCheckedProperty,new Binding(property) { Source=draft, Mode=BindingMode.TwoWay });
        System.Windows.Automation.AutomationProperties.SetName(toggle,L[key]);
        SettingRow(section,glyph,key,toggle,hint);
        return toggle;
    }

    private void AppearanceRows(Panel section, Settings draft)
    {
        var choices = new StackPanel { Orientation=Orientation.Horizontal };
        foreach (var mode in new[]{"System","Light","Dark"})
        {
            var choice = new RadioButton { Content=L[mode], IsChecked=draft.Theme==mode,
                Style=(Style)FindResource("ThemeOption") };
            choice.Checked+=(_,_)=>draft.Theme=mode;
            choices.Children.Add(choice);
        }
        var frame = new Border { CornerRadius=new CornerRadius(10), Padding=new Thickness(3), Child=choices };
        frame.SetResourceReference(Border.BackgroundProperty,"BackgroundBrush");
        SettingRow(section,"Appearance","Theme",frame);
        var language = new ComboBox
        {
            ItemsSource = new[] { "System" }.Concat(Localization.Languages.Keys)
                .Select(x=>new { Value=x, Label=Localization.Languages.GetValueOrDefault(x,L[x]) }),
            DisplayMemberPath="Label", SelectedValuePath="Value", Width=206, MinHeight=36
        };
        language.SetBinding(ComboBox.SelectedValueProperty,new Binding(nameof(Settings.Language)) { Source=draft, Mode=BindingMode.TwoWay });
        System.Windows.Automation.AutomationProperties.SetName(language,L["Language"]);
        SettingRow(section,"Language","Language",language);
        var numbering=SettingSwitch(section,"Library","NumberShortcuts",draft,nameof(Settings.NumberShortcuts));
        numbering.Click+=(_,_)=>Run(() =>
        {
            var previous=vm.Preferences.NumberShortcuts;
            vm.Preferences.NumberShortcuts=draft.NumberShortcuts=numbering.IsChecked==true;
            try { repository.SaveSettings(vm.Preferences); }
            catch
            {
                vm.Preferences.NumberShortcuts=draft.NumberShortcuts=previous;
                numbering.SetCurrentValue(CheckBox.IsCheckedProperty,previous);
                throw;
            }
            vm.Refresh(false);
        });
    }

    private void ExclusionRows(Settings draft)
    {
        var panel=SettingsCard("AppExceptions","Shield");
        var apps=new WrapPanel { Margin=new Thickness(0,5,0,5) };
        panel.Children.Add(apps);
        var manual=new StackPanel { Visibility=Visibility.Collapsed };
        panel.Children.Add(manual);
        var input=Field(manual,"Exclusions",draft,nameof(draft.ExcludedApps));
        string[] Names() => input.Text.Split(';',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        void Draw()
        {
            apps.Children.Clear();
            var names=Names();
            foreach (var name in names)
            {
                var label=new TextBlock { Text=name, MaxWidth=240, TextTrimming=TextTrimming.CharacterEllipsis };
                var close=Brnv.Desktop.Icon.Create("Close",13);
                close.Margin=new Thickness(9,0,0,0);
                var remove=new Button { Content=new StackPanel { Orientation=Orientation.Horizontal, Children={label,close} },
                    ToolTip=L["Delete"]+" · "+name };
                System.Windows.Automation.AutomationProperties.SetName(remove,(string)remove.ToolTip);
                remove.Click+=(_,_)=>input.SetCurrentValue(TextBox.TextProperty,string.Join(';',names.Where(n=>n!=name)));
                apps.Children.Add(remove);
            }
            Button(apps,"AddApplication",()=>
            {
                var dialog=new Microsoft.Win32.OpenFileDialog { Filter="*.exe|*.exe", Multiselect=true };
                if (dialog.ShowDialog(this)!=true) return;
                var additions=dialog.SafeFileNames.Where(file=>!file.Contains(';') &&
                    !names.Any(n=>string.Equals(Path.GetFileNameWithoutExtension(n),Path.GetFileNameWithoutExtension(file),StringComparison.OrdinalIgnoreCase)));
                input.SetCurrentValue(TextBox.TextProperty,string.Join(';',names.Concat(additions).Distinct(StringComparer.OrdinalIgnoreCase)));
            });
            Button(apps,"Edit",()=>
            {
                manual.Visibility=manual.IsVisible ? Visibility.Collapsed : Visibility.Visible;
                if (manual.IsVisible) input.Focus();
            });
            foreach (var button in apps.Children.OfType<Button>())
            {
                button.MinHeight=32;
                button.FontSize=13;
                button.BorderThickness=new Thickness(1);
                button.Padding=new Thickness(10,5,10,5);
            }
        }
        input.TextChanged+=(_,_)=>Draw();
        Draw();
    }
}
