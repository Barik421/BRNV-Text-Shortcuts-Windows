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
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
    public bool IsCompact { get => (bool)GetValue(IsCompactProperty); private set => SetValue(IsCompactProperty, value); }
    private readonly MainViewModel vm;
    private readonly Repository repository;
    private readonly App app;
    private Localization L => Localization.Current;
    private Settings? settingsDraft;
    private Func<bool>? editorIsDirty;
    private Action? editorBack;
    private string editorTitle = "New";
    private bool pointerSelectingCard;
    public MainWindow(MainViewModel vm, Repository repository, App app)
    {
        InitializeComponent(); this.vm = vm; this.repository = repository; this.app = app; DataContext = vm;
        StartDriveTimer();
        // WPF work-area dimensions are device-independent units, like Width/Height.
        Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width));
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height));
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        UpdateResponsiveLayout();
        UpdateLabels();
        KeyDown += (_, e) =>
        {
            // Bubble after focused controls: Escape closes an open dropdown first.
            if (e.IsRepeat) return;
            if (e.Key == System.Windows.Input.Key.Escape && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
            {
                if (vm.Section == "Editor" && editorBack != null) { e.Handled = true; editorBack(); }
                else if (vm.Section == "Categories" && selectingFolders) { e.Handled = true; selectingFolders = false; selectedFolders.Clear(); RefreshFolderSelectionPage(); }
                else if (Library.Visibility == Visibility.Visible && vm.IsSelecting) { e.Handled = true; vm.IsSelecting = false; }
                else if (vm.Section == "Folder") { e.Handled = true; ShowPage("Categories"); }
            }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (pendingOperation!=null)
            {
                if(e.Key==System.Windows.Input.Key.Escape) { e.Handled=true; CloseOperation(); }
                return;
            }
            if (WelcomeOverlay.Visibility == Visibility.Visible)
            {
                if (e.Key == System.Windows.Input.Key.Escape)
                {
                    e.Handled = true;
                    CloseWelcome();
                }
                return;
            }
            pointerSelectingCard = false;
            if (Library.IsVisible && e.Key == System.Windows.Input.Key.K &&
                System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                return;
            }
            if (!e.IsRepeat && vm.Section == "Categories" && e.Key == System.Windows.Input.Key.A &&
                System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control &&
                System.Windows.Input.Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase)
            { e.Handled = true; selectingFolders = true; SelectVisibleFolders(); return; }
            if (!e.IsRepeat && Library.Visibility == Visibility.Visible && e.Key == System.Windows.Input.Key.A &&
                System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control &&
                System.Windows.Input.Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase)
            { e.Handled = true; vm.IsSelecting = true; vm.MarkAll(true); }
        };
        Closing += (_, e) => { if (!app.Exiting && vm.Preferences.CloseToTray) { e.Cancel = true; Hide(); } else app.ExitApplication(); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && vm.Preferences.MinimizeToTray) Hide(); };
    }
    private void UpdateResponsiveLayout()
    {
        IsCompact = ActualWidth > 0 && ActualWidth < 1100;
        // Keep enough room for navigation labels even when a vertical scrollbar appears.
        SidebarColumn.Width = new GridLength(236);
        MainContent.Margin = IsCompact ? new Thickness(20) : new Thickness(36, 28, 36, 28);
        Heading.FontSize = IsCompact ? 24 : 30;
    }
    public void ShowPage(string section, Guid? folderId = null)
    {
        CloseOperation();
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) { SelectNavigation(vm.Section); return; }
        selectingFolders = false; selectedFolders.Clear(); updateFolderSelection = null;
        FolderToolbar.Children.Clear(); FolderList.ItemsSource=null;
        if (section!="Categories") folderSearch="";
        editorIsDirty = null; editorBack = null; vm.IsSelecting = false; vm.MarkAll(false); EditorHost.Content = null; EditorHost.Visibility = Visibility.Collapsed;
        vm.Section = section; vm.CategoryFilter = section is "Folder" or "All" or "Favorites" ? folderId : null; vm.Refresh(); Heading.Text = L[section];
        var library = section is "All" or "Favorites" or "Recent" or "Folder";
        Library.Visibility = library ? Visibility.Visible : Visibility.Collapsed; Other.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        Page.Children.Clear();
        if (section == "Settings") BuildSettings();
        if (section == "Statistics") BuildStatistics();
        if (section == "Account") BuildProfile();
        if (section == "Categories") BuildCategories();
        FolderActions.Visibility = section == "Folder" ? Visibility.Visible : Visibility.Collapsed;
        SelectNavigation(section);
        Other.ScrollToTop(); UpdateLabels();
        if (section == "Trash") BuildTrash();
        Motion.Reveal(library ? Library : section=="Categories" ? FolderBrowser : Other);
    }
    internal void SelectNavigation(string section)
    {
        foreach (var navigation in NavigationItems.Children.OfType<RadioButton>())
            navigation.IsChecked = (string)navigation.Tag == (section == "Folder" ? "Categories" : section);
        ProfileLink.SetResourceReference(BackgroundProperty,section=="Account" ? "AccentSoftBrush" : "MutedBrush");
        ProfileLink.SetResourceReference(BorderBrushProperty,section=="Account" ? "AccentBrush" : "BorderBrush");
    }
    private void Navigate(object sender, RoutedEventArgs e) => ShowPage((string)((RadioButton)sender).Tag);
    internal void UpdateLabels()
    {
        var overview = vm.Section is "All" or "Favorites";
        FolderBrowser.Visibility=vm.Section=="Categories" ? Visibility.Visible : Visibility.Collapsed;
        if (vm.Section=="Categories") Other.Visibility=Visibility.Collapsed;
        PageHeader.Visibility = overview ? Visibility.Collapsed : Visibility.Visible;
        LibraryMenu.Visibility = overview ? Visibility.Visible : Visibility.Collapsed;
        FolderFilters.Visibility = overview ? Visibility.Visible : Visibility.Collapsed;
        FolderBackButton.Visibility = vm.Section == "Folder" ? Visibility.Visible : Visibility.Collapsed;
        SaveSettingsHeader.Visibility = vm.Section == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        SaveSettingsHeader.IsDefault = vm.Section == "Settings";
        Heading.Text = vm.Section == "Folder" ? repository.Categories().FirstOrDefault(c => c.Id == vm.CategoryFilter)?.Name ?? L["Categories"] : L[vm.Section == "Editor" ? editorTitle : vm.Section];
        Subtitle.Visibility = vm.Section is "All" or "Favorites" or "Recent" or "Folder" or "Settings" or "Statistics" or "Categories" ? Visibility.Collapsed : Visibility.Visible;
        PageHeader.Margin = new Thickness(0,0,0,vm.Section is "Settings" or "Categories" or "Statistics" ? 14 : 24);
        Subtitle.Text = L[vm.Section switch { "Account" => "ProfileHint", "Editor" => "EditorSubtitle", "Settings" => "SettingsSubtitle", "Trash" => "TrashSubtitle", "Statistics" => "StatisticsSubtitle", "Categories" => "CategoriesSubtitle", _ => "LibrarySubtitle" }];

    }
    private void Toggle(object sender, RoutedEventArgs e) => app.Toggle();
    private void BuildSettingsPage() { Page.Children.Clear(); BuildSettings(); }
    private Shortcut? RowModel(object sender) => (sender as FrameworkElement)?.Tag as Shortcut;
    private void RowEdit(object sender, RoutedEventArgs e) { if (RowModel(sender) is { } s) Edit(s with { }); e.Handled = true; }
    private void RowFavorite(object sender, RoutedEventArgs e) { if (RowModel(sender) is { } s) Run(() => vm.Save(s with { Favorite = !s.Favorite })); e.Handled = true; }
    private void RowEnabled(object sender, RoutedEventArgs e)
    {
        if (RowModel(sender) is { } s) Run(() => vm.Save(s with { Enabled = !s.Enabled }));
        // A conflict may reject activation. Reflect the persisted state in that case.
        if (sender is CheckBox toggle) toggle.GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateTarget();
        e.Handled = true;
    }
    private void RowDuplicate(object sender, RoutedEventArgs e)
    {
        if (RowModel(sender) is { } s) Edit(s with { Id = Guid.NewGuid(), Trigger = "", Aliases = [], Pinned = false, Created = DateTimeOffset.UtcNow, UsageCount = 0, LastUsed = null, Revision = 1 });
        e.Handled = true;
    }
    private void RowDelete(object sender, RoutedEventArgs e)
    {
        if (RowModel(sender) is { } s && Confirm("ConfirmDelete")) Run(() => { repository.Delete(s); vm.Reload(); });
        e.Handled = true;
    }
    private void FilterByFolder(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: MainViewModel.FolderChoice choice })
            vm.CategoryFilter = choice.Id;
    }
    public void CreateShortcut() => Edit(new Shortcut { CategoryId = vm.Section is "Folder" or "All" or "Favorites" ? vm.CategoryFilter : null });
    private void NewShortcut(object sender, RoutedEventArgs e) => CreateShortcut();
    private void OpenExtension(object sender, RoutedEventArgs e) => Run(App.OpenExtension);
    private void OpenQuickMenu(object sender, RoutedEventArgs e) => app.ShowQuickMenu((FrameworkElement)sender);
    private void EditShortcut(object sender, RoutedEventArgs e) { if (vm.Selected != null) Edit(vm.Selected with { }); }
    private void CardPointerDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        pointerSelectingCard = true;
        dragCandidate = null;
        if (e.ChangedButton != System.Windows.Input.MouseButton.Left) return;
        var source = e.OriginalSource as DependencyObject;
        while (source != null && source != sender)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Primitives.ScrollBar) return;
            if (source is ListBoxItem { DataContext: MainViewModel.ShortcutRow row })
            {
                dragCandidate = row.Model.Id;
                dragStart = e.GetPosition(this);
                return;
            }
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
    }
    private void CardBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        // Focusing a partially visible card can make WPF scroll by a whole item.
        // Preserve the viewport for pointer selection, including deferred focus requests.
        // Keyboard navigation clears this guard and retains automatic scrolling.
        if (pointerSelectingCard && (vm.IsSelecting || System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control))
            e.Handled = true;
    }
    private void CardClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source != null && source != sender)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase) return;
            if (source is ListBoxItem { DataContext: MainViewModel.ShortcutRow row })
            { e.Handled = true; if (vm.IsSelecting || System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control) { vm.IsSelecting = true; row.Marked = !row.Marked; } else Edit(row.Model with { }); return; }
            source = source is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
    }
    private void CardKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter && e.OriginalSource is ListBoxItem { DataContext: MainViewModel.ShortcutRow row })
        { e.Handled = true; if (vm.IsSelecting) row.Marked = !row.Marked; else Edit(row.Model with { }); }
    }
    private void DuplicateShortcut(object sender, RoutedEventArgs e)
    {
        if (vm.Selected is not { } s) return;
        Edit(s with { Id = Guid.NewGuid(), Trigger = "", Aliases = [], Pinned = false, Created = DateTimeOffset.UtcNow, UsageCount = 0, LastUsed = null, Revision = 1 });
    }
    private void DeleteShortcut(object sender, RoutedEventArgs e) { if (vm.Selected != null && Confirm("ConfirmDelete")) Run(vm.Delete); }
    private void Edit(Shortcut value)
    {
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) return;
        var returnSection = vm.Section is "Editor" ? "All" : vm.Section;
        var returnFolder = vm.CategoryFilter;
        editorBack = () => ShowPage(returnSection, returnFolder);
        var custom = new Dictionary<string, TemplateField>();
        var packed = value.Text;
        try { value.Text = TemplateField.Unpack(packed, custom); }
        catch (ValidationException) { custom.Clear(); }
        var original = value with { };
        editorTitle = string.IsNullOrEmpty(value.Trigger) ? "New" : "EditShortcut";
        vm.Section = "Editor"; SelectNavigation("Editor"); UpdateLabels();
        PageHeader.Visibility = Visibility.Collapsed;
        Library.Visibility = Visibility.Collapsed; Other.Visibility = Visibility.Collapsed;
        EditorHost.Visibility = Visibility.Visible;
        var content = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
        var layout = new DockPanel();
        EditorHost.Content = layout;
        var header = new DockPanel { Margin=new Thickness(0,0,6,16) };
        DockPanel.SetDock(header,Dock.Top);
        layout.Children.Add(header);
        var row = new StackPanel { Orientation=Orientation.Horizontal };
        DockPanel.SetDock(row,Dock.Right);
        header.Children.Add(row);
        var back = new Button { Style=(Style)FindResource("IconButton"), Content=Brnv.Desktop.Icon.Create("Back"),
            BorderThickness=new Thickness(1), ToolTip=L["BackFolders"], Margin=new Thickness(0,0,12,0) };
        System.Windows.Automation.AutomationProperties.SetName(back,L["BackFolders"]);
        back.Click+=(_,_)=>editorBack?.Invoke();
        header.Children.Add(back);
        header.Children.Add(new TextBlock { Text=L[editorTitle], FontSize=21, FontWeight=FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap });
        var error = new TextBlock { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,0,0,10), Visibility=Visibility.Collapsed };
        error.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
        DockPanel.SetDock(error,Dock.Top);
        layout.Children.Add(error);
        var scroll = new ScrollViewer { Content=content, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        layout.Children.Add(scroll);
        var inputs = new Grid();
        inputs.ColumnDefinitions.Add(new ColumnDefinition());
        inputs.ColumnDefinitions.Add(new ColumnDefinition());
        inputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        inputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var names = new StackPanel();
        var triggers = new StackPanel();
        inputs.Children.Add(names);
        inputs.Children.Add(triggers);
        content.Children.Add(inputs);
        inputs.SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= 480;
            Grid.SetColumnSpan(names, wide ? 1 : 2);
            Grid.SetColumnSpan(triggers, wide ? 1 : 2);
            Grid.SetColumn(triggers, wide ? 1 : 0);
            Grid.SetRow(triggers, wide ? 0 : 1);
            names.Margin = wide ? new Thickness(0, 0, 12, 0) : new Thickness(0, 0, 0, 6);
        };
        var name = Field(names, "Name", value, nameof(value.Name));
        ((TextBlock)names.Children[0]).Margin = new Thickness(0, 0, 0, 4);
        ((TextBlock)names.Children[0]).MinHeight = 22;
        CompactInput(name);
        AddTriggerEditor(triggers, value);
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
        var text = ReplacementEditor(writing, value);
        bool resized=false;
        void FitText()
        {
            if (!resized) text.Height=Math.Max(text.MinHeight,scroll.ActualHeight-inputs.ActualHeight-textHeader.ActualHeight-144);
        }
        scroll.SizeChanged+=(_,_)=>FitText();
        inputs.SizeChanged+=(_,_)=>FitText();
        textHeader.SizeChanged+=(_,_)=>FitText();
        var originalText = text.Text;
        var originalFormat = text.Capture();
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
        var fieldForm = AddFieldMenu(content, fields, text, custom);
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
        fields.Children.Add(TemplateHelpButton());
        AddTemplatePreview(panes, text, preview, custom);
        var options = new DockPanel { Margin=new Thickness(0,8,0,0) };
        content.Children.Add(options);
        var favorite=Check(options, "Favorite", value, nameof(value.Favorite));
        var enabled=Check(options, "Enabled", value, nameof(value.Enabled));
        foreach (var toggle in new[]{favorite,enabled})
        {
            DockPanel.SetDock(toggle,Dock.Right);
            toggle.Margin=new Thickness(18,0,0,0);
            toggle.MaxWidth=160;
        }
        options.Children.Add(new TextBlock { Text=L["Category"], Margin=new Thickness(0,0,10,0) });
        var category = new ComboBox { ItemsSource = vm.Categories.ToArray(), DisplayMemberPath = "Name",
            SelectedValuePath = "Id", SelectedValue = value.CategoryId ?? Guid.Empty, MinWidth=0, Margin=new Thickness(0) };
        System.Windows.Automation.AutomationProperties.SetName(category,L["Category"]);
        options.Children.Add(category);
        Guid? SelectedFolder() => category.SelectedValue is Guid id && id != Guid.Empty ? id : null;
        var originalFields = custom.Values.Select(f => f.Encode()).ToArray();
        editorIsDirty = () => fieldForm.IsVisible || value != original || text.Text != originalText || !text.Capture().SequenceEqual(originalFormat) || SelectedFolder() != original.CategoryId || !originalFields.SequenceEqual(custom.Values.Select(f => f.Encode()));
        void ReturnToLibrary() { editorIsDirty = null; ShowPage(returnSection, returnFolder); }
        Button(row, "Cancel", () => editorBack?.Invoke());
        Button(row, "Save", () =>
        {
            if (fieldForm.IsVisible) { fieldForm.BringIntoView(); return; }
            try { value.CategoryId = SelectedFolder(); vm.Save(value with { Text = TemplateField.Pack(text.Text, custom), Formatting = text.Capture() }); ReturnToLibrary(); }
            catch (Exception ex)
            {
                error.Text = ErrorText(ex);
                if (ex is ValidationException { Message: "Overlap" } &&
                    TriggerMatcher.FindOverlap(repository.Shortcuts().Where(x => x.Id != value.Id).Append(value), vm.Preferences.IgnoreTriggerCase) is { } pair)
                    error.Text = string.Format(L["TriggerConflict"], pair.Short, pair.Long);
                error.Visibility = Visibility.Visible;
            }
        });
        var save = (Button)row.Children[1];
        save.Content=SaveCaption(L["Save"]);
        foreach (var button in row.Children.OfType<Button>())
        {
            button.MinHeight = 38;
            button.BorderThickness=new Thickness(1);
            button.Padding = new Thickness(14, 5, 14, 5);
            button.Margin = new Thickness(8, 0, 0, 0);
        }
        name.Loaded += (_, _) => name.Focus(); Motion.Reveal(EditorHost);
    }
    private StackPanel SettingsCard(string title, string glyph)
    {
        var panel = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        var icon = Brnv.Desktop.Icon.Create(glyph, 20); icon.Margin = new Thickness(0, 0, 12, 0);
        icon.SetResourceReference(Brnv.Desktop.Icon.ForegroundProperty, "AccentBrush");
        header.Children.Add(icon); header.Children.Add(new TextBlock { Text = L[title], FontWeight = FontWeights.SemiBold, FontSize = 16, TextWrapping = TextWrapping.Wrap });
        if (vm.Section=="Settings")
        {
            header.Margin=new Thickness(1,0,0,8);
            Page.Children.Add(header);
            var group=ProfileSurface(panel);
            group.Padding = new Thickness(16,6,16,6);
            group.Margin = new Thickness(0,0,0,18);
            Page.Children.Add(group);
            return panel;
        }
        panel.Children.Add(header);
        var card = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 18), BorderThickness = new Thickness(1), Child = panel };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush"); Page.Children.Add(card); return panel;
    }
    private void BuildSettings(Settings? draft = null)
    {
        var s = draft ?? System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(vm.Preferences))!; settingsDraft = s;
        SaveSettingsHeader.Content=SaveCaption(L["SaveSettings"]);
        AppearanceRows(SettingsCard("Appearance", "Settings"),s);
        var behavior = SettingsCard("Behavior", "Monitor");
        SettingSwitch(behavior,"Power","Startup",s,nameof(s.Startup));
        SettingSwitch(behavior,"Close","CloseTray",s,nameof(s.CloseToTray));
        SettingSwitch(behavior,"Chevron","MinimizeTray",s,nameof(s.MinimizeToTray));
        var expansion = SettingsCard("Expansion", "Text");
        SettingSwitch(expansion,"Power","EnableExpansion",s,nameof(s.Enabled));
        SettingSwitch(expansion,"Text","IgnoreTriggerCase",s,nameof(s.IgnoreTriggerCase),"IgnoreTriggerCaseHint");
        var delimiter=SettingSwitch(expansion,"Keyboard","Delimiter",s,nameof(s.DelimiterMode));
        var symbols = new StackPanel();
        symbols.SetBinding(VisibilityProperty, new Binding(nameof(CheckBox.IsChecked))
        {
            Source = delimiter, Converter = new BooleanToVisibilityConverter()
        });
        expansion.Children.Add(symbols);
        Field(symbols, "Delimiters", s, nameof(s.Delimiters));
        SettingSwitch(expansion,"Copy","Clipboard",s,nameof(s.ClipboardInsertion),"ClipboardHint");

        var keys = SettingsCard("Hotkeys", "Keyboard");
        HotkeyChoice(keys, "SearchKey", s.SearchKey, value => s.SearchKey = value);
        HotkeyChoice(keys, "PauseKey", s.PauseKey, value => s.PauseKey = value);
        ExclusionRows(s);

        var statistics = SettingsCard("Statistics", "Chart");
        Field(statistics, "TypingSpeed", s, nameof(s.CharactersPerMinute));
        SettingsHint(statistics, "StatsNote");
        var privacy = SettingsCard("Privacy", "Shield");
        var consent = SettingSwitch(privacy,"Chart","Analytics",s,nameof(s.AnalyticsConsent),"AnalyticsNote");
        consent.Unchecked += (_, _) => { s.AnalyticsConsent = false; vm.Preferences.AnalyticsConsent = false; app.Analytics.SetConsent(false); Run(() => repository.SaveSettings(vm.Preferences)); };
        SettingsHint(privacy, "PrivacyNote");

        var backups = SettingsCard("AutomaticBackups", "Folder");
        BuildBackupControls(backups, s);
        var data = SettingsCard("DataManagement", "Folder");
        BuildExchangeControls(data, false);
        var row = new WrapPanel(); data.Children.Add(row);
        Button(row, "Backup", () => FileAction(true, "SQLite backup|*.brnvbackup", repository.Backup));
        Button(row, "Restore", () => FileAction(false, "SQLite backup|*.brnvbackup", path => RestoreBackup(path)));
        AddLocalDriveSync();
        var migration = SettingsCard("Migration", "Import");
        SettingsHint(migration, "ImportSources");
        BuildExchangeControls(migration, true);
        Page.Children.Add(new TextBlock { Text = string.Format(L["About"], typeof(MainWindow).Assembly.GetName().Version!.ToString(3)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 5) });
    }
    private void SaveSettingsClick(object sender, RoutedEventArgs e) => Run(() =>
    {
        if (vm.Section != "Settings" || settingsDraft == null) return;
        if (settingsDraft.IgnoreTriggerCase &&
            TriggerMatcher.FindOverlap(repository.Shortcuts(), true, settingsDraft.DelimiterMode) is { } pair)
        {
            var message = pair.Short.Length == pair.Long.Length
                ? $"«{pair.Short}» / «{pair.Long}»\n{L["DuplicateTrigger"]}"
                : string.Format(L["TriggerConflict"], pair.Short, pair.Long);
            MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        app.SaveSettings(settingsDraft); UpdateLabels(); ShowPage("Settings");
    });
    private void FileAction(bool save, string filter, Action<string> action) => Run(() => { if (save) { var dialog = new SaveFileDialog { Filter = filter }; if (dialog.ShowDialog(this) == true) action(dialog.FileName); } else { var dialog = new OpenFileDialog { Filter = filter }; if (dialog.ShowDialog(this) == true) action(dialog.FileName); } });
    private Action? pendingOperation;
    private IInputElement? operationFocus;
    private void AskOperation(string caption, string message, Action action)
    {
        if (pendingOperation!=null || WelcomeOverlay.IsVisible) return;
        pendingOperation=action;
        operationFocus=System.Windows.Input.Keyboard.FocusedElement;
        ConfirmTitle.Text=L[caption];
        ConfirmBody.Text=message;
        AcceptOperation.Content=L[caption];
        Workspace.IsEnabled=false;
        ConfirmOverlay.Visibility=Visibility.Visible;
        CancelOperation.Focus();
        Motion.Reveal(ConfirmPanel);
    }
    private void CloseOperation()
    {
        if (pendingOperation==null) return;
        pendingOperation=null;
        ConfirmOverlay.Visibility=Visibility.Collapsed;
        Workspace.IsEnabled=true;
        operationFocus?.Focus();
        operationFocus=null;
    }
    private void CancelOperationClick(object sender,RoutedEventArgs e)=>CloseOperation();
    private void AcceptOperationClick(object sender,RoutedEventArgs e)
    {
        var action=pendingOperation;
        CloseOperation();
        if(action!=null) Run(action);
    }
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
    private TextBlock SettingsHint(Panel panel, string key)
    {
        var hint = new TextBlock { Text = L[key], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 8), FontSize = 13 };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryBrush");
        panel.Children.Add(hint);
        return hint;
    }

    private void HotkeyChoice(Panel panel, string label, string current, Action<string> change)
    {
        var binding = GlobalHotkey.Parse(current) ?? GlobalHotkey.Parse(label == "PauseKey" ? "F8" : "Ctrl+Alt+Space")!;
        var row = new WrapPanel();
        var modifiers = new ComboBox { ItemsSource = GlobalHotkey.Prefixes, SelectedItem = binding.Prefix, MinWidth=0, Width = 148 };
        var key = new ComboBox { ItemsSource = GlobalHotkey.Keys, SelectedItem = binding.Name, MinWidth=0, Width = 106, MaxDropDownHeight = 260 };
        void Update(object sender, SelectionChangedEventArgs args) =>
            change($"{modifiers.SelectedItem}+{key.SelectedItem}");
        modifiers.SelectionChanged += Update;
        key.SelectionChanged += Update;
        System.Windows.Automation.AutomationProperties.SetName(modifiers, L[label] + " · Ctrl / Alt / Shift");
        System.Windows.Automation.AutomationProperties.SetName(key, L[label] + " · A–Z / 0–9 / F1–F12 / Space");
        modifiers.Margin = key.Margin = new Thickness(0);
        row.Children.Add(modifiers);
        row.Children.Add(new TextBlock { Text = "+", Margin = new Thickness(10, 0, 10, 0), FontSize = 18 });
        row.Children.Add(key);
        SettingRow(panel,label=="SearchKey" ? "Search":"Pause",label,row,label+"Hint");
    }
    private void Button(Panel panel, string key, Action action) { var button = new Button { Content = L[key], HorizontalAlignment = HorizontalAlignment.Left, IsDefault = key == "Save" || (key == "Import" && vm.Section == "Editor") }; if (key is "Save" or "SaveSettings") button.Style = (Style)FindResource("Primary"); button.Click += (_, _) => action(); panel.Children.Add(button); }
}
