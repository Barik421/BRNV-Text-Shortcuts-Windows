using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void ToggleSelectionMode(object sender, RoutedEventArgs e) => vm.IsSelecting = !vm.IsSelecting;
    private void SelectAllShortcuts(object sender, RoutedEventArgs e) { vm.IsSelecting = true; vm.MarkAll(true); }
    private void ClearShortcutSelection(object sender, RoutedEventArgs e) => vm.MarkAll(false);
    private void DeleteSelectedShortcuts(object sender, RoutedEventArgs e)
    {
        if (!vm.HasMarked) return;
        if (MessageBox.Show(this, string.Format(L["ConfirmDeleteSelected"], vm.MarkedCount), L["Confirm"],
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            Run(vm.DeleteMarked);
    }
    private void MoveSelectedShortcuts(object sender, RoutedEventArgs e)
    {
        if (!vm.HasMarked) return;
        var ids = vm.MarkedIds;
        var menu = new ContextMenu { PlacementTarget = (FrameworkElement)sender };
        foreach (var folder in vm.Categories)
        {
            var item = new MenuItem { Header = folder.Name, Icon = Brnv.Desktop.Icon.Create("Folder") };
            item.Click += (_, _) => Run(() =>
            {
                repository.MoveToFolder(ids, folder.Id == Guid.Empty ? null : folder.Id);
                vm.MarkAll(false); vm.Reload();
            });
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
