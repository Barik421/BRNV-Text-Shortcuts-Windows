using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Brnv.Core;

public sealed class ImportRow
{
    public bool Included { get; set; } = true;
    public string Name { get; set; } = "";
    public string Trigger { get; set; } = "";
    public FormatSpan[] Formatting { get; set; } = [];
    public string[] Aliases { get; set; } = [];
    public string Text { get; set; } = "";
    public string Folder { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool Favorite { get; set; }
    public Guid? Id { get; set; }
}
public sealed record ImportPreview(Archive? Native, List<ImportRow> Rows, bool FormattingRemoved, bool TemplatesPresent)
{
    public Archive Prepare(IEnumerable<Category> existingFolders)
    {
        if (Native != null) return Native;
        var selected = Rows.Where(r => r.Included).ToArray();
        if (selected.Length == 0) throw new ValidationException("ImportEmpty");
        var folders = new Dictionary<string, Category>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in existingFolders.GroupBy(c => c.Name, StringComparer.Ordinal))
            if (group.Count() == 1) folders[group.Key] = group.Single();
            else ambiguous.Add(group.Key);
        var used = new Dictionary<Guid, Category>(); var shortcuts = new List<Shortcut>();
        foreach (var row in selected)
        {
            Guid? folderId = null;
            if (row.Folder.Length > 0)
            {
                if (ambiguous.Contains(row.Folder)) throw new ValidationException("ImportConflict");
                if (!folders.TryGetValue(row.Folder, out var folder))
                    folders[row.Folder] = folder = new(StableId("folder:" + row.Folder), row.Folder);
                folderId = folder.Id; used[folder.Id] = folder;
            }
            shortcuts.Add(new Shortcut { Id = row.Id ?? StableId("shortcut:" + row.Trigger), Name = string.IsNullOrWhiteSpace(row.Name) ? row.Trigger : row.Name,
                Trigger = row.Trigger, Aliases = row.Aliases, Formatting = row.Formatting, Text = row.Text, CategoryId = folderId, Enabled = row.Enabled, Favorite = row.Favorite });
        }
        var triggers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var shortcut in shortcuts)
        {
            Validation.Shortcut(shortcut, []);
            if (shortcut.Triggers().Any(t => !triggers.Add(t))) throw new ValidationException("DuplicateTrigger");
        }
        return new(1, shortcuts, used.Values.ToList());
    }
    private static Guid StableId(string value) => new(SHA256.HashData(Encoding.UTF8.GetBytes("BRNV.External.v1:" + value)).AsSpan(0, 16));
}

public static partial class ShortcutExchange
{
    public static Archive ExportFolder(IEnumerable<Shortcut> shortcuts, Category folder) =>
        new(1, shortcuts.Where(s => !s.Deleted && s.CategoryId == folder.Id).Select(s => s with { }).ToList(),
            [folder with { ParentId = null }]);

    public static Archive IntoFolder(Archive archive, Category destination) =>
        new(archive.SchemaVersion, archive.Shortcuts.Select(s => s with { CategoryId = destination.Id }).ToList(), [destination]);

    public static ImportPreview Read(string content, bool csv)
    {
        if (content.Length > 20_000_000) throw new ValidationException("InvalidArchive");
        content = content.TrimStart('\uFEFF');
        try { return csv ? ReadCsv(content) : ReadJson(content); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or RegexMatchTimeoutException)
        { throw new ValidationException("UnsupportedImport"); }
    }
    private static ImportPreview ReadJson(string content)
    {
        using var document = JsonDocument.Parse(content); var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            var entries = root.EnumerateArray().Select(item => new ImportRow
            {
                Name = Required(item, "name"), Text = Required(item, "text"),
                Trigger = item.TryGetProperty("keyword", out _) ? Required(item, "keyword") : ""
            }).ToList();
            return ExternalPreview(entries);
        }
        if (root.ValueKind != JsonValueKind.Object) throw new ValidationException("UnsupportedImport");
        if (root.TryGetProperty("SchemaVersion", out _))
        {
            var native = JsonSerializer.Deserialize<Archive>(content);
            if (native?.SchemaVersion != 1 || native.Shortcuts == null || native.Categories == null || native.Shortcuts.Any(s => s == null) || native.Categories.Any(c => c == null)) throw new ValidationException("InvalidArchive");
            return new(native, [], false, false);
        }
        if (!root.TryGetProperty("version", out var version) || version.GetInt32() != 7 ||
            !root.TryGetProperty("folders", out var folders) || folders.ValueKind != JsonValueKind.Array)
            throw new ValidationException("UnsupportedImport");
        var rows = new List<ImportRow>(); var formatting = false; var templates = false;
        foreach (var folder in folders.EnumerateArray())
        {
            var name = Required(folder, "name");
            if (!folder.TryGetProperty("snippets", out var snippets) || snippets.ValueKind != JsonValueKind.Array) throw new ValidationException("UnsupportedImport");
            foreach (var snippet in snippets.EnumerateArray())
            {
                var type = Required(snippet, "type");
                if (type is not ("text" or "html")) throw new ValidationException("UnsupportedImport");
                var text = Required(snippet, "text");
                if (type == "html") { formatting = true; if (text.Length == 0) text = PlainHtml(Required(snippet, "html")); }
                templates |= HasTemplates(text);
                rows.Add(new() { Name = Required(snippet, "name"), Trigger = Required(snippet, "shortcut"), Text = text, Folder = name });
            }
        }
        if (rows.Count == 0) throw new ValidationException("ImportEmpty");
        return new(null, rows, formatting, templates);
    }
    private static string Required(JsonElement element, string key)
    {
        if (!element.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String) throw new ValidationException("UnsupportedImport");
        return value.GetString()!;
    }
    private static bool HasTemplates(string text) => text.Contains("{{") || text.Contains("%fill") || text.Contains("%clipboard") || Regex.IsMatch(text, @"\{(?:[a-zA-Z][a-zA-Z0-9_]*[:=]|=|cursor\}|clipboard\}|end(?:if|repeat)\})", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    private static string PlainHtml(string html)
    {
        string Replace(string value, string pattern, string replacement) => Regex.Replace(value, pattern, replacement, RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
        var text = Replace(html, @"<(script|style)\b[^>]*>.*?</\1\s*>", "");
        text = Replace(text, @"<!--.*?-->", "");
        text = Replace(text, @"<br\s*/?>", "\n");
        text = Replace(text, @"</(?:p|div|li|tr|h[1-6])\s*>", "\n");
        text = Replace(text, @"</?[^>]+>", "");
        return WebUtility.HtmlDecode(text);
    }
    private static ImportPreview ReadCsv(string content)
    {
        var records = CsvRecords(content);
        if (records.Count == 0) throw new ValidationException("ImportEmpty");
        var headers = records[0].Select(s => s.Trim().ToLowerInvariant()).ToArray();
        var externalHtml = false;
        if (!headers.Contains("trigger"))
        {
            var schema = new[] { ("abbreviation", "snippet"), ("shortcut", "contents"),
                ("shortcut", "content"), ("shortcut", "text"), ("abbreviation", "content") }
                .FirstOrDefault(pair => headers.Contains(pair.Item1) && headers.Contains(pair.Item2));
            if (schema.Item1 != null)
            {
                externalHtml = schema.Item1 == "abbreviation";
                for (var i = 0; i < headers.Length; i++)
                {
                    if (headers[i] == schema.Item1) headers[i] = "trigger";
                    else if (headers[i] == schema.Item2) headers[i] = "text";
                    else if (headers[i] is "label" or "title") headers[i] = "name";
                    else if (headers[i] is "group" or "folder name") headers[i] = "folder";
                }
            }
        }
        var hasHeader = headers.Contains("trigger") && headers.Contains("text");
        if (hasHeader && headers.Distinct().Count() != headers.Length) throw new ValidationException("UnsupportedImport");
        var rows = new List<ImportRow>(); var formatting = false; var templates = false;
        foreach (var record in records.Skip(hasHeader ? 1 : 0))
        {
            if (hasHeader ? record.Length != headers.Length : record.Length is not (2 or 3)) throw new ValidationException("UnsupportedImport");
            string Get(string key, string fallback = "") { var index = Array.IndexOf(headers, key); return hasHeader && index >= 0 ? record[index] : fallback; }
            var trigger = hasHeader ? Get("trigger") : record[0];
            var text = hasHeader ? Get("text") : record[1];
            // Headered BRNV CSV contains literal text, including any intentional markup.
            if ((!hasHeader || externalHtml) && Regex.IsMatch(text, @"<(?:span|p|div|br|b|strong|i|em|a|ul|ol|li)\b", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
            { formatting = true; text = PlainHtml(text); }
            templates |= HasTemplates(text);
            bool Flag(string key, bool fallback) => Get(key) == "" ? fallback : bool.Parse(Get(key));
            rows.Add(new() { Name = Get("name", record.Length == 3 && !hasHeader ? record[2] : trigger), Trigger = trigger, Text = text, Folder = Get("folder"),
                Formatting = Get("formatting") == "" ? [] : JsonSerializer.Deserialize<FormatSpan[]>(Get("formatting")) ?? throw new ValidationException("InvalidArchive"),
                Aliases = Get("aliases") == "" ? [] : JsonSerializer.Deserialize<string[]>(Get("aliases")) ?? throw new ValidationException("InvalidArchive"),
                Enabled = Flag("enabled", true), Favorite = Flag("favorite", false), Id = Get("id") == "" ? null : Guid.Parse(Get("id")) });
        }
        if (rows.Count == 0) throw new ValidationException("ImportEmpty");
        return new(null, rows, formatting, templates);
    }
    public static List<string[]> CsvRecords(string content)
    {
        var result = new List<string[]>(); var row = new List<string>(); var field = new StringBuilder();
        var quoted = false; var closed = false; var started = false;
        void Field() { row.Add(field.ToString()); field.Clear(); closed = false; started = false; }
        void Row() { Field(); if (row.Count > 1 || row[0].Length > 0) result.Add(row.ToArray()); row.Clear(); }
        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (quoted)
            {
                if (c == '"') { if (i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; } else { quoted = false; closed = true; } }
                else field.Append(c);
            }
            else if (c == ',') Field();
            else if (c is '\r' or '\n') { Row(); if (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++; }
            else if (closed) throw new ValidationException("UnsupportedImport");
            else if (c == '"') { if (started) throw new ValidationException("UnsupportedImport"); quoted = true; started = true; }
            else { started = true; field.Append(c); }
        }
        if (quoted) throw new ValidationException("UnsupportedImport");
        if (started || closed || field.Length > 0 || row.Count > 0) Row();
        return result;
    }
    public static string ExportCsv(IEnumerable<Shortcut> shortcuts, IEnumerable<Category> folders)
    {
        var names = folders.ToDictionary(f => f.Id, f => f.Name);
        static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var csv = new StringBuilder("id,name,trigger,text,folder,enabled,favorite,aliases,formatting\r\n");
        foreach (var s in shortcuts)
            csv.AppendLine(string.Join(",", new[] { s.Id.ToString(), s.Name, s.Trigger, s.Text, s.CategoryId is Guid id ? names.GetValueOrDefault(id, "") : "", s.Enabled.ToString(), s.Favorite.ToString(), JsonSerializer.Serialize(s.Aliases), JsonSerializer.Serialize(s.Formatting) }.Select(Quote)));
        return csv.ToString();
    }
}
