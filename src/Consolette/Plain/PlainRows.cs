using System.Text;

namespace Consolette;

/// <summary>
/// The rows of <see cref="UI.Plain"/>: no lines, no drawn blocks, and words instead of signs. A component that says
/// something only with a drawing, such as a chart, has a list of its own for this; for all others the drawing goes away
/// and the text stays.
/// </summary>
internal static class PlainRows
{
    /// <summary>What stands before the row, the item or the field where the user is. Who hears the picture does not see a color.</summary>
    public const string Here = "> ";

    /// <summary>More rows than <see cref="Most"/> nobody would like to hear at once. A window says one page of them.</summary>
    public const int Most = 40, Page = 20;

    /// <summary>What stands before the other rows of a long text that has the mark, so that they belong to it.</summary>
    private const string Behind = "  ";

    /// <summary>True for a row that begins with <see cref="Here"/>.</summary>
    public static bool IsHere(Row row) => row.Count > 0 && (row[0].Text.StartsWith(Here, StringComparison.Ordinal) || (row.Count == 1 && row[0].Text == ">")); // an empty line

    /// <summary>True for the same text, when the cursor has come to it or has left it. The mark is the only thing that is different then.</summary>
    public static bool IsSame(string a, string b)
    {
        if (a == b) return true;
        // A component of a program often keeps the place of the mark free.
        if (a.Length == b.Length) return HasPlace(a) && HasPlace(b) && a.AsSpan(Here.Length).SequenceEqual(b.AsSpan(Here.Length));
        (string longer, string text) = a.Length > b.Length ? (a, b) : (b, a);
        return longer.Length == text.Length + Here.Length && longer.EndsWith(text, StringComparison.Ordinal) && HasPlace(longer);

        static bool HasPlace(string row) => row.StartsWith(Here, StringComparison.Ordinal) || row.StartsWith(Behind, StringComparison.Ordinal);
    }

    /// <summary>The columns for a text that can get the mark. It has the same rows with the mark and without it.</summary>
    public static int RoomFor(int width, int indent = 0) => Math.Max(1, width - Here.Length - indent);

    /// <summary>The name of the part that has the keys, or of what it stands in.</summary>
    public static Row Marked(Row name, UiTheme theme) => RowKit.Of(Here, theme.AccentStyle).Put(name);

    /// <summary>Adds the rows of a text that the cursor can stand on.</summary>
    public static void Add(List<Row> rows, List<Row> text, bool isHere, UiTheme theme, int indent = 0)
    {
        UiScreen.IsOne(text);
        for (int i = 0; i < text.Count; i++)
            rows.Add(RowKit.Of(!isHere ? string.Empty : i == 0 ? Here : Behind, theme.AccentStyle).Put(RowKit.Space(indent), default).Put(text[i]));
    }

    /// <summary>A row of something that belongs to a text above it. Its mark stays at the edge, where everybody looks for it.</summary>
    public static Row Indented(Row row, int indent)
    {
        if (!IsHere(row)) return RowKit.Of(RowKit.Space(indent), default).Put(row);
        return RowKit.Of(Here, row[0].Style).Put(RowKit.Space(indent), default).Put(row.Take(Here.Length, int.MaxValue));
    }

    /// <summary>The beginning of a text that is only there to be looked at.</summary>
    public static List<Row> Start(List<Row> rows, UiTheme theme) => rows.Count <= Page ? rows
        : [.. rows[..(Page - 1)], RowKit.Of(Said($"… {rows.Count - Page + 1} more rows"), theme.MutedStyle)];

    /// <summary>The rows that a window says: all of them, or the page with this one. So a step changes one row, and not all of them.</summary>
    public static (int First, int End) PageOf(int at, int count)
    {
        if (count <= Most) return (0, count);
        int first = Math.Max(0, at) / Page * Page;
        return (first, Math.Min(count, first + Page));
    }

    /// <summary>How many rows the list has above its page.</summary>
    public static Row MoreAbove(int count, UiTheme theme) => RowKit.Of(Said($"{count:N0} more above"), theme.MutedStyle);

    /// <summary>How many rows the list has below its page.</summary>
    public static Row MoreBelow(int count, UiTheme theme) => RowKit.Of(Said($"{count:N0} more below"), theme.MutedStyle);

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
        foreach (Row row in rows)
        {
            List<Row> text = TextLayout.Wrap(row, width);
            UiScreen.IsOne(text);
            all.AddRange(text);
        }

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
        bool some = false, both = row.Exists(part => part.Text.AsSpan().IndexOfAny(Empty) >= 0);
        var plain = new Row(row.Count);
        foreach (TextSegment part in row)
        {
            string text = Of(part.Text, both, out some);
            drawn |= some;
            plain.Put(text, some && string.IsNullOrWhiteSpace(text) ? default : part.Style);
        }

        return plain;
    }

    /// <summary>A text with words instead of signs.</summary>
    public static string Of(string text) => Of(text, text.AsSpan().IndexOfAny(Empty) >= 0, out _);

    /// <summary>
    /// Signs that are not filled. When one of them stands in a row with full ones, all together say how much there is of something. The same is true for two
    /// full ones beside each other, such as in a hidden text. A single one is only the beginning of an item.
    /// </summary>
    private const string Empty = "○◯□◇";

    private static string Of(string text, bool both, out bool drawn)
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
            else if (c < '\u0080' || (i + 1 < text.Length && text[i + 1] == '\ufe0f') || Word(c, both || (i > 0 && text[i - 1] == c) || (i + 1 < text.Length && text[i + 1] == c)) is not { } word) plain.Append(c); // an emoji has a name of its own
            else plain.Append(word);
        }

        return plain.ToString();
    }

    private static string? Word(char c, bool counts) => c switch
    {
        '●' or '◉' or '■' or '◆' or '•' when counts => "*",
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
