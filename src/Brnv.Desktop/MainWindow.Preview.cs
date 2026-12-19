using System.Windows;

using System.Windows.Controls;
using System.Windows.Documents;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void AddTemplatePreview(Grid editor, FormattedEditor source, Button toggle, Dictionary<string, TemplateField> custom)
    {
        var body = new StackPanel();
        var card = new Border
        {
            Child = body, Visibility = Visibility.Collapsed, CornerRadius = new CornerRadius(12),
            Margin = new Thickness(0, 6, 0, 6), Padding = new Thickness(12)
        };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        card.BorderThickness = new Thickness(1);
        editor.Children.Add(card);
        void ArrangePreview()
        {
            bool beside = editor.ActualWidth >= 740 && card.Visibility == Visibility.Visible;
            editor.ColumnDefinitions[1].Width = beside ? new GridLength(1,GridUnitType.Star) : new GridLength(0);
            Grid.SetColumn(card,beside ? 1 : 0);
            Grid.SetRow(card,beside ? 0 : 1);
            card.Margin = beside ? new Thickness(12,0,0,0) : new Thickness(0,8,0,0);
        }
        editor.SizeChanged += (_,e)=> { if(e.WidthChanged) ArrangePreview(); };
        var answers = new Dictionary<string, string> { ["name"] = L["ExampleName"], ["amount"] = "100", ["clipboard"] = "ABC-12345" };
        var caption = SettingsHint(body, "PreviewExample");
        caption.Margin = new Thickness(0, 0, 0, 4);
        var output = new RichTextBox { IsReadOnly = true, Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        output.SetBinding(MaxHeightProperty,new System.Windows.Data.Binding(nameof(ActualHeight)) { Source=source });
        output.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        body.Children.Add(output);

        void Render()
        {
            if (card.Visibility != Visibility.Visible) return;
            foreach (var key in ShortcutTemplate.Questions(source.Text).Where(k => k.StartsWith('?') ))
                answers[key] = custom.GetValueOrDefault(key)?.Example ?? key[1..];
            var now = DateTime.Now;
            var template = source.Text;
            var result = ShortcutTemplate.Preview(template, answers, now);
            var formats = RichText.Expand(template, source.Capture(), answers, now);
            var doc = FormattedEditor.Build(result.Text, formats);
            output.Document = doc;
            if (result.Caret is int at)
            {
                var caret = new Run("│") { FontWeight = FontWeights.Bold };
                caret.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                foreach (Paragraph p in doc.Blocks)
                {
                    var length = new TextRange(p.ContentStart, p.ContentEnd).Text.Length;
                    if (at > length) { at -= length + 1; continue; }
                    foreach (Run run in p.Inlines.ToArray())
                    {
                        if (at > run.Text.Length) { at -= run.Text.Length; continue; }
                        var tail = run.Text[at..];
                        run.Text = run.Text[..at];
                        p.Inlines.InsertAfter(run, caret);
                        p.Inlines.InsertAfter(caret, new Run(tail) { FontWeight = run.FontWeight, FontStyle = run.FontStyle,
                            TextDecorations = run.TextDecorations, Background = run.Background, Foreground = run.Foreground });
                        return;
                    }
                    p.Inlines.Add(caret);
                    break;
                }
            }
        }

        void Update(bool open)
        {
            var available = ShortcutTemplate.HasFields(source.Text) || source.Capture().Length > 0;
            toggle.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            card.Visibility = available && open ? Visibility.Visible : Visibility.Collapsed;
            ArrangePreview();
            toggle.Content = L[available && open ? "HidePreview" : "ShowPreview"];
            Render();
        }
        toggle.Click += (_, _) =>
        {
            Update(card.Visibility != Visibility.Visible);
            if (card.Visibility == Visibility.Visible)
            {
                Motion.Reveal(card);
                if (Grid.GetRow(card)==1) card.BringIntoView();
            }
        };
        source.ContentSettled += () => Update(card.Visibility == Visibility.Visible);
        Update(false);
    }
}
