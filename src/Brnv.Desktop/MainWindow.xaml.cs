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
    private Func<bool>? editorIsDirty;
    private string editorTitle = "New";
    public MainWindow(MainViewModel vm, Repository repository, App app)
    {
        InitializeComponent(); this.vm = vm; this.repository = repository; this.app = app; DataContext = vm;
        UpdateLabels();
        Closing += (_, e) => { if (!app.Exiting && vm.Preferences.CloseToTray) { e.Cancel = true; Hide(); } else app.ExitApplication(); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && vm.Preferences.MinimizeToTray) Hide(); };
    }
    public void ShowPage(string section)
    {
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) { SelectNavigation(vm.Section); return; }
        editorIsDirty = null; EditorHost.Content = null; EditorHost.Visibility = Visibility.Collapsed;
        vm.Section = section; vm.CategoryFilter = null; vm.Refresh(); Heading.Text = L[section];
        var library = section is "All" or "Favorites" or "Recent";
        Library.Visibility = library ? Visibility.Visible : Visibility.Collapsed; Other.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        Page.Children.Clear();
        if (section == "Settings") BuildSettings();
        if (section == "Statistics") BuildStatistics();
        if (section == "Account") Label(Page, "CloudUnavailable");
        if (section == "Categories") BuildCategories();
        SelectNavigation(section);
        Other.ScrollToTop(); UpdateLabels(); Motion.Reveal(library ? Library : Other);
    }
    private void SelectNavigation(string section)
    { foreach (var navigation in NavigationItems.Children.OfType<RadioButton>()) navigation.IsChecked = (string)navigation.Tag == section; }
    private void Navigate(object sender, RoutedEventArgs e) => ShowPage((string)((RadioButton)sender).Tag);
    private void UpdateLabels()
    {
        Heading.Text = L[vm.Section == "Editor" ? editorTitle : vm.Section];
        Subtitle.Text = L[vm.Section switch { "Editor" => "EditorSubtitle", "Settings" => "SettingsSubtitle", "Statistics" => "StatisticsSubtitle", "Categories" => "CategoriesSubtitle", _ => "LibrarySubtitle" }];
        ThemeGlyph.Kind = app.IsDarkTheme ? "Sun" : "Moon";
    }
    private void Toggle(object sender, RoutedEventArgs e) => app.Toggle();
    private void ChangeTheme(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var (key, glyph) in new[] { ("Light", "Sun"), ("Dark", "Moon"), ("System", "Monitor") })
        {
            var item = new MenuItem { Header = L[key], IsCheckable = true, IsChecked = vm.Preferences.Theme == key };
            item.Icon = Brnv.Desktop.Icon.Create(glyph);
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
    public void CreateShortcut() => Edit(new Shortcut());
    private void NewShortcut(object sender, RoutedEventArgs e) => CreateShortcut();
    private void OpenExtension(object sender, RoutedEventArgs e) => Run(App.OpenExtension);
    private void OpenQuickMenu(object sender, RoutedEventArgs e) => app.ShowQuickMenu((FrameworkElement)sender);
    private void EditShortcut(object sender, RoutedEventArgs e) { if (vm.Selected != null) Edit(vm.Selected with { }); }
    private void CardClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source != null && source != sender)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase) return;
            if (source is ListBoxItem { DataContext: MainViewModel.ShortcutRow row })
            { e.Handled = true; Edit(row.Model with { }); return; }
            source = source is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
    }
    private void CardKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter && e.OriginalSource is ListBoxItem { DataContext: MainViewModel.ShortcutRow row })
        { e.Handled = true; Edit(row.Model with { }); }
    }
    private void DuplicateShortcut(object sender, RoutedEventArgs e)
    {
        if (vm.Selected is not { } s) return;
        Edit(s with { Id = Guid.NewGuid(), Trigger = "", Created = DateTimeOffset.UtcNow, UsageCount = 0, LastUsed = null, Revision = 1 });
    }
    private void DeleteShortcut(object sender, RoutedEventArgs e) { if (vm.Selected != null && Confirm("ConfirmDelete")) Run(vm.Delete); }
    private void Edit(Shortcut value)
    {
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) return;
        var returnSection = vm.Section is "Editor" ? "All" : vm.Section;
        var returnFolder = vm.CategoryFilter;
        var original = value with { };
        editorTitle = string.IsNullOrEmpty(value.Trigger) ? "New" : "Edit";
        vm.Section = "Editor"; SelectNavigation("Editor"); UpdateLabels();
        Library.Visibility = Visibility.Collapsed; Other.Visibility = Visibility.Collapsed;
        EditorHost.Visibility = Visibility.Visible;
        var content = new StackPanel { Margin = new Thickness(24, 8, 24, 12) };
        var layout = new DockPanel();
        var card = new Border { Child = layout, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        // Stretch the form to available space, while keeping readable line lengths.
        card.SetBinding(WidthProperty, new Binding(nameof(ActualWidth)) { Source = EditorHost }); EditorHost.Content = card;
        var footer = new StackPanel { Margin = new Thickness(24, 0, 24, 16) };
        DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
        layout.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var name = Field(content, "Name", value, nameof(value.Name)); name.Height = 40;
        var trigger = Field(content, "Trigger", value, nameof(value.Trigger)); trigger.Height = 40;
        var text = Field(content, "Text", value, nameof(value.Text)); text.AcceptsReturn = true; text.Height = 120; text.VerticalContentAlignment = VerticalAlignment.Top; text.TextWrapping = TextWrapping.Wrap; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Label(content, "Category"); var category = new ComboBox { ItemsSource = vm.Categories.ToArray(), DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = value.CategoryId ?? Guid.Empty }; content.Children.Add(category);
        Guid? SelectedFolder() => category.SelectedValue is Guid id && id != Guid.Empty ? id : null;
        editorIsDirty = () => value != original || SelectedFolder() != original.CategoryId;
        void ReturnToLibrary() { editorIsDirty = null; ShowPage(returnSection); vm.CategoryFilter = returnFolder; }
        var options = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; content.Children.Add(options);
        Check(options, "Enabled", value, nameof(value.Enabled)).Margin = new Thickness(0, 8, 24, 8); Check(options, "Favorite", value, nameof(value.Favorite));
        foreach (var child in content.Children.OfType<FrameworkElement>())
            if (child is TextBlock) child.Margin = new Thickness(0, 6, 0, 4);
            else if (child is TextBox or ComboBox) child.Margin = new Thickness(0, 0, 0, 8);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) }; error.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); footer.Children.Add(error);
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; footer.Children.Add(row);
        Button(row, "Save", () => { try { value.CategoryId = SelectedFolder(); vm.Save(value); ReturnToLibrary(); } catch (Exception ex) { error.Text = ErrorText(ex); } });
        Button(row, "Cancel", ReturnToLibrary);
        name.Loaded += (_, _) => name.Focus(); Motion.Reveal(EditorHost);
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
        var icon = Brnv.Desktop.Icon.Create(glyph, 20); icon.Margin = new Thickness(0, 0, 12, 0);
        icon.SetResourceReference(Brnv.Desktop.Icon.ForegroundProperty, "AccentBrush");
        header.Children.Add(icon); header.Children.Add(new TextBlock { Text = L[title], FontWeight = FontWeights.SemiBold, FontSize = 18 }); panel.Children.Add(header);
        var card = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 18), BorderThickness = new Thickness(1), Child = panel };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush"); Page.Children.Add(card); return panel;
    }
    private void BuildSettings(Settings? draft = null)
    {
        var s = draft ?? System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(vm.Preferences))!; settingsDraft = s;
        var appearance = SettingsCard("Appearance", "Appearance");
        Choice(appearance, "Theme", s, nameof(s.Theme), ["System", "Light", "Dark"]);
        Choice(appearance, "Language", s, nameof(s.Language), ["System", "en", "uk"]);
        var behavior = SettingsCard("Behavior", "Monitor");
        Check(behavior, "Startup", s, nameof(s.Startup)); Check(behavior, "CloseTray", s, nameof(s.CloseToTray)); Check(behavior, "MinimizeTray", s, nameof(s.MinimizeToTray));
        var expansion = SettingsCard("Expansion", "Text");
        Check(expansion, "EnableExpansion", s, nameof(s.Enabled));
        Check(expansion, "Delimiter", s, nameof(s.DelimiterMode)); Field(expansion, "Delimiters", s, nameof(s.Delimiters));
        Check(expansion, "Clipboard", s, nameof(s.ClipboardInsertion)); Field(expansion, "PauseKey", s, nameof(s.PauseKey)); Field(expansion, "Exclusions", s, nameof(s.ExcludedApps)); Field(expansion, "TypingSpeed", s, nameof(s.CharactersPerMinute));
        var privacy = SettingsCard("Privacy", "Shield");
        var consent = Check(privacy, "Analytics", s, nameof(s.AnalyticsConsent));
        consent.Unchecked += (_, _) => { s.AnalyticsConsent = false; vm.Preferences.AnalyticsConsent = false; app.Analytics.SetConsent(false); Run(() => repository.SaveSettings(vm.Preferences)); };
        Label(privacy, "AnalyticsNote"); Label(privacy, "PrivacyNote");
        Button(Page, "SaveSettings", () => Run(() => { app.SaveSettings(s); UpdateLabels(); ShowPage("Settings"); }));
        var data = SettingsCard("DataManagement", "Folder");
        var row = new WrapPanel(); data.Children.Add(row);
        Button(row, "Import", () => FileAction(false, "JSON|*.json", path => { if (new FileInfo(path).Length > 20_000_000) throw new ValidationException("InvalidArchive"); repository.Import(File.ReadAllText(path)); vm.Reload(); }));
        Button(row, "Export", () => FileAction(true, "JSON|*.json", path => File.WriteAllText(path, repository.Export())));
        Button(row, "Backup", () => FileAction(true, "SQLite backup|*.brnvbackup", repository.Backup));
        Button(row, "Restore", () => FileAction(false, "SQLite backup|*.brnvbackup", path => { if (!Confirm("ConfirmRestore")) return; repository.Backup(Path.Combine(App.DataDirectory, "before-restore.brnvbackup")); repository.Restore(path); app.PauseForRestore(); vm.Reload(); MessageBox.Show(this, L["Restart"], Title); }));
        Label(Page, "About");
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



