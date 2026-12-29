using System.Text;

namespace Consolette;

/// <summary>
/// The rows of <see cref="UI.Plain"/>: no lines, no drawn blocks, and words instead of signs. A component that says
/// something only with a drawing, such as a chart, has a list of its own for this; for all others the drawing goes away
/// and the text stays.
/// </summary>
internal static class PlainRows
{
    /// <summary>The rows without anything that is drawn.</summary>
    public static List<Row> Of(List<Row> rows)
    {
        var plain = new List<Row>(rows.Count);
        int indent = int.MaxValue;
        foreach (Row row in rows)
        {
            Row text = Of(row, out bool drawn);
            if (IsEmpty(text))
            {
                // A line of a frame goes away completely, an empty row between two parts stays.
                if (!drawn && plain.Count > 0 && plain[^1].Count > 0) plain.Add([]);
                continue;
            }

            indent = Math.Min(indent, drawn ? Indent(text) : 0);
            plain.Add(Trim(text));
        }

        while (plain.Count > 0 && plain[^1].Count == 0) plain.RemoveAt(plain.Count - 1);
        // What stood behind a line at the left side moves to the edge.
        if (indent is > 0 and < int.MaxValue) plain = plain.ConvertAll(row => row.Count == 0 ? row : row.Take(indent, int.MaxValue));
        return plain;
    }

    /// <summary>The rows in this width. A word is often longer than its sign, so a full row can become too long.</summary>
    public static List<Row> Within(List<Row> rows, int width)
    {
        if (!rows.Exists(row => row.Columns() > width)) return rows;
        var all = new List<Row>(rows.Count + 1);
        foreach (Row row in rows) all.AddRange(TextLayout.Wrap(row, width));
        return all;
    }

    /// <summary>One row without anything that is drawn.</summary>
    public static Row Of(Row row) => Of(row, out _);

    private static Row Of(Row row, out bool drawn)
    {
        drawn = false;
        bool same = true;
        foreach (TextSegment part in row) same &= Ascii.IsValid(part.Text);
        if (same) return row;
        var plain = new Row(row.Count);
        foreach (TextSegment part in row)
        {
            string text = Of(part.Text, out bool some);
            drawn |= some;
            plain.Put(text, some && string.IsNullOrWhiteSpace(text) ? default : part.Style);
        }

        return plain;
    }

    /// <summary>A text with words instead of signs.</summary>
    public static string Of(string text) => Of(text, out _);

    private static string Of(string text, out bool drawn)
    {
        drawn = false;
        if (Ascii.IsValid(text)) return text;
        var plain = new StringBuilder(text.Length + 8);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '←' or '↑' && i + 1 < text.Length && text[i + 1] == (c == '↑' ? '↓' : '→'))
            {
                plain.Append(c == '↑' ? Said("up/down") : Said("left/right")); // the names of two keys
                i++;
            }
            else if (c is >= '\u2500' and <= '\u259f' or >= '\u2800' and <= '\u28ff' or >= '\u23a2' and <= '\u23bd' or '‖' or '▰' or '▱' or '▬')
            {
                plain.Append(' '); // lines, blocks and braille dots
                drawn = true;
            }
            else if (c < '\u0080' || (i + 1 < text.Length && text[i + 1] == '\ufe0f') || Word(c) is not { } word) plain.Append(c); // an emoji has a name of its own
            else plain.Append(word);
        }

        return plain.ToString();
    }

    private static string? Word(char c) => c switch
    {
        '✓' or '✔' => Said("ok"),
        '✗' or '✘' or '✖' => Said("failed"),
        '⚠' => Said("warning:"),
        'ℹ' => Said("info:"),
        '→' or '⇒' or '➜' => "->",
        '←' => "<-",
        '↑' or '▲' or '△' or '⬆' => Said("up"),
        '↓' or '▼' or '▽' or '⬇' => Said("down"),
        '↵' or '⏎' => "Enter",
        '…' => "...",
        '–' or '—' or '•' or '●' or '○' or '◦' or '▪' or '■' or '□' or '◆' or '◇' or '·' or '∙' or '◉' or '◯' => "-",
        '▶' or '▸' or '►' or '▹' or '❯' or '›' or '»' or '▾' => ">",
        '◀' or '◂' or '◄' or '‹' or '«' => "<",
        '“' or '”' or '„' => "\"",
        '×' => "x",
        '☐' => "[ ]",
        '☑' => "[x]",
        _ => null,
    };

    private static bool IsEmpty(Row row) => row.TrueForAll(part => string.IsNullOrWhiteSpace(part.Text));

    private static int Indent(Row row)
    {
        int count = 0;
        foreach (TextSegment part in row)
        {
            int own = part.Text.Length - part.Text.TrimStart(' ').Length;
            count += own;
            if (own < part.Text.Length) break;
        }

        return count;
    }

    private static Row Trim(Row row)
    {
        int last = row.Count - 1;
        while (last > 0 && string.IsNullOrWhiteSpace(row[last].Text)) last--;
        var trimmed = new Row(row[..last]);
        return trimmed.Put(row[last].Text.TrimEnd(), row[last].Style);
    }

    /// <summary>A title, the content and what stands below it, without a frame.</summary>
    public static List<Row> Framed(Row title, List<Row> content, Row footer, int height)
    {
        List<Row> rows = [.. content];
        if (title.Count > 0) rows.Insert(0, title);
        if (footer.Count > 0) rows.Add(footer);
        while (rows.Count < height) rows.Add([]);
        return rows;
    }

    /// <summary>Everything below each other, with an empty row between two parts that are more than one line.</summary>
    public static List<Row> Below(IEnumerable<UiComponent> parts, int width)
    {
        var rows = new List<Row>();
        int before = 1;
        foreach (UiComponent part in parts)
        {
            List<Row> own = part.RowsFor(width);
            if (own.Count == 0) continue;
            if (rows.Count > 0 && (before > 1 || own.Count > 1)) rows.Add([]);
            rows.AddRange(own);
            before = own.Count;
        }

        return rows;
    }
}
