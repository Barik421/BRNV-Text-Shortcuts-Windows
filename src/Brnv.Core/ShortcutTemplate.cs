using System.Globalization;
using System.Text.RegularExpressions;

namespace Brnv.Core;

public static partial class ShortcutTemplate
{
    public const string Cursor = "⟦cursor⟧";
    public const string ClipboardToken = "⟦clipboard⟧";
    public static IReadOnlyList<string> Fields { get; } = ["name", "amount", "date", "time", "clipboard", "cursor"];

    [GeneratedRegex(@"⟦(name|amount|date|time|clipboard|\?[^⟦⟧|]+)⟧")]
    private static partial Regex Token();

    public static bool HasFields(string source) => source.Contains(Cursor) || Token().IsMatch(source);

    public static bool TryFillClipboard(string source, IDictionary<string, string> answers, Func<string> readText)
    {
        if (!source.Contains(ClipboardToken, StringComparison.Ordinal)) return true;
        var value = readText();
        if (string.IsNullOrEmpty(value)) return false;
        answers["clipboard"] = value;
        return true;
    }

    public static (string Text, int? Caret) Preview(string source, IReadOnlyDictionary<string, string> answers, DateTime now)
    {
        var index = source.IndexOf(Cursor, StringComparison.Ordinal);
        var result = PrepareInsertion(source, answers, now, "");
        return (result.Text, index < 0 ? null : Render(source[..index], answers, now).Length);
    }

    public static string[] Questions(string source) => Token().Matches(source)
        .Select(match => match.Groups[1].Value)
        .Where(field => field is "name" or "amount" || field.StartsWith('?')).Distinct().ToArray();

    public static (string Text, int MoveLeft) PrepareInsertion(string source,
        IReadOnlyDictionary<string, string> answers, DateTime now, string delimiter)
    {
        // Split before interpolation so a user's answer can never move the caret.
        var position = source.IndexOf(Cursor, StringComparison.Ordinal);
        if (position < 0) return (Render(source, answers, now) + delimiter, 0);
        var left = Render(source[..position], answers, now);
        var suffix = source[(position + Cursor.Length)..].Replace(Cursor, "");
        var right = Render(suffix, answers, now) + delimiter;
        return (left + right, new StringInfo(right).LengthInTextElements);
    }

    public static (string Text, int Caret) PlaceCursor(string source, int position)
    {
        var before = source[..position].Replace(Cursor, "");
        var after = source[position..].Replace(Cursor, "");
        var start = source.IndexOf(Cursor, StringComparison.Ordinal);
        if (start >= 0 && position > start && position < start + Cursor.Length)
            return (source, start + Cursor.Length);
        return (before + Cursor + after, before.Length + Cursor.Length);
    }

    public static string Render(string source, IReadOnlyDictionary<string, string> answers, DateTime now) =>
        Token().Replace(source, match => match.Groups[1].Value switch
        {
            "date" => now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            "time" => now.ToString("HH:mm", CultureInfo.InvariantCulture),
            var field => answers[field]
        });
}
