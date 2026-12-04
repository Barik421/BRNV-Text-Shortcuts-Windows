using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Brnv.Core;
using Microsoft.Win32;
using Validation = Brnv.Core.Validation;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void ImportShortcuts()
    {
        var dialog = new OpenFileDialog { Filter = "JSON / CSV|*.json;*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            if (new FileInfo(dialog.FileName).Length > 20_000_000) throw new ValidationException("InvalidArchive");
            string content;
            try { content = File.ReadAllText(dialog.FileName, new UTF8Encoding(false, true)); }
            catch (DecoderFallbackException) { throw new ValidationException("UnsupportedImport"); }
            PreviewImport(ShortcutExchange.Read(content, Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase)));
        });
    }
    private void ExportShortcuts()
    {
        var dialog = new SaveFileDialog { Filter = "BRNV JSON|*.json|CSV|*.csv", DefaultExt = ".json", AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            var csv = Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);
            File.WriteAllText(dialog.FileName, csv ? ShortcutExchange.ExportCsv(repository.Shortcuts(), repository.Categories()) : repository.Export(), new UTF8Encoding(csv));
        });
    }
    private void PreviewImport(ImportPreview preview)
    {
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) return;
        vm.Section = "Editor"; editorTitle = "Import"; UpdateLabels(); Subtitle.Visibility = Visibility.Collapsed; SelectNavigation("Settings");
        Library.Visibility = Other.Visibility = Visibility.Collapsed; EditorHost.Visibility = Visibility.Visible;
        var layout = new DockPanel(); EditorHost.Content = layout;
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        header.Children.Add(new TextBlock { Text = string.Format(L["ImportCount"], preview.Native?.Shortcuts.Count ?? preview.Rows.Count), FontSize = 20, Margin = new Thickness(0, 0, 0, 10) });
        Label(header, "ImportReview");
        if (preview.FormattingRemoved) Label(header, "ImportFormatting");
        if (preview.TemplatesPresent) Label(header, "ImportTemplates");
        var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(footer, Dock.Bottom); layout.Children.Add(footer);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap }; error.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); footer.Children.Add(error);
        var actions = new WrapPanel(); footer.Children.Add(actions);
        editorIsDirty = () => true;
        Button(actions, "Import", () =>
        {
            try
            {
                for (var i = 0; i < preview.Rows.Count; i++)
                {
                    var row = preview.Rows[i]; if (!row.Included) continue;
                    try { Validation.Shortcut(new Shortcut { Name = string.IsNullOrWhiteSpace(row.Name) ? row.Trigger : row.Name, Trigger = row.Trigger, Text = row.Text }, []); }
                    catch (ValidationException ex) { error.Text = string.Format(L["ImportRowError"], i + 1, L[ex.Message]); return; }
                }
                var archive = preview.Prepare(repository.Categories());
                var combined = repository.Shortcuts().Concat(archive.Shortcuts).GroupBy(s => s.Id).Select(g => g.Last());
                if (!vm.Preferences.DelimiterMode && TriggerMatcher.HasOverlap(combined)) throw new ValidationException("Overlap");
                repository.Import(JsonSerializer.Serialize(archive)); vm.Reload(); editorIsDirty = null; ShowPage("All");
                MessageBox.Show(this, L["Done"], Title);
            }
            catch (Exception ex) { error.Text = ErrorText(ex); }
        });
        Button(actions, "Cancel", () => { editorIsDirty = null; ShowPage("Settings"); });
        if (preview.Native != null) { Label(header, "NativeImportNote"); return; }
        var body = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) }); body.ColumnDefinitions.Add(new ColumnDefinition()); layout.Children.Add(body);
        var list = new ListBox { Margin = new Thickness(0, 0, 16, 0) }; body.Children.Add(list);
        var detail = new StackPanel { Margin = new Thickness(4, 0, 12, 0) };
        var scroll = new ScrollViewer { Content = detail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetColumn(scroll, 1); body.Children.Add(scroll);
        for (var i = 0; i < preview.Rows.Count; i++) list.Items.Add(new ListBoxItem { Content = $"{i + 1}. {preview.Rows[i].Name}", Tag = preview.Rows[i] });
        list.SelectionChanged += (_, _) =>
        {
            detail.Children.Clear(); if (list.SelectedItem is not ListBoxItem { Tag: ImportRow row } item) return;
            Check(detail, "IncludeImport", row, nameof(row.Included));
            var name = Field(detail, "Name", row, nameof(row.Name)); name.TextChanged += (_, _) => item.Content = $"{list.Items.IndexOf(item) + 1}. {name.Text}";
            Field(detail, "Trigger", row, nameof(row.Trigger));
            var text = Field(detail, "Text", row, nameof(row.Text)); text.AcceptsReturn = true; text.Height = 160; text.TextWrapping = TextWrapping.Wrap; text.VerticalContentAlignment = VerticalAlignment.Top; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            Field(detail, "FolderName", row, nameof(row.Folder));
            Check(detail, "Enabled", row, nameof(row.Enabled)); Check(detail, "Favorite", row, nameof(row.Favorite));
        };
        list.SelectedIndex = 0; Motion.Reveal(EditorHost);
    }
}
