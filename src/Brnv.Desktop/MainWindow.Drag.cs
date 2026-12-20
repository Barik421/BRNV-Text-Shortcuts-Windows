using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private Guid? dragCandidate;
    private Point dragStart;
    private Guid[] dragging = [];
    private Border? highlightedFolder;
    private Guid? destination;

    private void RowPin(object sender, RoutedEventArgs e)
    {
        if (RowModel(sender) is { } item)
            Run(() => vm.Save(item with { Pinned = !item.Pinned }));
        e.Handled = true;
    }

    private void CardDragMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) { dragCandidate = null; return; }
        if (dragCandidate is not Guid id || dragging.Length != 0) return;
        var delta = e.GetPosition(this) - dragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        dragCandidate = null;
        e.Handled = true;
        Run(() =>
        {
            var marked = vm.MarkedIds;
            dragging = vm.IsSelecting && marked.Contains(id) ? marked : [id];
            destination = null;
            try
            {
                foreach (var folder in repository.Categories().Where(f=>vm.Access.Folders.Contains(f.Id)).Append(new Brnv.Core.Category(Guid.Empty, vm.L["None"])))
                {
                    var line = new DockPanel();
                    var icon = Brnv.Desktop.Icon.Create("Folder", 18);
                    icon.Margin = new Thickness(0, 0, 10, 0);
                    line.Children.Add(icon);
                    line.Children.Add(new TextBlock { Text = folder.Name, TextWrapping = TextWrapping.Wrap });
                    FolderTargets.Children.Add(new Border
                    {
                        Tag = folder.Id, Child = line, Padding = new Thickness(10, 12, 10, 12),
                        Margin = new Thickness(0, 2, 0, 2), CornerRadius = new CornerRadius(10),
                        BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent
                    });
                }
                FolderDropPanel.Visibility = Visibility.Visible;
                FolderScroll.ScrollToTop();
                // Only a marker leaves the window. Keep IDs and shortcut contents in process.
                var effect = DragDrop.DoDragDrop((ListBox)sender, new DataObject("BRNV.Move", "1"), DragDropEffects.Move);
                if (effect == DragDropEffects.Move && destination is Guid folderId)
                {
                    vm.Access.CheckFolder(folderId == Guid.Empty ? null : folderId);
                    repository.MoveToFolder(dragging, folderId == Guid.Empty ? null : folderId);
                    vm.MarkAll(false);
                    vm.Reload();
                }
            }
            finally
            {
                dragging = [];
                highlightedFolder = null;
                FolderDropPanel.Visibility = Visibility.Collapsed;
                FolderTargets.Children.Clear();
            }
        });
    }

    private Border? FolderAt(DragEventArgs e)
    {
        if (dragging.Length == 0) return null;
        var node = FolderTargets.InputHitTest(e.GetPosition(FolderTargets)) as DependencyObject;
        while (node is Visual && node != FolderTargets)
        {
            if (node is Border { Tag: Guid } target) return target;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    private void HighlightFolder(Border? target)
    {
        if (target == highlightedFolder) return;
        if (highlightedFolder != null)
        {
            highlightedFolder.BorderBrush = Brushes.Transparent;
            highlightedFolder.Background = Brushes.Transparent;
        }
        highlightedFolder = target;
        target?.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        target?.SetResourceReference(Border.BackgroundProperty, "MutedBrush");
    }

    private long nextScroll;
    private void FolderDragOver(object sender, DragEventArgs e)
    {
        var y = e.GetPosition(FolderScroll).Y;
        if (Environment.TickCount64 >= nextScroll)
        {
            if (y < 22) FolderScroll.LineUp();
            else if (y > FolderScroll.ActualHeight - 22) FolderScroll.LineDown();
            nextScroll = Environment.TickCount64 + 70;
        }
        HighlightFolder(FolderAt(e));
        e.Effects = highlightedFolder == null ? DragDropEffects.None : DragDropEffects.Move;
        e.Handled = true;
    }

    private void FolderDragLeave(object sender, DragEventArgs e) => HighlightFolder(null);

    private void FolderDrop(object sender, DragEventArgs e)
    {
        destination = FolderAt(e)?.Tag as Guid?;
        e.Effects = destination.HasValue ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }
}
