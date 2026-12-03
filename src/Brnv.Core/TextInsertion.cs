namespace Brnv.Core;

public readonly record struct TextStroke(char Value, bool IsReturn = false);

public static class TextInsertion
{
    // Bounded batches; never separate UTF-16 surrogate pairs. Whitespace is not
    // trimmed or collapsed. CRLF and lone CR represent one Return each.
    public static IEnumerable<TextStroke[]> Batches(string text, int batchSize = 128)
    {
        if (batchSize < 2) throw new ArgumentOutOfRangeException(nameof(batchSize));
        var batch = new List<TextStroke>(batchSize);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var pair = char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
            if (batch.Count + (pair ? 2 : 1) > batchSize) { yield return batch.ToArray(); batch.Clear(); }
            if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                batch.Add(new('\n', true));
            }
            else { batch.Add(new(c)); if (pair) batch.Add(new(text[++i])); }
        }
        if (batch.Count > 0) yield return batch.ToArray();
    }
}
