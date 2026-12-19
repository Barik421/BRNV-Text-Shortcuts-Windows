using System.Text.RegularExpressions;

namespace Brnv.Core;

public record FieldOption(string Label, string Text)
{
    public string Value => string.IsNullOrEmpty(Text) ? Label : Text;
}

public record TemplateField(string Label, bool Required, string Default, FieldOption[] Options)
{
    public string Key => "?" + Label;
    public string Marker => "⟦" + Key + "⟧";
    public string Example => Options.FirstOrDefault()?.Value ?? (Default.Length > 0 ? Default : Label);

    // Keep definitions inside the template so existing JSON, CSV and Drive transports preserve them.
    private static string Escape(string value) => value.Replace("%", "%25").Replace("|", "%7C")
        .Replace("=", "%3D").Replace("⟦", "%5B").Replace("⟧", "%5D").Replace("\r", "%0D").Replace("\n", "%0A");
    private static string Read(string value) => value.Replace("%0A", "\n").Replace("%0D", "\r")
        .Replace("%5D", "⟧").Replace("%5B", "⟦").Replace("%3D", "=").Replace("%7C", "|").Replace("%25", "%");

    public string Encode()
    {
        if (Label.Trim().Length == 0 || Label.IndexOfAny(['⟦','⟧','|','\r','\n']) >= 0 ||
            Options.Any(x => string.IsNullOrWhiteSpace(x.Label)) ||
            Options.Select(x => x.Label).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Options.Length)
            throw new ValidationException("FieldInvalid");
        var parts = Options.Length == 0 ? Escape(Default) :
            string.Join("|", Options.Select(o => Escape(o.Label) + "=" + Escape(o.Text)));
        return "⟦" + Key + "|" + (Required ? "!" : "-") + (Options.Length == 0 ? "t|" : "s|") + parts + "⟧";
    }

    private static TemplateField Decode(string label, string data)
    {
        if (data.Length < 3 || data[2] != '|' || data[0] is not ('!' or '-') || data[1] is not ('t' or 's'))
            throw new ValidationException("FieldInvalid");
        var options = new List<FieldOption>();
        if (data[1] == 's')
            foreach (var part in data[3..].Split('|'))
            {
                var i = part.IndexOf('=');
                if (i < 1) throw new ValidationException("FieldInvalid");
                options.Add(new(Read(part[..i]), Read(part[(i+1)..])));
            }
        var result = new TemplateField(label, data[0] == '!', data[1] == 't' ? Read(data[3..]) : "", options.ToArray());
        result.Encode();
        return result;
    }

    private static readonly Regex Definition = new(@"⟦\?([^|⟦⟧]+)\|([^⟦⟧]*)⟧", RegexOptions.NonBacktracking);
    public static string Unpack(string text, IDictionary<string, TemplateField> fields) =>
        Definition.Replace(text, match =>
        {
            var field = Decode(match.Groups[1].Value, match.Groups[2].Value);
            if (fields.TryGetValue(field.Key, out var old) && old.Encode() != field.Encode())
                throw new ValidationException("FieldInvalid");
            fields[field.Key] = field;
            return field.Marker;
        });

    public static string Pack(string text, IReadOnlyDictionary<string, TemplateField> fields)
    {
        foreach (var key in ShortcutTemplate.Questions(text).Where(k => k.StartsWith('?')))
        {
            if (!fields.TryGetValue(key, out var field)) throw new ValidationException("FieldInvalid");
            text = text.Replace(field.Marker, field.Encode());
        }
        return text;
    }

    public static string Display(string text) => Definition.Replace(text, m => "⟦?" + m.Groups[1].Value + "⟧");
}
