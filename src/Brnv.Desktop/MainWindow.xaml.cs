using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Brnv.Core;
using Brnv.Storage;
using Microsoft.Win32;

namespace Brnv.Desktop;

public partial class MainWindow : Window
{
    private readonly MainViewModel vm;
    private readonly Repository repository;
    private readonly App app;
    private Localization L => Localization.Current;
    private Settings? settingsDraft;
    public MainWindow(MainViewModel vm, Repository repository, App app)
    {
        InitializeComponent(); this.vm = vm; this.repository = repository; this.app = app; DataContext = vm;
        UpdateLabels();
        Closing += (_, e) => { if (!app.Exiting && vm.Preferences.CloseToTray) { e.Cancel = true; Hide(); } else app.ExitApplication(); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && vm.Preferences.MinimizeToTray) Hide(); };
    }
    public void ShowPage(string section)
    {
        vm.Section = section; vm.CategoryFilter = null; vm.Refresh(); Heading.Text = L[section];
        var library = section is "All" or "Favorites" or "Recent";
        Library.Visibility = library ? Visibility.Visible : Visibility.Collapsed; Other.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        Page.Children.Clear();
        if (section == "Settings") BuildSettings();
        if (section == "Statistics") BuildStatistics();
        if (section == "Account") Label(Page, "CloudUnavailable");
        if (section == "Categories") BuildCategories();
        UpdateLabels();
    }
    private void Navigate(object sender, RoutedEventArgs e) => ShowPage((string)((RadioButton)sender).Tag);
    private void UpdateLabels()
    {
        Heading.Text = L[vm.Section];
        Subtitle.Text = L[vm.Section switch { "Settings" => "SettingsSubtitle", "Statistics" => "StatisticsSubtitle", "Categories" => "CategoriesSubtitle", _ => "LibrarySubtitle" }];
        ThemeGlyph.Text = app.IsDarkTheme ? "\uE706" : "\uE708";
    }
    private void Toggle(object sender, RoutedEventArgs e) => app.Toggle();
    private void ChangeTheme(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var (key, glyph) in new[] { ("Light", "\uE706"), ("Dark", "\uE708"), ("System", "\uE770") })
        {
            var item = new MenuItem { Header = L[key], IsCheckable = true, IsChecked = vm.Preferences.Theme == key };
            item.Icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets") };
            item.Click += (_, _) => Run(() => { app.SetTheme(key); UpdateLabels(); if (vm.Section == "Settings" && settingsDraft != null) { settingsDraft.Theme = key; Page.Children.Clear(); BuildSettings(settingsDraft); } });
            menu.Items.Add(item);
        }
        menu.PlacementTarget = ThemeButton; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.HorizontalOffset = -110; menu.IsOpen = true;
    }
    private void BuildSettingsPage() { Page.Children.Clear(); BuildSettings(); }
    private Shortcut? RowModel(object sender) => (sender as FrameworkElement)?.Tag as Shortcut;
    private void RowEdit(object sender, RoutedEventArgs e) { if (RowModel(sender) is { } s) Edit(s with { }); e.Handled = true; }
    private void RowFavorite(object sender, RoutedEventArgs e) { if (RowModel(sender) is { } s) Run(() => vm.Save(s with { Favorite = !s.Favorite })); e.Handled = true; }
    private void RowEnabled(object sender, RoutedEventArgs e) { if (RowModel(sender) is { } s) Run(() => vm.Save(s with { Enabled = !s.Enabled })); e.Handled = true; }
    private void RowDuplicate(object sender, RoutedEventArgs e)
    {
        if (RowModel(sender) is { } s) Edit(s with { Id = Guid.NewGuid(), Trigger = "", Created = DateTimeOffset.UtcNow, UsageCount = 0, LastUsed = null, Revision = 1 });
        e.Handled = true;
    }
    private void RowDelete(object sender, RoutedEventArgs e)
    {
        if (RowModel(sender) is { } s && Confirm("ConfirmDelete")) Run(() => { repository.Delete(s); vm.Reload(); });
        e.Handled = true;
    }
    private void NewShortcut(object sender, RoutedEventArgs e) => Edit(new Shortcut());
    private void EditShortcut(object sender, RoutedEventArgs e) { if (vm.Selected != null) Edit(vm.Selected with { }); }
    private void DuplicateShortcut(object sender, RoutedEventArgs e)
    {
        if (vm.Selected is not { } s) return;
        Edit(s with { Id = Guid.NewGuid(), Trigger = "", Created = DateTimeOffset.UtcNow, UsageCount = 0, LastUsed = null, Revision = 1 });
    }
    private void DeleteShortcut(object sender, RoutedEventArgs e) { if (vm.Selected != null && Confirm("ConfirmDelete")) Run(vm.Delete); }
    private void Edit(Shortcut value)
    {
        var content = new StackPanel { Margin = new Thickness(24) };
        var dialog = new Window { Owner = this, Title = L["Edit"], Width = 600, Height = 780, MinHeight = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        Field(content, "Name", value, nameof(value.Name)); Field(content, "Trigger", value, nameof(value.Trigger));
        var text = Field(content, "Text", value, nameof(value.Text)); text.AcceptsReturn = true; text.AcceptsTab = true; text.Height = 200; text.TextWrapping = TextWrapping.Wrap; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Label(content, "Category"); var category = new ComboBox { ItemsSource = vm.Categories, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = value.CategoryId ?? Guid.Empty }; content.Children.Add(category);
        Check(content, "Enabled", value, nameof(value.Enabled)); Check(content, "Favorite", value, nameof(value.Favorite));
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap }; content.Children.Add(error);
        var row = new WrapPanel(); content.Children.Add(row);
        Button(row, "Save", () => { try { value.CategoryId = category.SelectedValue is Guid id && id != Guid.Empty ? id : null; vm.Save(value); dialog.Close(); } catch (Exception ex) { error.Text = ErrorText(ex); } });
        Button(row, "Cancel", dialog.Close); dialog.ShowDialog();
    }
    private void BuildCategories()
    {
        Label(Page, "FolderNote");
        var name = new TextBox(); Page.Children.Add(name); Label(Page, "Parent");
        var parent = new ComboBox { ItemsSource = vm.Categories, DisplayMemberPath = "Name", SelectedIndex = 0 }; Page.Children.Add(parent);
        Button(Page, "NewCategory", () => Run(() => { repository.SaveCategory(new(Guid.NewGuid(), name.Text.Trim(), parent.SelectedItem is Category c && c.Id != Guid.Empty ? c.Id : null)); vm.Reload(); ShowPage("Categories"); }));
        foreach (var category in repository.Categories())
        {
            var button = new Button { Content = (category.ParentId.HasValue ? "↳ " : "") + category.Name, HorizontalContentAlignment = HorizontalAlignment.Left };
            button.Click += (_, _) => { ShowPage("All"); vm.CategoryFilter = category.Id; Heading.Text = category.Name; }; Page.Children.Add(button);
        }
    }
    private StackPanel SettingsCard(string title, string glyph)
    {
        var panel = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        var icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 19, Margin = new Thickness(0, 0, 12, 0) };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        header.Children.Add(icon); header.Children.Add(new TextBlock { Text = L[title], FontWeight = FontWeights.SemiBold, FontSize = 18 }); panel.Children.Add(header);
        var card = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 18), BorderThickness = new Thickness(1), Child = panel };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush"); Page.Children.Add(card); return panel;
    }
    private void BuildSettings(Settings? draft = null)
    {
        var s = draft ?? System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(vm.Preferences))!; settingsDraft = s;
        var appearance = SettingsCard("Appearance", "\uE790");
        Choice(appearance, "Theme", s, nameof(s.Theme), ["System", "Light", "Dark"]);
        Choice(appearance, "Language", s, nameof(s.Language), ["System", "en", "uk"]);
        var behavior = SettingsCard("Behavior", "\uE770");
        Check(behavior, "Startup", s, nameof(s.Startup)); Check(behavior, "CloseTray", s, nameof(s.CloseToTray)); Check(behavior, "MinimizeTray", s, nameof(s.MinimizeToTray));
        var expansion = SettingsCard("Expansion", "\uE8D2");
        Check(expansion, "EnableExpansion", s, nameof(s.Enabled));
        Check(expansion, "Delimiter", s, nameof(s.DelimiterMode)); Field(expansion, "Delimiters", s, nameof(s.Delimiters));
        Check(expansion, "Clipboard", s, nameof(s.ClipboardInsertion)); Field(expansion, "PauseKey", s, nameof(s.PauseKey)); Field(expansion, "Exclusions", s, nameof(s.ExcludedApps)); Field(expansion, "TypingSpeed", s, nameof(s.CharactersPerMinute));
        var privacy = SettingsCard("Privacy", "\uE72E");
        var consent = Check(privacy, "Analytics", s, nameof(s.AnalyticsConsent));
        consent.Unchecked += (_, _) => { s.AnalyticsConsent = false; vm.Preferences.AnalyticsConsent = false; app.Analytics.SetConsent(false); Run(() => repository.SaveSettings(vm.Preferences)); };
        Label(privacy, "AnalyticsNote"); Label(privacy, "PrivacyNote");
        Button(Page, "SaveSettings", () => Run(() => { app.SaveSettings(s); UpdateLabels(); ShowPage("Settings"); }));
        var data = SettingsCard("DataManagement", "\uE8B7");
        var row = new WrapPanel(); data.Children.Add(row);
        Button(row, "Import", () => FileAction(false, "JSON|*.json", path => { if (new FileInfo(path).Length > 20_000_000) throw new ValidationException("InvalidArchive"); repository.Import(File.ReadAllText(path)); vm.Reload(); }));
        Button(row, "Export", () => FileAction(true, "JSON|*.json", path => File.WriteAllText(path, repository.Export())));
        Button(row, "Backup", () => FileAction(true, "SQLite backup|*.brnvbackup", repository.Backup));
        Button(row, "Restore", () => FileAction(false, "SQLite backup|*.brnvbackup", path => { if (!Confirm("ConfirmRestore")) return; repository.Backup(Path.Combine(App.DataDirectory, "before-restore.brnvbackup")); repository.Restore(path); app.PauseForRestore(); vm.Reload(); MessageBox.Show(this, L["Restart"], Title); }));
        Label(Page, "About");
    }
    private void BuildStatistics()
    {
        var days = repository.Usage(); var today = DateOnly.FromDateTime(DateTime.Today);
        void Metric(string key, string value) => Page.Children.Add(new TextBlock { Text = L[key] + ": " + value, FontSize = 18, Margin = new Thickness(0, 5, 0, 5) });
        Metric("Total", days.Sum(x => x.Count).ToString("N0")); Metric("Today", days.Where(x => x.Day == today).Sum(x => x.Count).ToString("N0"));
        Metric("Week", days.Where(x => x.Day >= today.AddDays(-6) && x.Day <= today).Sum(x => x.Count).ToString("N0")); Metric("Month", days.Where(x => x.Day >= today.AddDays(-29) && x.Day <= today).Sum(x => x.Count).ToString("N0"));
        Metric("Characters", days.Sum(x => x.Characters).ToString("N0")); Metric("Minutes", Statistics.Minutes(days.Sum(x => x.Characters), vm.Preferences.CharactersPerMinute).ToString("N1")); Metric("TotalShortcuts", repository.Shortcuts().Count.ToString());
        Label(Page, "Top"); foreach (var s in repository.Shortcuts().OrderByDescending(x => x.UsageCount).Take(5)) Page.Children.Add(new TextBlock { Text = s.Name + " · " + s.UsageCount });
        Chart("Daily", Enumerable.Range(0, 7).Select(i => (today.AddDays(i - 6).ToString("MM-dd"), days.Where(x => x.Day == today.AddDays(i - 6)).Sum(x => x.Count))).ToArray());
        var monday = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
        Chart("Weekly", Enumerable.Range(0, 8).Select(i => { var start = monday.AddDays((i - 7) * 7); return (start.ToString("MM-dd"), days.Where(x => x.Day >= start && x.Day < start.AddDays(7)).Sum(x => x.Count)); }).ToArray());
        var month = new DateOnly(today.Year, today.Month, 1);
        Chart("Monthly", Enumerable.Range(0, 12).Select(i => { var start = month.AddMonths(i - 11); return (start.ToString("yyyy-MM"), days.Where(x => x.Day >= start && x.Day < start.AddMonths(1)).Sum(x => x.Count)); }).ToArray());
        Button(Page, "ResetStats", () => { if (Confirm("ConfirmReset")) Run(() => { repository.ResetStatistics(); vm.Refresh(); ShowPage("Statistics"); }); });
    }
    private void Chart(string title, (string Label, long Value)[] values)
    {
        Label(Page, title); var max = Math.Max(1, values.Max(x => x.Value));
        foreach (var (label, value) in values)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            row.Children.Add(new TextBlock { Text = label, Width = 85 }); row.Children.Add(new Border { Background = (Brush)FindResource("AccentBrush"), Height = 12, Width = 260.0 * value / max, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 8, 0) }); row.Children.Add(new TextBlock { Text = value.ToString() }); Page.Children.Add(row);
        }
    }
    private void FileAction(bool save, string filter, Action<string> action) => Run(() => { if (save) { var dialog = new SaveFileDialog { Filter = filter }; if (dialog.ShowDialog(this) == true) action(dialog.FileName); } else { var dialog = new OpenFileDialog { Filter = filter }; if (dialog.ShowDialog(this) == true) action(dialog.FileName); } });
    private bool Confirm(string key) => MessageBox.Show(this, L[key], L["Confirm"], MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    private string ErrorText(Exception ex) => L[ex is ValidationException ? ex.Message : "Error"];
    private void Run(Action action) { try { action(); } catch (Exception ex) { MessageBox.Show(this, ErrorText(ex), Title, MessageBoxButton.OK, MessageBoxImage.Warning); } }
    private void Label(Panel panel, string key) => panel.Children.Add(new TextBlock { Text = L[key], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 5) });
    private TextBox Field(Panel panel, string key, object source, string property)
    {
        Label(panel, key); var field = new TextBox(); System.Windows.Automation.AutomationProperties.SetName(field, L[key]); field.SetBinding(TextBox.TextProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged }); panel.Children.Add(field); return field;
    }
    private CheckBox Check(Panel panel, string key, object source, string property)
    {
        var check = new CheckBox { Content = new TextBlock { Text = L[key], TextWrapping = TextWrapping.Wrap, MaxWidth = 500 } }; System.Windows.Automation.AutomationProperties.SetName(check, L[key]); check.SetBinding(CheckBox.IsCheckedProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay }); panel.Children.Add(check); return check;
    }
    private void Choice(Panel panel, string key, object source, string property, string[] options)
    {
        Label(panel, key); var combo = new ComboBox { ItemsSource = options.Select(x => new { Value = x, Label = x is "en" ? "English" : x is "uk" ? "Українська" : L[x] }), DisplayMemberPath = "Label", SelectedValuePath = "Value" }; combo.SetBinding(ComboBox.SelectedValueProperty, new Binding(property) { Source = source, Mode = BindingMode.TwoWay }); panel.Children.Add(combo);
    }
    private void Button(Panel panel, string key, Action action) { var button = new Button { Content = L[key], HorizontalAlignment = HorizontalAlignment.Left }; if (key is "Save" or "SaveSettings") button.Style = (Style)FindResource("Primary"); button.Click += (_, _) => action(); panel.Children.Add(button); }
}



