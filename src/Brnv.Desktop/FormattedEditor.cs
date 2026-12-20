using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Brnv.Core;

namespace Brnv.Desktop;

internal sealed class FormattedEditor : RichTextBox
{
    internal static readonly Brush Marker = new SolidColorBrush(Color.FromRgb(255,231,138));
    internal static string Normalize(string value) => value.Replace("\r\n","\n").Replace('\r','\n');
    private string? cachedText;
    public event Action? ContentSettled;
    public string Text
    {
        get
        {
            if (cachedText != null) return cachedText;
            var raw = Normalize(new TextRange(Document.ContentStart, Document.ContentEnd).Text);
            return cachedText = raw.EndsWith('\n') ? raw[..^1] : raw;
        }
    }

    public FormattedEditor(string source, FormatSpan[] spans) : base(Build(Normalize(source), spans))
    {
        AcceptsReturn = true;
        // Keep Tab available for keyboard navigation between editor controls.
        AcceptsTab = false;
        IsInactiveSelectionHighlightEnabled = true;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        IsDocumentEnabled = false;
        // Never load arbitrary XAML, embedded controls or images into a shortcut.
        DataObject.AddPastingHandler(this, PasteSupported);
        AllowDrop = false;
        // Keep save and selection immediate, but batch full-document preview and hint updates.
        var idle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(130) };
        idle.Tick += (_, _) => { idle.Stop(); ContentSettled?.Invoke(); };
        Unloaded += (_, _) => idle.Stop();
        TextChanged += (_, _) =>
        {
            cachedFormat = null;
            cachedText = null;
            idle.Stop();
            if (IsLoaded && ContentSettled != null) idle.Start();
        };
    }

    internal bool PlainOnly { get; set; }
    private void PasteSupported(object sender, DataObjectPastingEventArgs e)
    {
        var data = e.SourceDataObject;
        if (!data.GetDataPresent(DataFormats.UnicodeText)) { e.CancelCommand(); return; }
        e.FormatToApply = DataFormats.UnicodeText;
        if (PlainOnly || System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift)) return;
        if (data.GetData(DataFormats.UnicodeText) is not string value) return;
        var plain = Normalize(value);
        var spans = ReadFormatting(data, plain);
        if (spans.Length == 0) return;
        e.CancelCommand();
        InsertFormatted(plain, spans);
    }

    internal static FormatSpan[] ReadFormatting(IDataObject data, string plain)
    {
        try
        {
            if (data.GetData(DataFormats.Html, false) is string html)
            {
                var styles = ClipboardFormatting.FromHtml(html, plain);
                if (styles.Length > 0) return styles;
            }
            if (data.GetData(DataFormats.Rtf, false) is not string rtf || rtf.Length > 8_000_000 ||
                rtf.Contains(@"\object", StringComparison.OrdinalIgnoreCase) ||
                rtf.Contains(@"\pict", StringComparison.OrdinalIgnoreCase)) return [];
            var temp = new FormattedEditor("", []);
            using var stream = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(rtf));
            new TextRange(temp.Document.ContentStart, temp.Document.ContentEnd).Load(stream, DataFormats.Rtf);
            if (temp.Document.Blocks.Any(b => b is not Paragraph)) return [];
            return ClipboardFormatting.Map(temp.Text, temp.Capture(), plain);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return []; }
    }

    internal void InsertFormatted(string plain, FormatSpan[] spans)
    {
        using var change = DeclareChangeBlock();
        var start = Normalize(new TextRange(Document.ContentStart, Selection.Start).Text).Length;
        Selection.Text = plain.ReplaceLineEndings("\r\n");
        var end = Selection.End;
        var runs = Runs().ToArray();
        int j = 0;
        var ranges = new List<(TextRange Range, FormatSpan Span)>();
        foreach (var s in RichText.Segments(plain, spans))
        {
            int left = start+s.Start, right = left+s.Length;
            while (j < runs.Length && runs[j].Offset + runs[j].Length <= left) j++;
            for (int k = j; k < runs.Length && runs[k].Offset < right; k++)
            {
                var (at, offset, length) = runs[k];
                ranges.Add((new TextRange(at.GetPositionAtOffset(Math.Max(0,left-offset)),
                    at.GetPositionAtOffset(Math.Min(length,right-offset))),s));
            }
        }
        foreach (var (range,s) in ranges)
        {
            range.ClearAllProperties();
            if (s.Style.HasFlag(Emphasis.Bold)) range.ApplyPropertyValue(TextElement.FontWeightProperty, FontWeights.Bold);
            if (s.Style.HasFlag(Emphasis.Italic)) range.ApplyPropertyValue(TextElement.FontStyleProperty, FontStyles.Italic);
            if (s.Style.HasFlag(Emphasis.Underline)) range.ApplyPropertyValue(Inline.TextDecorationsProperty, TextDecorations.Underline);
            if (s.Style.HasFlag(Emphasis.Highlight))
            {
                range.ApplyPropertyValue(TextElement.BackgroundProperty, Marker);
                range.ApplyPropertyValue(TextElement.ForegroundProperty, Brushes.Black);
            }
            if (s.Align != Alignment.Left)
                range.ApplyPropertyValue(Paragraph.TextAlignmentProperty,
                    s.Align == Alignment.Center ? TextAlignment.Center : TextAlignment.Right);
        }
        Selection.Select(end, end);
    }

    public static FlowDocument Build(string text, FormatSpan[] spans)
    {
        var doc = new FlowDocument { PagePadding = new Thickness(0) };
        var paragraph = new Paragraph { Margin = new Thickness(0) };
        doc.Blocks.Add(paragraph);
        foreach (var s in RichText.Segments(text, spans))
        {
            var parts = text.Substring(s.Start,s.Length).Split('\n');
            for (int i=0; i<parts.Length; i++)
            {
                if (i>0)
                {
                    paragraph = new Paragraph { Margin = new Thickness(0) };
                    doc.Blocks.Add(paragraph);
                }
                if (parts[i].Length == 0) continue;
                paragraph.TextAlignment = s.Align switch
                {
                    Alignment.Center => TextAlignment.Center, Alignment.Right => TextAlignment.Right, _ => TextAlignment.Left
                };
                var run = new Run(parts[i].TrimEnd('\r'));
                if (s.Style.HasFlag(Emphasis.Bold)) run.FontWeight = FontWeights.Bold;
                if (s.Style.HasFlag(Emphasis.Italic)) run.FontStyle = FontStyles.Italic;
                if (s.Style.HasFlag(Emphasis.Underline)) run.TextDecorations = TextDecorations.Underline;
                if (s.Style.HasFlag(Emphasis.Highlight)) { run.Background = Marker; run.Foreground = Brushes.Black; }
                paragraph.Inlines.Add(run);
            }
        }
        return doc;
    }

    public static string Rtf(string text, FormatSpan[] spans)
    {
        var doc = Build(text, spans);
        using var buffer = new MemoryStream();
        new TextRange(doc.ContentStart, doc.ContentEnd).Save(buffer, DataFormats.Rtf);
        return System.Text.Encoding.ASCII.GetString(buffer.ToArray());
    }

    private IEnumerable<(TextPointer At, int Offset, int Length)> Runs()
    {
        int offset = 0;
        for (var p = Document.ContentStart; p != null; p = p.GetNextContextPosition(LogicalDirection.Forward))
        {
            var kind = p.GetPointerContext(LogicalDirection.Forward);
            if (kind == TextPointerContext.ElementEnd && p.Parent is Paragraph or LineBreak) offset++;
            if (kind != TextPointerContext.Text) continue;
            var count = p.GetTextRunLength(LogicalDirection.Forward);
            yield return (p,offset,count);
            offset += count;
        }
    }

    private FormatSpan[]? cachedFormat;

    public FormatSpan[] Capture()
    {
        if (cachedFormat != null) return cachedFormat;
        var spans = new List<FormatSpan>();
        foreach (var (p,start,count) in Runs())
        {
            if (p.Parent is not Run r) continue;
            var style = Emphasis.Plain;
            if (r.FontWeight.ToOpenTypeWeight() >= 600) style |= Emphasis.Bold;
            if (r.FontStyle == FontStyles.Italic) style |= Emphasis.Italic;
            for (Inline? inline = r; inline != null; inline = inline.Parent as Inline)
            {
                if (inline.TextDecorations?.Any(x=>x.Location == TextDecorationLocation.Underline) == true) style |= Emphasis.Underline;
                if (inline.Background is SolidColorBrush b && b.Color.A > 0) style |= Emphasis.Highlight;
            }
            var align = p.Paragraph?.TextAlignment switch
            {
                TextAlignment.Center => Alignment.Center, TextAlignment.Right => Alignment.Right, _ => Alignment.Left
            };
            if (style != 0 || align != 0) spans.Add(new(start,count,style,align));
        }
        return cachedFormat = spans.ToArray();
    }

    public void ReplaceMarker(string marker, string replacement)
    {
        var text = Text;
        var runs = Runs().ToArray();
        var ranges = new List<TextRange>();
        int j = 0;
        for (int i=text.IndexOf(marker,StringComparison.Ordinal); i>=0; i=text.IndexOf(marker,i+marker.Length,StringComparison.Ordinal))
        {
            while (j < runs.Length && runs[j].Offset + runs[j].Length <= i) j++;
            if (j == runs.Length) break;
            var start = runs[j].At.GetPositionAtOffset(i-runs[j].Offset);
            while (j < runs.Length && runs[j].Offset + runs[j].Length < i+marker.Length) j++;
            if (j == runs.Length) break;
            ranges.Add(new TextRange(start,runs[j].At.GetPositionAtOffset(i+marker.Length-runs[j].Offset)));
        }
        foreach (var range in ranges.AsEnumerable().Reverse()) range.Text = replacement;
    }
}
