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
        ShowFolderPicker((FrameworkElement)sender,vm.MarkedIds,null);
    }
}
