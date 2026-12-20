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
    private Guid? importFolderId;
    private Guid? exportFolderId;
    private bool exchangeCsv;
    private void BuildExchangeControls(Panel panel, bool importing)
    {
        var exchangeFolderId = importing ? importFolderId : exportFolderId;
        var choices = new[] { new Category(Guid.Empty, L["All"]) }.Concat(repository.Categories().OrderBy(c => c.Name)).ToList();
        var folder = new ComboBox { ItemsSource = choices, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = exchangeFolderId ?? Guid.Empty };
        if (folder.SelectedIndex < 0) folder.SelectedIndex = 0;
        System.Windows.Automation.AutomationProperties.SetName(folder, L["ExchangeFolder"]);
        folder.MinWidth=0;
        folder.Width=218;
        SettingRow(panel,"Folder","ExchangeFolder",folder);
        folder.SelectionChanged += (_, _) =>
        {
            if (importing) importFolderId = SelectedFolder()?.Id;
            else exportFolderId = SelectedFolder()?.Id;
        };
        Category? SelectedFolder() => folder.SelectedItem is Category c && c.Id != Guid.Empty ? c : null;
        SettingsHint(panel, "ExchangeHelp");
        if (importing)
        {
            var actions=new WrapPanel();
            panel.Children.Add(actions);
            Button(actions, "Import", () => ImportFile(SelectedFolder()));
            Button(actions, "ShowWelcome", ShowWelcome);
            return;
        }
        var format = new ComboBox { ItemsSource = new[] { "JSON", "CSV" }, SelectedIndex = exchangeCsv ? 1 : 0 };
        System.Windows.Automation.AutomationProperties.SetName(format, L["ExchangeFormat"]);
        format.Width=218;
        SettingRow(panel,"Export","ExchangeFormat",format);
        format.SelectionChanged += (_, _) => exchangeCsv = format.SelectedIndex == 1;
        Button(panel, "Export", () => ExportFile(format.SelectedIndex == 1, SelectedFolder()));
    }
    private void ImportFile(Category? destination)
    {
        var dialog = new OpenFileDialog { Filter = $"{L["Import"]}|*.json;*.csv;*.alfredsnippets;*.plist" };
        if (dialog.ShowDialog(this) != true) return;
        Run(() => PreviewImport(ShortcutExchange.ReadFile(dialog.FileName), destination));
    }
    private void ExportFile(bool csv, Category? folder)
    {
        var dialog = new SaveFileDialog { Filter = csv ? "CSV|*.csv" : "BRNV JSON|*.json", DefaultExt = csv ? ".csv" : ".json", AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            var archive = folder == null ? new Archive(1, repository.Shortcuts().ToList(), repository.Categories().ToList())
                : ShortcutExchange.ExportFolder(repository.Shortcuts(), folder);
            File.WriteAllText(dialog.FileName, csv ? ShortcutExchange.ExportCsv(archive.Shortcuts, archive.Categories) : JsonSerializer.Serialize(archive), new UTF8Encoding(csv));
        });
    }
    private void PreviewImport(ImportPreview preview, Category? destination = null)
    {
        if (editorIsDirty?.Invoke() == true && !Confirm("DiscardDraft")) return;
        editorBack = () => ShowPage("Settings");
        vm.Section = "Editor"; editorTitle = "Import"; UpdateLabels(); Subtitle.Visibility = Visibility.Collapsed; SelectNavigation("Settings");
        Library.Visibility = Other.Visibility = Visibility.Collapsed; EditorHost.Visibility = Visibility.Visible;
        var layout = new DockPanel(); EditorHost.Content = layout;
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        header.Children.Add(new TextBlock { Text = string.Format(L["ImportCount"], preview.Native?.Shortcuts.Count ?? preview.Rows.Count), FontSize = 20, Margin = new Thickness(0, 0, 0, 10) });
        Label(header, "ImportReview");
        var skipped = preview.Rows.Count(row => !row.Included);
        if (skipped > 0)
        {
            var warning = new TextBlock { Text = string.Format(L["ImportSkipped"], skipped), TextWrapping = TextWrapping.Wrap };
            warning.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            header.Children.Add(warning);
        }
        if (destination != null) header.Children.Add(new TextBlock { Text = string.Format(L["ImportDestination"], destination.Name), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        if (preview.FormattingRemoved) Label(header, "ImportFormatting");
        if (!vm.Access.Advanced) SettingsHint(header,"PlanFree");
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
                    try { Validation.Shortcut(new Shortcut { Name = string.IsNullOrWhiteSpace(row.Name) ? row.Trigger : row.Name, Trigger = row.Trigger, Aliases = row.Aliases, Formatting = row.Formatting, Text = row.Text }, []); }
                    catch (ValidationException ex) { error.Text = string.Format(L["ImportRowError"], i + 1, L[ex.Message]); return; }
                }
                var archive = preview.Prepare(destination == null ? repository.Categories() : []);
                if (destination != null)
                {
                    // Validate the source before removing its folder structure.
                    using var validation = new Brnv.Storage.Repository(":memory:");
                    validation.Import(JsonSerializer.Serialize(archive));
                    archive = ShortcutExchange.IntoFolder(archive, destination);
                }
                var combined = repository.Shortcuts().Concat(archive.Shortcuts).GroupBy(s => s.Id).Select(g => g.Last());
                if (TriggerMatcher.Conflict(combined, vm.Preferences) is string conflict) throw new ValidationException(conflict);
                repository.Import(JsonSerializer.Serialize(archive)); vm.Reload(); editorIsDirty = null; ShowPage("Settings");
                MessageBox.Show(this, L["Done"], Title);
            }
            catch (Exception ex) { error.Text = ErrorText(ex); }
        });
        Button(actions, "Cancel", () => { editorIsDirty = null; ShowPage("Settings"); });
        if (preview.Native != null) { if (destination == null) Label(header, "NativeImportNote"); return; }
        var body = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) }); body.ColumnDefinitions.Add(new ColumnDefinition()); layout.Children.Add(body);
        var list = new ListBox { Margin = new Thickness(0, 0, 16, 0) }; body.Children.Add(list);
        var detail = new StackPanel { Margin = new Thickness(4, 0, 12, 0) };
        var scroll = new ScrollViewer { Content = detail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetColumn(scroll, 1); body.Children.Add(scroll);
        string Caption(int index, ImportRow row) =>
            $"{(row.Included ? "" : "⚠ ")}{index + 1}. {(string.IsNullOrWhiteSpace(row.Name) ? row.Trigger : row.Name)}";
        for (var i = 0; i < preview.Rows.Count; i++)
            list.Items.Add(new ListBoxItem { Content = Caption(i, preview.Rows[i]), Tag = preview.Rows[i] });
        list.SelectionChanged += (_, _) =>
        {
            detail.Children.Clear(); if (list.SelectedItem is not ListBoxItem { Tag: ImportRow row } item) return;
            var include = Check(detail, "IncludeImport", row, nameof(row.Included));
            void RefreshCaption() => item.Content = Caption(list.Items.IndexOf(item), row);
            include.Click += (_, _) => RefreshCaption();
            var name = Field(detail, "Name", row, nameof(row.Name)); name.TextChanged += (_, _) => RefreshCaption();
            Field(detail, "Trigger", row, nameof(row.Trigger));
            var text = Field(detail, "Text", row, nameof(row.Text)); text.AcceptsReturn = true; text.Height = 160; text.TextWrapping = TextWrapping.Wrap; text.VerticalContentAlignment = VerticalAlignment.Top; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            if (destination == null) Field(detail, "FolderName", row, nameof(row.Folder));
            Check(detail, "Enabled", row, nameof(row.Enabled)); Check(detail, "Favorite", row, nameof(row.Favorite));
        };
        list.SelectedIndex = skipped == 0 ? 0 : preview.Rows.FindIndex(r => !r.Included); Motion.Reveal(EditorHost);
    }
}
