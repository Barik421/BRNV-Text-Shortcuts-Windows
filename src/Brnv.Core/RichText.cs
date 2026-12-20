using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Brnv.Core;

[Flags]
public enum Emphasis { Plain = 0, Bold = 1, Italic = 2, Underline = 4, Highlight = 8 }
public enum Alignment { Left, Center, Right }
public readonly record struct FormatSpan(int Start, int Length, Emphasis Style, Alignment Align);

public static class RichText
{
    public static bool Valid(string text, FormatSpan[]? spans)
    {
        if (spans == null) return false;
        int end = 0;
        foreach (var s in spans)
        {
            if (s.Start < end || s.Length <= 0 || s.Start > text.Length - s.Length ||
                (uint)s.Style > 15 || (uint)s.Align > 2 || char.IsLowSurrogate(text[s.Start]) ||
                char.IsHighSurrogate(text[s.Start+s.Length-1])) return false;
            end = s.Start + s.Length;
        }
        return true;
    }

    // Offsets refer to the displayed template, before custom field definitions are packed.
    public static FormatSpan[] Expand(string source, FormatSpan[] spans, IReadOnlyDictionary<string,string> answers, DateTime now)
    {
        if (spans.Length == 0 || !source.Contains('⟦')) return spans;
        var edits = Regex.Matches(source, @"⟦(?:name|amount|date|time|clipboard|cursor|\?[^⟦⟧|]+)⟧")
            .Select(m => (m.Index, m.Length, Size: m.Value == ShortcutTemplate.Cursor ? 0 :
                ShortcutTemplate.Render(m.Value, answers, now).Length)).ToArray();
        int i = 0, delta = 0;
        int Map(int offset)
        {
            while (i < edits.Length && edits[i].Index + edits[i].Length <= offset)
            {
                delta += edits[i].Size - edits[i].Length;
                i++;
            }
            return i < edits.Length && edits[i].Index < offset
                ? edits[i].Index + delta + edits[i].Size : offset + delta;
        }
        var result = new List<FormatSpan>();
        foreach (var s in spans)
        {
            var start = Map(s.Start);
            var length = Map(s.Start + s.Length) - start;
            if (length > 0) result.Add(s with { Start = start, Length = length });
        }
        return result.ToArray();
    }

    public static IEnumerable<FormatSpan> Segments(string text, FormatSpan[] spans)
    {
        var offset = 0;
        foreach (var span in spans)
        {
            if (offset < span.Start) yield return new(offset, span.Start - offset, 0, 0);
            yield return span;
            offset = span.Start + span.Length;
        }
        if (offset < text.Length) yield return new(offset, text.Length-offset, 0, 0);
    }

    public static Alignment LastParagraphAlignment(string text, FormatSpan[] spans)
    {
        var start = text.LastIndexOf('\n') + 1;
        return spans.FirstOrDefault(s => s.Start <= start && s.Start + s.Length > start).Align;
    }

    public static string ClipboardHtml(string text, FormatSpan[] spans, bool inlineEnd = false)
    {
        const string header = "Version:1.0\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string prefix = "<html><body><!--StartFragment-->";
        var suffix = "<!--EndFragment-->" + (inlineEnd ? "</div>" : "") + "</body></html>";
        var html = new StringBuilder();
        bool newLine = true;
        foreach (var s in Segments(text, spans))
        {
            var css = new StringBuilder("white-space:pre-wrap;");
            if (s.Style.HasFlag(Emphasis.Bold)) css.Append("font-weight:bold;");
            if (s.Style.HasFlag(Emphasis.Italic)) css.Append("font-style:italic;");
            if (s.Style.HasFlag(Emphasis.Underline)) css.Append("text-decoration:underline;");
            if (s.Style.HasFlag(Emphasis.Highlight)) css.Append("background-color:#ffe78a;color:#202020;");
            var parts = text.Substring(s.Start,s.Length).Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            for (int j=0; j<parts.Length; j++)
            {
                if (j == parts.Length-1 && parts[j].Length == 0 && s.Start+s.Length < text.Length) break;
                if (newLine) html.Append("<div style=\"text-align:").Append(s.Align.ToString().ToLowerInvariant()).Append("\">");
                if (parts[j].Length > 0)
                    html.Append("<span style=\"").Append(css).Append("\">").Append(WebUtility.HtmlEncode(parts[j])).Append("</span>");
                else if (newLine && (j < parts.Length-1 || s.Start+s.Length == text.Length)) html.Append("<br>");
                newLine = j < parts.Length-1;
                if (newLine) html.Append("</div>");
            }
        }
        if (!inlineEnd) html.Append("</div>");
        int start = string.Format(header,0,0,0,0).Length;
        int fragment = start + prefix.Length;
        int end = fragment + Encoding.UTF8.GetByteCount(html.ToString());
        return string.Format(header,start,end+suffix.Length,fragment,end) + prefix + html + suffix;
    }
}
