namespace Consolette;

/// <summary>One place that was found: from a letter of a row up to a letter of the same row or, after a line break, of a later one.</summary>
/// <param name="Row">The first row.</param>
/// <param name="Start">The first letter in the first row.</param>
/// <param name="LastRow">The last row.</param>
/// <param name="End">The place behind the last letter in the last row.</param>
internal readonly record struct PagerMatch(int Row, int Start, int LastRow, int End)
{
    /// <summary>True when this letter belongs to the match.</summary>
    public bool Has(int row, int letter) => (row > Row || (row == Row && letter >= Start)) && (row < LastRow || (row == LastRow && letter < End));
}

/// <summary>The content of a pager as rows for one width, with the number of the line that every row belongs to.</summary>
internal sealed class PagerText
{
    /// <summary>Rows that may be as wide as they want are not wider than this, because a line or a chart would take every width.</summary>
    private const int Widest = 1000;

    private readonly string[] _folded;
    private readonly List<Row> _source; // the lines before they were broken into rows

    private PagerText(List<Row> rows, List<Row>? head = null) : this(rows, rows, null, head)
    {
    }

    private PagerText(List<Row> source, List<Row> rows, int[]? lines, List<Row>? head = null)
    {
        (_source, Rows, Lines, Head) = (source, rows, lines, head ?? []);
        Columns = Math.Max(RowKit.Widest(rows), RowKit.Widest(Head));
        LineCount = lines is null ? rows.Count : lines.Length == 0 ? 0 : lines[^1];
        _folded = new string[source.Count];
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
        if (Lines is not null && row < 0) row = ~row; // the place where the line would be, so behind the end it is the end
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
            return new PagerText(made.GetRange(head, made.Count - head), made.GetRange(0, head));
        }

        List<Row> all = Split(text);
        if (!wraps) return new PagerText(all);
        var rows = new List<Row>(all.Count);
        var lines = new List<int>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Columns() <= width) rows.Add(all[i]);
            else rows.AddRange(TextLayout.Wrap(all[i], width));
            while (lines.Count < rows.Count) lines.Add(i + 1);
        }

        return new PagerText(all, rows, [.. lines]);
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
    /// Every place where the text stands. Upper case and accents do not matter. The search goes through the lines and not through the
    /// rows, so a text that goes over the end of a row is found too: the reader does not see that there is only a line break.
    /// </summary>
    public List<PagerMatch> Find(string text)
    {
        var found = new List<PagerMatch>();
        string word = Fuzzy.Fold(text);
        if (word.Trim().Length == 0) return found;
        for (int first = 0, next; first < Rows.Count; first = next)
        {
            for (next = first + 1; next < Rows.Count && !StartsLine(next);) next++;
            string line = Folded(LineOf(first) - 1);
            (int Row, int Start) at = (first, 0); // where the row begins in the line
            for (int start = line.IndexOf(word, StringComparison.Ordinal); start >= 0; start = line.IndexOf(word, start + word.Length, StringComparison.Ordinal))
            {
                at = RowAt(start, at, next, line);
                var end = RowAt(start + word.Length - 1, at, next, line);
                found.Add(new PagerMatch(at.Row, start - at.Start, end.Row, start + word.Length - end.Start));
            }
        }

        return found;
    }

    /// <summary>The row with this letter of the line. It is this row or one below it. The spaces at a line break are in no row.</summary>
    private (int Row, int Start) RowAt(int letter, (int Row, int Start) at, int next, string line)
    {
        while (at.Row + 1 < next)
        {
            int end = at.Start;
            foreach (TextSegment part in Rows[at.Row]) end += part.Text.Length;
            while (end < line.Length && line[end] == ' ') end++;
            if (letter < end) break;
            at = (at.Row + 1, end);
        }

        return at;
    }

    private string Folded(int line) =>
        _folded[line] ??= Fuzzy.Fold((_source[line] is [var only] ? only.Text : string.Concat(_source[line].Select(part => part.Text))).TrimEnd());
}
