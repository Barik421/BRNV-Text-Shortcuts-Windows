using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void BuildTrash()
    {
        var items = repository.Trash();
        if (items.Count == 0) SettingsHint(Page, "TrashEmpty");
        foreach (var item in items)
        {
            var row = new DockPanel();
            var card = new Border { Child = row, Padding = new Thickness(16, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(14) };
            card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            Page.Children.Add(card);
            var restore = new Button { Content = L["TrashRestore"], Margin = new Thickness(12, 0, 0, 0),
                MinHeight = 34, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(12, 5, 12, 5) };
            DockPanel.SetDock(restore, Dock.Right);
            row.Children.Add(restore);
            restore.Click += (_, _) => Run(() =>
            {
                repository.RestoreItem(item);
                vm.Reload();
                ShowPage("Trash");
            });
            var icon = Brnv.Desktop.Icon.Create(item.IsFolder ? "Folder" : "Text", 20);
            icon.Margin = new Thickness(0, 0, 12, 0);
            row.Children.Add(icon);
            var details = new StackPanel();
            row.Children.Add(details);
            details.Children.Add(new TextBlock { Text = item.IsFolder ? item.Name : $"{item.Name} · {item.Trigger}",
                FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var expiry = SettingsHint(details, "TrashUntil");
            expiry.Text = string.Format(L["TrashUntil"], item.Expires.ToLocalTime().ToString("g"));
            expiry.Margin = new Thickness(0, 4, 0, 0);
        }
    }
}
