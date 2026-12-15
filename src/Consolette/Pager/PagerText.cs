namespace Consolette;

/// <summary>One place that was found. It has two parts when a line break is in the middle of it.</summary>
internal readonly record struct PagerMatch(int Row, int Start, int Length, int NextRow, int NextLength);

/// <summary>The content of a pager as rows for one width, with the number of the line that every row belongs to.</summary>
internal sealed class PagerText
{
    /// <summary>Rows that may be as wide as they want are not wider than this, because a line or a chart would take every width.</summary>
    private const int Widest = 1000;

    private readonly string[] _folded;

    private PagerText(List<Row> rows, int[]? lines, List<Row>? head = null)
    {
        (Rows, Lines, Head) = (rows, lines, head ?? []);
        Columns = Math.Max(RowKit.Widest(rows), RowKit.Widest(Head));
        LineCount = lines is null ? rows.Count : lines.Length == 0 ? 0 : lines[^1];
        _folded = new string[rows.Count];
    }

    public List<Row> Rows { get; }

    /// <summary>Rows that stay above the others, for example the header of a table.</summary>
    public List<Row> Head { get; }

    /// <summary>For a text: the number of the line of every row, a long line has several rows. Null: every row is a line.</summary>
    private int[]? Lines { get; }

    public int Columns { get; }

    public int LineCount { get; }

    public int LineOf(int row) => Lines is null ? row + 1 : Lines[row];

    /// <summary>True when the row is the first one of its line.</summary>
    public bool StartsLine(int row) => Lines is null || row == 0 || Lines[row] != Lines[row - 1];

    public int RowOf(int line)
    {
        int row = Lines is null ? line - 1 : Array.BinarySearch(Lines, line);
        while (Lines is not null && row > 0 && Lines[row - 1] == line) row--;
        return Math.Clamp(row, 0, Math.Max(0, Rows.Count - 1));
    }

    public static PagerText Of(UiComponent content, int width, bool wraps)
    {
        if (TextOf(content) is not { } text)
        {
            width = wraps ? width : Math.Max(width, Widest);
            List<Row> made = content.RowsFor(width);
            int head = Math.Min(content.HeadRows(width), made.Count);
            return new PagerText(made.GetRange(head, made.Count - head), null, made.GetRange(0, head));
        }

        List<Row> all = Split(text);
        if (!wraps) return new PagerText(all, null);
        var rows = new List<Row>(all.Count);
        var lines = new List<int>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Columns() <= width) rows.Add(all[i]);
            else rows.AddRange(TextLayout.Wrap(all[i], width));
            while (lines.Count < rows.Count) lines.Add(i + 1);
        }

        return new PagerText(rows, [.. lines]);
    }

    /// <summary>The text with its styles, or null for a component that is more than a text.</summary>
    private static Row? TextOf(UiComponent content)
    {
        UiTheme theme = ThemeManager.Current;
        Row? text = content switch { StyledLine line => line.Row(theme, theme.TextStyle), AnsiText output => output.Runs, _ => null };
        return text is null || theme.Glyphs != ThemeGlyphs.Ascii ? text : RowKit.ToAscii(text);
    }

    /// <summary>True for a text with more lines than this. It does not make any rows, so it is quick for a very long file.</summary>
    public static bool HasMoreLines(UiComponent content, int lines)
    {
        int found = 0;
        foreach (TextSegment part in TextOf(content) ?? [])
        {
            found += part.Text.AsSpan().Count('\n');
            if (found > lines) return true;
        }

        return false;
    }

    /// <summary>One row for every line of the text.</summary>
    private static List<Row> Split(Row text)
    {
        var rows = new List<Row>();
        Row row = [];
        foreach (TextSegment part in text)
        {
            int start = 0;
            for (int end = part.Text.IndexOf('\n'); end >= 0; end = part.Text.IndexOf('\n', start))
            {
                int length = end - start - (end > start && part.Text[end - 1] == '\r' ? 1 : 0);
                rows.Add(WithoutTabs(row.Put(part.Text.Substring(start, length), part.Style)));
                (row, start) = ([], end + 1);
            }

            row.Put(part.Text[start..], part.Style);
        }

        if (row.Count > 0) rows.Add(WithoutTabs(row)); // a file ends with a new line, and there is no line behind it
        return rows;
    }

    private static Row WithoutTabs(Row row)
    {
        if (!row.Exists(part => part.Text.Contains('\t'))) return row;
        var clean = new Row();
        int column = 0;
        foreach (TextSegment part in row)
        {
            string[] pieces = part.Text.Split('\t');
            for (int i = 0; i < pieces.Length; i++)
            {
                string text = i == 0 ? pieces[i] : RowKit.Space(4 - column % 4) + pieces[i];
                clean.Put(text, part.Style);
                column += CharacterWidth.Width(text);
            }
        }

        return clean;
    }

    // ------------------------------------------------------------------ searching

    /// <summary>
    /// Every place where the text stands. Upper case and accents do not matter. A text that goes over the end of a row is found
    /// too, because the reader does not see that there is only a line break.
    /// </summary>
    public List<PagerMatch> Find(string text)
    {
        var found = new List<PagerMatch>();
        string word = Fuzzy.Fold(text);
        if (word.Trim().Length == 0) return found;
        for (int row = 0; row < Rows.Count; row++)
        {
            string here = Folded(row);
            for (int at = here.IndexOf(word, StringComparison.Ordinal); at >= 0; at = here.IndexOf(word, at + word.Length, StringComparison.Ordinal))
                found.Add(new PagerMatch(row, at, word.Length, -1, 0));

            if (row + 1 >= Rows.Count || StartsLine(row + 1)) continue;
            string next = Folded(row + 1);
            for (int space = word.IndexOf(' '); space >= 0; space = word.IndexOf(' ', space + 1))
            {
                if (space > 0 && space + 1 < word.Length && here.EndsWith(word[..space], StringComparison.Ordinal) && next.StartsWith(word[(space + 1)..], StringComparison.Ordinal))
                    found.Add(new PagerMatch(row, here.Length - space, space, row + 1, word.Length - space - 1));
            }
        }

        return found;
    }

    private string Folded(int row) =>
        _folded[row] ??= Fuzzy.Fold((Rows[row] is [var only] ? only.Text : string.Concat(Rows[row].Select(part => part.Text))).TrimEnd());
}
