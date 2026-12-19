using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace Brnv.Core;

public static partial class ShortcutExchange
{
    private const int FileLimit = 20_000_000;

    public static ImportPreview ReadFile(string path)
    {
        var preview = ParseFile(path);
        foreach (var row in preview.Rows)
        {
            try
            {
                Validation.Shortcut(new Shortcut
                {
                    Name = string.IsNullOrWhiteSpace(row.Name) ? row.Trigger : row.Name,
                    Trigger = row.Trigger, Aliases = row.Aliases, Formatting = row.Formatting, Text = row.Text
                }, []);
            }
            catch (ValidationException) { row.Included = false; }
        }
        return preview;
    }

    private static ImportPreview ParseFile(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > FileLimit) throw new ValidationException("InvalidArchive");
        try
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".alfredsnippets") return ReadAlfred(input, Path.GetFileNameWithoutExtension(path));
            if (extension == ".plist") return ReadReplacements(input);
            using var reader = new StreamReader(input, new UTF8Encoding(false, true));
            return Read(reader.ReadToEnd(), extension == ".csv");
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or XmlException or JsonException or
            InvalidOperationException or DecoderFallbackException or NotSupportedException)
        {
            throw new ValidationException("UnsupportedImport");
        }
    }

    private static ImportPreview ExternalPreview(List<ImportRow> rows)
    {
        if (rows.Count == 0) throw new ValidationException("ImportEmpty");
        return new(null, rows, false, rows.Any(r => HasTemplates(r.Text) || r.Text.Contains("{date}") ||
            r.Text.Contains("{time}") || r.Text.Contains("{clip}")));
    }

    private static ImportPreview ReadAlfred(Stream input, string folder)
    {
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        var rows = new List<ImportRow>();
        var remaining = FileLimit;
        foreach (var entry in zip.Entries)
        {
            if (!entry.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                entry.FullName.StartsWith("__MACOSX/") || entry.Name.StartsWith("._")) continue;
            if (entry.Length > remaining) throw new ValidationException("InvalidArchive");
            remaining -= (int)entry.Length;
            using var stream = entry.Open();
            var bytes = new byte[(int)entry.Length];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1) throw new ValidationException("InvalidArchive");
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (!root.TryGetProperty("alfredsnippet", out var item)) throw new ValidationException("UnsupportedImport");
            rows.Add(new ImportRow
            {
                Folder = folder, Name = Required(item, "name"), Text = Required(item, "snippet"),
                Trigger = item.TryGetProperty("keyword", out _) ? Required(item, "keyword") : "",
                Enabled = !item.TryGetProperty("dontautoexpand", out var disabled) || !disabled.GetBoolean()
            });
        }
        return ExternalPreview(rows);
    }

    private static ImportPreview ReadReplacements(Stream input)
    {
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = FileLimit
        });
        var root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
        if (root.Name != "plist" || root.Elements().Single().Name != "array")
            throw new ValidationException("UnsupportedImport");
        var rows = new List<ImportRow>();
        foreach (var dict in root.Element("array")!.Elements())
        {
            var fields = new Dictionary<string, string>();
            var parts = dict.Elements().ToArray();
            if (dict.Name != "dict" || parts.Length % 2 != 0) throw new ValidationException("UnsupportedImport");
            for (int i = 0; i < parts.Length; i += 2)
            {
                if (parts[i].Name != "key" || parts[i + 1].Name != "string" ||
                    !fields.TryAdd(parts[i].Value, parts[i + 1].Value)) throw new ValidationException("UnsupportedImport");
            }
            if (!fields.TryGetValue("shortcut", out var trigger) || !fields.TryGetValue("phrase", out var text))
                throw new ValidationException("UnsupportedImport");
            rows.Add(new ImportRow { Name = trigger, Trigger = trigger, Text = text });
        }
        return ExternalPreview(rows);
    }
}
