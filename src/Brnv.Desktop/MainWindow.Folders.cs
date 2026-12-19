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
        var menu = new ContextMenu { PlacementTarget = (FrameworkElement)sender };
        foreach (var folder in new[] { new Category(Guid.Empty, L["None"]) }.Concat(repository.Categories().OrderBy(c => c.Name)))
        {
            var item = new MenuItem { Header = folder.Name, IsCheckable = true, IsChecked = (shortcut.CategoryId ?? Guid.Empty) == folder.Id, Icon = Brnv.Desktop.Icon.Create("Folder") };
            item.Click += (_, _) => Run(() => { repository.MoveToFolder([shortcut.Id], folder.Id == Guid.Empty ? null : folder.Id); vm.Reload(); });
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
    private void BuildCategories()
    {
        BuildFolderSelectionToolbar();
        Label(Page, "FolderNote");
        var counts = repository.Shortcuts().Where(s => s.CategoryId.HasValue).GroupBy(s => s.CategoryId!.Value).ToDictionary(g => g.Key, g => g.Count());
        foreach (var folder in repository.Categories())
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Brnv.Desktop.Icon.Create("Folder", 22); icon.Margin = new Thickness(0, 0, 14, 0); row.Children.Add(icon);
            row.Children.Add(new TextBlock { Text = folder.Name + " · " + counts.GetValueOrDefault(folder.Id), TextWrapping = TextWrapping.Wrap });
            var button = new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(18), Margin = new Thickness(0, 6, 0, 6) };
            var container = new DockPanel();
            var selection = new CheckBox { Style = (Style)FindResource("SelectionCheck"), IsChecked = selectedFolders.Contains(folder.Id), Margin = new Thickness(0, 0, 12, 0), Visibility = selectingFolders ? Visibility.Visible : Visibility.Collapsed };
            System.Windows.Automation.AutomationProperties.SetName(selection, L["SelectFolder"]);
            selection.Checked += (_, _) => { selectedFolders.Add(folder.Id); updateFolderSelection?.Invoke(); };
            selection.Unchecked += (_, _) => { selectedFolders.Remove(folder.Id); updateFolderSelection?.Invoke(); };
            DockPanel.SetDock(selection, Dock.Left); container.Children.Add(selection);
            button.Click += (_, _) => { if (selectingFolders) selection.IsChecked = selection.IsChecked != true; else ShowPage("Folder", folder.Id); };
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            DockPanel.SetDock(actions, Dock.Right); container.Children.Add(actions);
            void Action(string key, string kind, Action execute)
            {
                var action = new Button { Content = Brnv.Desktop.Icon.Create(kind), Style = (Style)FindResource("IconButton"), ToolTip = L[key] };
                System.Windows.Automation.AutomationProperties.SetName(action, L[key]);
                action.Click += (_, _) => Run(execute); actions.Children.Add(action);
            }
            Action("Edit", "Edit", () => RenameFolderForm(folder));
            Action(folder.Pinned ? "UnpinFolders" : "PinFolders", "Pin", () => { repository.PinFolders([folder.Id], !folder.Pinned); vm.Reload(); RefreshFolderSelectionPage(); });
            if (folder.Pinned) ((Button)actions.Children[^1]).SetResourceReference(Control.ForegroundProperty, "AccentBrush");
            Action("Delete", "Delete", () => { if (!Confirm("ConfirmDeleteFolder")) return; repository.DeleteFolder(folder.Id); vm.Reload(); ShowPage("Categories"); });
            container.Children.Add(button); Page.Children.Add(container);
        }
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
        Button(row, "Save", () => { try { repository.RenameFolder(folder.Id, name.Text); vm.Reload(); editorIsDirty = null; ShowPage("Categories"); } catch (Exception ex) { error.Text = ErrorText(ex); } });
        Button(row, "Cancel", () => { editorIsDirty = null; ShowPage("Categories"); });
        name.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
    }
    private void FolderForm(Category? folder)
    {
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) return;
        editorBack = () => ShowPage(folder == null ? "Categories" : "Folder", folder?.Id);
        var choices = repository.Shortcuts().Where(s => folder == null || s.CategoryId != folder.Id).OrderBy(s => s.Name)
            .Select(s => new FolderChoice { Id = s.Id, Label = s.Name + "  ·  " + s.Trigger }).ToList();
        vm.Section = "Editor"; editorTitle = folder == null ? "NewCategory" : "AddExisting"; UpdateLabels(); Subtitle.Text = L["SelectShortcuts"]; SelectNavigation("Categories");
        Library.Visibility = Other.Visibility = Visibility.Collapsed; EditorHost.Visibility = Visibility.Visible;
        var layout = new DockPanel { Margin = new Thickness(24) };
        var card = new Border { Child = layout, CornerRadius = new CornerRadius(18) }; card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); EditorHost.Content = card;
        var footer = new StackPanel(); DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap }; error.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); footer.Children.Add(error);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; footer.Children.Add(actions);
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        var name = new TextBox { Height = 40 };
        if (folder == null) { Label(header, "FolderName"); header.Children.Add(name); System.Windows.Automation.AutomationProperties.SetName(name, L["FolderName"]); }
        else header.Children.Add(new TextBlock { Text = folder.Name, FontSize = 20, FontWeight = FontWeights.SemiBold });
        Label(header, "SelectShortcuts"); Label(header, "MoveNote");
        Label(header, "Search");
        var search = new TextBox { Height = 40 }; System.Windows.Automation.AutomationProperties.SetName(search, L["Search"]); header.Children.Add(search);
        var view = new ListCollectionView(choices);
        search.TextChanged += (_, _) => view.Filter = value => ((FolderChoice)value).Label.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase);
        var checkbox = new FrameworkElementFactory(typeof(CheckBox));
        checkbox.SetBinding(CheckBox.ContentProperty, new Binding(nameof(FolderChoice.Label)));
        checkbox.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(FolderChoice.Selected)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var list = new ListBox { ItemsSource = view, ItemTemplate = new DataTemplate { VisualTree = checkbox } }; layout.Children.Add(list);
        editorIsDirty = () => !string.IsNullOrWhiteSpace(name.Text) || choices.Any(c => c.Selected);
        void Back() { editorIsDirty = null; ShowPage(folder == null ? "Categories" : "Folder", folder?.Id); }
        Button(actions, "Save", () =>
        {
            try
            {
                var ids = choices.Where(c => c.Selected).Select(c => c.Id).ToArray();
                var destination = folder ?? repository.CreateFolder(name.Text, ids);
                if (folder != null) repository.MoveToFolder(ids, folder.Id);
                vm.Reload(); editorIsDirty = null; ShowPage("Folder", destination.Id);
            }
            catch (Exception ex) { error.Text = ErrorText(ex); }
        });
        Button(actions, "Cancel", Back);
        if (folder == null) name.Loaded += (_, _) => name.Focus(); else search.Loaded += (_, _) => search.Focus();
        Motion.Reveal(EditorHost);
    }
}
