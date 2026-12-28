using System.Text;

namespace Consolette;

/// <summary>Several texts in one line. One that has a comma itself stands in quotes: <c>"Paris, France", Rome</c>. A quote in such a text is written twice.</summary>
internal static class ValuesInLine
{
    public static string Join(IEnumerable<string> values) => string.Join(", ", values.Select(value => NeedsQuotes(value) ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value));

    private static bool NeedsQuotes(string value) => value.Length == 0 || value.Contains(',') || value[0] == '"' || value.AsSpan().Trim().Length < value.Length;

    public static List<string> Split(string line)
    {
        var values = new List<string>();
        for (int at = 0; at < line.Length; at++)
        {
            while (at < line.Length && char.IsWhiteSpace(line[at])) at++;
            if (Quoted(line, ref at) is { } quoted)
            {
                values.Add(quoted);
                continue;
            }

            int end = line.IndexOf(',', at) is >= 0 and var comma ? comma : line.Length;
            if (line[at..end].TrimEnd() is { Length: > 0 } value) values.Add(value);
            at = end;
        }

        return values;
    }

    /// <summary>The value in quotes that begins here, and the place of the comma behind it. Null when the quotes are not around a whole value.</summary>
    private static string? Quoted(string line, ref int at)
    {
        if (at >= line.Length || line[at] != '"') return null;
        var value = new StringBuilder();
        for (int i = at + 1; i < line.Length; i++)
        {
            if (line[i] != '"' || (i + 1 < line.Length && line[i + 1] == '"')) value.Append(line[line[i] == '"' ? i++ : i]);
            else
            {
                do i++;
                while (i < line.Length && char.IsWhiteSpace(line[i]));
                if (i < line.Length && line[i] != ',') return null;
                at = i;
                return value.ToString();
            }
        }

        return null;
    }
}
