using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Brnv.Core;

// Read only text and supported styles. Never instantiate a browser or resolve URLs.
public static class ClipboardFormatting
{
    private readonly record struct State(string Tag, Emphasis Style, Alignment Align, bool Hidden);
    private static readonly Regex Tokens = new("""<!--.*?-->|<(/?)([a-zA-Z][\w:-]*)\b((?:[^'">]|"[^"]*"|'[^']*')*)>|[^<]+|<""",
        RegexOptions.Singleline, TimeSpan.FromMilliseconds(250));
    private static readonly Regex Attributes = new("""(?:^|\s)(style|align)\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+))""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static FormatSpan[] FromHtml(string html, string plain)
    {
        if (html.Length > 8_000_000 || plain.Length == 0) return [];
        var start = html.IndexOf("<!--StartFragment-->", StringComparison.OrdinalIgnoreCase);
        var end = html.IndexOf("<!--EndFragment-->", StringComparison.OrdinalIgnoreCase);
        // Keep ancestor styles when a browser copies only part of a paragraph.
        var body = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        if (body < 0) body = Math.Max(0,html.IndexOf('<'));
        var stack = new Stack<State>();
        var spans = new List<FormatSpan>();
        var text = new StringBuilder();
        var state = new State("",0,0,false);
        try
        {
            foreach (Match m in Tokens.Matches(html, body))
            {
                if (end >= 0 && m.Index >= end) break;
                if (!m.Groups[2].Success)
                {
                    if (state.Hidden || m.Index < start || m.Value.StartsWith("<!--",StringComparison.Ordinal)) continue;
                    var value = WebUtility.HtmlDecode(m.Value);
                    if (state.Style != 0 || state.Align != 0)
                        spans.Add(new(text.Length, value.Length, state.Style, state.Align));
                    text.Append(value);
                    if (spans.Count > 50000) return [];
                    continue;
                }
                var tag = m.Groups[2].Value.ToLowerInvariant();
                if (tag is "br" or "img" or "meta" or "hr" or "input" or "link" or "wbr" or "col" or "source" or "area" or "base") continue;
                if (m.Groups[1].Length > 0)
                {
                    if (state.Tag != tag && !stack.Any(x => x.Tag == tag)) continue;
                    while (stack.Count > 0 && state.Tag != tag) state = stack.Pop();
                    if (stack.Count > 0) state = stack.Pop();
                    continue;
                }
                var attrs = m.Groups[3].Value;
                if (attrs.TrimEnd().EndsWith('/')) continue;
                if (stack.Count >= 128) return [];
                stack.Push(state);
                var style = state.Style | (tag switch
                {
                    "strong" or "b" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => Emphasis.Bold,
                    "em" or "i" => Emphasis.Italic, "u" or "ins" => Emphasis.Underline,
                    "mark" => Emphasis.Highlight, _ => Emphasis.Plain
                });
                var align = tag == "center" ? Alignment.Center : state.Align;
                var hidden = state.Hidden || tag is "head" or "style" or "script" or "template" or "noscript";
                foreach (Match attr in Attributes.Matches(attrs))
                {
                    var value = (attr.Groups[2].Value + attr.Groups[3].Value + attr.Groups[4].Value).ToLowerInvariant();
                    if (attr.Groups[1].Value.Equals("align",StringComparison.OrdinalIgnoreCase)) value = "text-align:" + value;
                    foreach (var declaration in value.Split(';'))
                    {
                        var pair = declaration.Split(':',2);
                        if (pair.Length < 2) continue;
                        var v = pair[1].Replace("!important","").Trim();
                        switch (pair[0].Trim())
                        {
                            case "font-weight":
                                if (v is "bold" or "bolder" || int.TryParse(v,out int weight) && weight >= 600) style |= Emphasis.Bold;
                                else if (v is "normal" or "400") style &= ~Emphasis.Bold;
                                break;
                            case "font-style":
                                if (v is "italic" or "oblique") style |= Emphasis.Italic;
                                else if (v == "normal") style &= ~Emphasis.Italic;
                                break;
                            case "text-decoration" or "text-decoration-line":
                                if (v.Contains("underline")) style |= Emphasis.Underline;
                                break;
                            case "background" or "background-color":
                                if (tag is "span" or "mark" or "font" && v is not ("none" or "transparent" or "white" or "#fff" or "#ffffff" or "rgb(255, 255, 255)" or "rgba(0, 0, 0, 0)"))
                                    style |= Emphasis.Highlight;
                                break;
                            case "text-align":
                                align = v switch { "center" => Alignment.Center, "right" or "end" => Alignment.Right, _ => Alignment.Left };
                                break;
                            case "display" when v == "none": hidden = true; break;
                        }
                    }
                }
                state = new(tag, style, align, hidden);
            }
        }
        catch (RegexMatchTimeoutException) { return []; }
        return Map(text.ToString(), spans, plain);
    }

    // The clipboard's Unicode rendition is authoritative for line breaks, tabs and spaces.
    public static FormatSpan[] Map(string source, IReadOnlyList<FormatSpan> spans, string plain)
    {
        if (spans.Count == 0) return [];
        int cursor = 0, index = 0;
        var result = new List<FormatSpan>();
        for (int i=0; i<source.Length; i++)
        {
            if (char.IsWhiteSpace(source[i])) continue;
            while (cursor < plain.Length && char.IsWhiteSpace(plain[cursor])) cursor++;
            if (cursor >= plain.Length || plain[cursor] != source[i]) return [];
            while (index < spans.Count && spans[index].Start + spans[index].Length <= i) index++;
            if (index < spans.Count && spans[index].Start <= i)
            {
                var s = spans[index];
                if (result.Count > 0 && result[^1] is var last && last.Style == s.Style && last.Align == s.Align &&
                    plain.AsSpan(last.Start+last.Length, cursor-last.Start-last.Length) is var gap &&
                    gap.Trim().IsEmpty && !gap.Contains('\n'))
                    result[^1] = last with { Length = cursor-last.Start+1 };
                else result.Add(new(cursor,1,s.Style,s.Align));
            }
            cursor++;
        }
        if (!plain.AsSpan(cursor).Trim().IsEmpty) return [];
        var mapped = result.ToArray();
        return RichText.Valid(plain,mapped) ? mapped : [];
    }
}
