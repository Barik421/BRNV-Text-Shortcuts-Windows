using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private bool selectingFolders;
    private readonly HashSet<Guid> selectedFolders = [];
    private Action? updateFolderSelection;
    private void RefreshFolderSelectionPage() { Page.Children.Clear(); BuildCategories(); }
    private void BuildFolderSelectionToolbar()
    {
        var folders = repository.Categories(); selectedFolders.IntersectWith(folders.Select(f => f.Id));
        var header = new WrapPanel(); Page.Children.Add(header);
        void Add(Panel parent, string key, Action action)
        {
            var button = new Button { Content = L[key], Style = (Style)FindResource("SelectionToolbarButton") };
            button.Click += (_, _) => Run(action); parent.Children.Add(button);
        }
        Add(header, "NewCategory", () => FolderForm(null));
        Add(header, selectingFolders ? "Cancel" : "SelectMode", () => { selectingFolders = !selectingFolders; selectedFolders.Clear(); RefreshFolderSelectionPage(); });
        updateFolderSelection = null;
        if (!selectingFolders) return;
        var bar = new DockPanel { Margin = new Thickness(0, 8, 0, 8) }; Page.Children.Add(bar);
        var count = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(count, Dock.Right); bar.Children.Add(count);
        var actions = new WrapPanel(); bar.Children.Add(actions);
        Add(actions, "SelectAll", () => { selectedFolders.UnionWith(folders.Select(f => f.Id)); RefreshFolderSelectionPage(); });
        Add(actions, "ClearSelection", () => { selectedFolders.Clear(); RefreshFolderSelectionPage(); });
        void Finish() { selectedFolders.Clear(); vm.Reload(); RefreshFolderSelectionPage(); }
        Add(actions, "PinFolders", () => { repository.PinFolders(selectedFolders, true); Finish(); });
        Add(actions, "UnpinFolders", () => { repository.PinFolders(selectedFolders, false); Finish(); });
        Add(actions, "DeleteSelected", () =>
        {
            var ids = selectedFolders.ToArray(); if (ids.Length == 0) return;
            if (MessageBox.Show(this, string.Format(L["ConfirmDeleteFolders"], ids.Length), L["Confirm"], MessageBoxButton.YesNo,
                    MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            repository.DeleteFolders(ids); Finish();
        });
        updateFolderSelection = () =>
        {
            count.Text = string.Format(L["SelectedCount"], selectedFolders.Count);
            foreach (var button in actions.Children.OfType<Button>().Skip(1)) button.IsEnabled = selectedFolders.Count > 0;
        };
        updateFolderSelection();
    }
}
