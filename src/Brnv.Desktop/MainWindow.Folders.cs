using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private sealed class FolderChoice
    {
        public required Guid Id { get; init; }
        public required string Label { get; init; }
        public required string Trigger { get; init; }
        public required string CurrentFolder { get; init; }
        public bool Marked => Selected;
        public bool Selected { get; set; }
    }
    private void BackFolders(object sender, RoutedEventArgs e) => ShowPage("Categories");
    private void AddExisting(object sender, RoutedEventArgs e)
    {
        if (repository.Categories().FirstOrDefault(c => c.Id == vm.CategoryFilter) is { } folder) FolderForm(folder);
    }
    private void RowMove(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (RowModel(sender) is not { } shortcut) return;
        ShowFolderPicker((FrameworkElement)sender, [shortcut.Id], shortcut.CategoryId);
    }

    private Guid[]? moveTargets;
    private IReadOnlyList<MainViewModel.FolderChoice> pickerOptions = [];

    private void OpenFolderFilter(object sender, RoutedEventArgs e) =>
        ShowFolderPicker((FrameworkElement)sender, null, vm.CategoryFilter);

    private void ShowFolderPicker(FrameworkElement anchor, Guid[]? ids, Guid? active)
    {
        moveTargets = ids;
        pickerOptions = ids == null ? vm.FolderChoices : vm.Categories.Where(f=>f.Id==Guid.Empty || vm.Access.Folders.Contains(f.Id)).Select(folder =>
            new MainViewModel.FolderChoice(folder.Id == Guid.Empty ? null : folder.Id,
                folder.Name, ids.Length == 1 && folder.Id == (active ?? Guid.Empty))).ToArray();
        FolderPopup.PlacementTarget = anchor;
        FolderQuery.Clear();
        RefreshFolderResults();
        FolderPopup.IsOpen = true;
    }

    private void FolderPopupOpened(object sender, EventArgs e) => FolderQuery.Focus();

    private void FolderPopupClosed(object sender, EventArgs e)
    {
        if (FolderPopup.IsOpen) return;
        pickerOptions = [];
        moveTargets = null;
        FolderResults.ItemsSource = null;
        FolderPopup.PlacementTarget = null;
    }

    private void FolderQueryChanged(object sender, TextChangedEventArgs e)
    {
        if (FolderPopup.IsOpen) RefreshFolderResults();
    }

    private void RefreshFolderResults()
    {
        var query = FolderQuery.Text.Trim();
        FolderResults.ItemsSource = query.Length == 0 ? pickerOptions :
            pickerOptions.Where(f => f.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)).ToArray();
        var current = query.Length==0 ? pickerOptions.FirstOrDefault(f=>f.Active) : null;
        if (current!=null) FolderResults.SelectedItem=current;
        else FolderResults.SelectedIndex = FolderResults.Items.Count == 0 ? -1 : 0;
        if (FolderResults.SelectedItem != null) FolderResults.ScrollIntoView(FolderResults.SelectedItem);
    }

    private void FolderPopupKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        switch (e.Key)
        {
            case System.Windows.Input.Key.Escape:
                FolderPopup.IsOpen = false;
                break;
            case System.Windows.Input.Key.Enter:
                if (FolderResults.SelectedItem is MainViewModel.FolderChoice choice) ApplyFolder(choice);
                break;
            case System.Windows.Input.Key.Down:
            case System.Windows.Input.Key.Up:
                if (FolderResults.Items.Count > 0)
                {
                    int delta = e.Key == System.Windows.Input.Key.Down ? 1 : -1;
                    FolderResults.SelectedIndex = Math.Clamp(FolderResults.SelectedIndex + delta, 0, FolderResults.Items.Count - 1);
                    FolderResults.ScrollIntoView(FolderResults.SelectedItem);
                }
                break;
            default: return;
        }
        e.Handled = true;
    }

    private void ChooseFolder(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: MainViewModel.FolderChoice choice }) ApplyFolder(choice);
    }

    private void ApplyFolder(MainViewModel.FolderChoice choice)
    {
        var ids = moveTargets;
        FolderPopup.IsOpen = false;
        if (ids == null) vm.CategoryFilter = choice.Id;
        else Run(() =>
        {
            vm.Access.CheckFolder(choice.Id);
            repository.MoveToFolder(ids, choice.Id);
            if (vm.IsSelecting) vm.MarkAll(false);
            vm.Reload();
        });
    }
    private void FolderOpenClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: FolderRow row }) return;
        if (selectingFolders) row.Marked = !row.Marked;
        else ShowPage("Folder",row.Folder.Id);
    }

    private void FolderEditClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FolderRow row }) RenameFolderForm(row.Folder);
    }

    private void FolderPinClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FolderRow row })
            Run(()=> { repository.PinFolders([row.Folder.Id],!row.Folder.Pinned); vm.Reload(); RefreshFolderSelectionPage(); });
    }

    private void FolderDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FolderRow row })
            AskOperation("Delete",row.Folder.Name+"\n"+L["ConfirmDeleteFolder"],
                ()=> { repository.DeleteFolder(row.Folder.Id); vm.Reload(); ShowPage("Categories"); });
    }

    private void RenameFolderForm(Category folder)
    {
        editorBack = () => ShowPage("Categories");
        vm.Section = "Editor"; editorTitle = "Edit"; UpdateLabels(); Subtitle.Visibility = Visibility.Collapsed; SelectNavigation("Categories");
        Library.Visibility = Other.Visibility = Visibility.Collapsed; EditorHost.Visibility = Visibility.Visible;
        var panel = new StackPanel { Margin = new Thickness(24), MaxWidth = 600, HorizontalAlignment = HorizontalAlignment.Left };
        EditorHost.Content = panel; Label(panel, "FolderName");
        var name = new TextBox { Text = folder.Name, MinWidth = 320 };
        System.Windows.Automation.AutomationProperties.SetName(name, L["FolderName"]); panel.Children.Add(name);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap }; error.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); panel.Children.Add(error);
        editorIsDirty = () => name.Text != folder.Name;
        var row = new WrapPanel(); panel.Children.Add(row);
        Button(row, "Save", () => { try { vm.Access.CheckFolder(folder.Id); repository.RenameFolder(folder.Id, name.Text); vm.Reload(); editorIsDirty = null; ShowPage("Categories"); } catch (Exception ex) { error.Text = ErrorText(ex); } });
        Button(row, "Cancel", () => { editorIsDirty = null; ShowPage("Categories"); });
        name.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
    }
    private void FolderForm(Category? folder)
    {
        if (!vm.Access.Advanced && (folder==null ? vm.FolderCount>=LibraryAccess.FolderLimit : !vm.Access.Folders.Contains(folder.Id)))
        {
            ShowPage("Account");
            return;
        }
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) return;
        editorBack = () => ShowPage(folder == null ? "Categories" : "Folder", folder?.Id);
        var names=vm.Categories.ToDictionary(c=>c.Id,c=>c.Name);
        var choices = repository.Shortcuts().Where(s => folder == null || s.CategoryId != folder.Id).OrderBy(s => s.Name)
            .Select(s => new FolderChoice { Id=s.Id, Label=s.Name, Trigger=s.Trigger,
                CurrentFolder=names.GetValueOrDefault(s.CategoryId??Guid.Empty,L["None"]) }).ToList();
        vm.Section = "Editor"; editorTitle = folder == null ? "NewCategory" : "AddExisting"; UpdateLabels(); Subtitle.Text = L["SelectShortcuts"]; SelectNavigation("Categories");
        Library.Visibility = Other.Visibility = Visibility.Collapsed; EditorHost.Visibility = Visibility.Visible;
        PageHeader.Visibility=Visibility.Collapsed;
        var layout = new DockPanel();
        EditorHost.Content = layout;
        var title=new DockPanel { Margin=new Thickness(0,0,0,12) };
        DockPanel.SetDock(title,Dock.Top); layout.Children.Add(title);
        var actions = new WrapPanel();
        DockPanel.SetDock(actions,Dock.Right); title.Children.Add(actions);
        var back=new Button { Content=Brnv.Desktop.Icon.Create("Back"), ToolTip=L["BackFolders"], Style=(Style)FindResource("IconButton"), Margin=new Thickness(0,0,12,0) };
        back.Click+=(_,_)=>editorBack?.Invoke();
        title.Children.Add(back);
        title.Children.Add(new TextBlock { Text=L[editorTitle], FontWeight=FontWeights.SemiBold, FontSize=21, TextWrapping=TextWrapping.Wrap });
        var footer = new StackPanel(); DockPanel.SetDock(footer, Dock.Top); layout.Children.Add(footer);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility=Visibility.Collapsed }; error.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); footer.Children.Add(error);
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        var name = new TextBox();
        CompactInput(name);
        if (folder == null) { Label(header, "FolderName"); header.Children.Add(name); System.Windows.Automation.AutomationProperties.SetName(name, L["FolderName"]); }
        else header.Children.Add(new TextBlock { Text = folder.Name, FontSize = 20, FontWeight = FontWeights.SemiBold });
        var legend=new DockPanel { Margin=new Thickness(0,14,0,2) };
        var count=new TextBlock();
        DockPanel.SetDock(count,Dock.Right); legend.Children.Add(count);
        legend.Children.Add(new TextBlock { Text=L["SelectShortcuts"],FontWeight=FontWeights.SemiBold });
        header.Children.Add(legend);
        SettingsHint(header,folder==null ? "FolderMoveOptional":"MoveNote");
        var search = SearchField(header,"Search");
        var view = new ListCollectionView(choices);
        search.TextChanged += (_, _) => view.Filter = value => value is FolderChoice item &&
            (item.Label.Contains(search.Text,StringComparison.CurrentCultureIgnoreCase) || item.Trigger.Contains(search.Text,StringComparison.OrdinalIgnoreCase));
        var list = new ListBox { ItemsSource=view, ItemTemplate=(DataTemplate)FindResource("FolderAssignment"), Margin=new Thickness(0,12,0,0) };
        layout.Children.Add(list);
        void CountSelected()=>count.Text=string.Format(L["SelectedCount"],choices.Count(c=>c.Selected));
        CountSelected();
        list.AddHandler(CheckBox.ClickEvent,new RoutedEventHandler((_,_)=>CountSelected()));
        editorIsDirty = () => !string.IsNullOrWhiteSpace(name.Text) || choices.Any(c => c.Selected);
        void Back() { editorIsDirty = null; ShowPage(folder == null ? "Categories" : "Folder", folder?.Id); }
        Button(actions, "Cancel", Back);
        Button(actions, "Save", () =>
        {
            try
            {
                var ids = choices.Where(c => c.Selected).Select(c => c.Id).ToArray();
                if (folder == null) vm.Access.CheckCreateFolder(); else vm.Access.CheckFolder(folder.Id);
                var destination = folder ?? repository.CreateFolder(name.Text, ids);
                if (folder != null) repository.MoveToFolder(ids, folder.Id);
                vm.Reload(); editorIsDirty = null; ShowPage("Folder", destination.Id);
            }
            catch (Exception ex) { error.Text = ErrorText(ex); error.Visibility=Visibility.Visible; }
        });
        if (folder == null) name.Loaded += (_, _) => name.Focus(); else search.Loaded += (_, _) => search.Focus();
        Motion.Reveal(EditorHost);
    }
}
