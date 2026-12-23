using System.Text;

namespace Consolette;

/// <summary>Text that keeps its lines: code, data and changes. Unlike a sentence it is never broken between words only.</summary>
internal static class CodeText
{
    /// <summary>The sign for something that is left out. One point alone would not say that in ASCII.</summary>
    public static string Dots(UiTheme theme, bool ascii) => ascii || theme.Glyphs == ThemeGlyphs.Ascii ? "..." : "…";

    /// <summary>
    /// Chooses the rows for a width. What fits without breaking a line is never made simpler, also in a narrow window. What
    /// does not fit asks for the whole width: a container that gives a component the width it wanted then gets the same picture.
    /// </summary>
    public static List<Row> Fit(int width, Func<int, List<Row>> layout)
    {
        const int endless = 10_000;
        List<Row> rows = layout(Math.Max(width, endless));
        if (RowKit.Widest(rows) <= width) return rows;
        rows = layout(width);
        if (rows.Count > 0 && RowKit.Widest(rows) < width) rows[0] = new Row().Put(rows[0]).Pad(width);
        return rows;
    }

    /// <summary>The sign in front of the second part of a long line.</summary>
    public const string Goes = "↪ ";

    /// <summary>One kind of line end, spaces instead of tabs and nothing that could move the cursor.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (!text.AsSpan().ContainsAnyInRange('\0', '\x09') && !text.AsSpan().ContainsAnyInRange('\x0b', '\x1f') && !text.AsSpan().ContainsAnyInRange('\x7f', '\x9f')) return text;

        text = RowKit.Clean(text);
        var clean = new StringBuilder(text.Length + 16);
        int column = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n') continue;
                c = '\n';
            }

            if (c == '\t')
            {
                int next = (column / 4 + 1) * 4;
                clean.Append(' ', next - column);
                column = next;
            }
            else if (c == '\n')
            {
                clean.Append(c);
                column = 0;
            }
            else if (c is >= ' ' and not (>= '\x7f' and <= '\x9f'))
            {
                clean.Append(c);
                column++;
            }
        }

        return clean.ToString();
    }

    /// <summary>The lines of a cleaned text. A line end at the end of the text does not start another line.</summary>
    public static string[] Lines(string text)
    {
        if (text.Length == 0) return [];
        return (text[^1] == '\n' ? text[..^1] : text).Split('\n');
    }

    /// <summary>The spaces at the start of a line.</summary>
    public static int Indent(Row row)
    {
        int columns = 0;
        foreach (TextSegment segment in row)
        {
            int spaces = segment.Text.AsSpan().IndexOfAnyExcept(' ');
            if (spaces >= 0) return columns + spaces;
            columns += segment.Text.Length;
        }

        return 0;
    }

    /// <summary>
    /// Breaks one line into parts of at most <paramref name="width"/> columns, if possible behind a space or a sign.
    /// The following parts start below the first letter, behind a small sign.
    /// </summary>
    public static List<(Row Row, int Start, int Shift)> Wrap(Row line, int width, UiStyle sign)
    {
        width = Math.Max(1, width);
        int total = line.Columns();
        if (total <= width) return [(line, 0, 0)];

        // The first character of every column, '\0' for the second half of a wide one.
        var glyphs = new List<char>(total);
        foreach (TextSegment segment in line)
        {
            for (int i = 0; i < segment.Text.Length;)
            {
                int length = CharacterWidth.NextCluster(segment.Text.AsSpan(i), out int columns);
                for (int c = 0; c < columns; c++) glyphs.Add(c == 0 ? segment.Text[i] : '\0');
                i += length;
            }
        }

        int last = glyphs.Count;
        while (last > 0 && glyphs[last - 1] == ' ') last--;
        string lead = width >= 8 ? RowKit.Space(Math.Min(Indent(line), width / 3)) + Goes : string.Empty;
        var parts = new List<(Row, int, int)>();
        var cutter = new RowCutter(line);
        for (int from = 0; from < last;)
        {
            bool first = parts.Count == 0;
            int room = first ? width : width - lead.Length, end = last;
            if (last - from > room)
            {
                end = from + room;
                if (glyphs[end] == '\0' && end - 1 > from) end--;
                int space = end, sign1 = end;
                while (space > from && glyphs[space] != ' ') space--;
                while (sign1 > from && glyphs[sign1 - 1] is not (',' or ';' or '(' or '{' or '[' or '/' or '\\' or '|' or '.')) sign1--;
                bool words = space > from + room * 2 / 5 && glyphs.FindIndex(from, space - from, c => c != ' ') >= 0;
                if (words) end = space;
                else if (sign1 > from + room / 2) end = sign1;
            }

            int to = end;
            while (to > from && glyphs[to - 1] == ' ') to--;
            Row part = cutter.Take(from, to);
            parts.Add(first ? (part, 0, 0) : (RowKit.Of(lead, sign).Put(part), from, lead.Length));
            from = Math.Max(end, from + 1);
            while (from < last && glyphs[from] == ' ') from++;
        }

        return parts.Count > 0 ? parts : [([], 0, 0)];
    }

    /// <summary>A copy of the row with half of the spaces at its start, for a narrow window.</summary>
    public static Row Closer(Row row, out int less)
    {
        int left = less = Indent(row) / 2;
        if (less == 0) return row;
        var closer = new Row(row.Count);
        foreach (TextSegment segment in row)
        {
            int cut = Math.Min(left, segment.Text.Length);
            left -= cut;
            closer.Put(segment.Text[cut..], segment.Style);
        }

        return closer;
    }

    /// <summary>A copy of the row where some characters look different.</summary>
    public static Row Mark(Row row, List<(int From, int To)> marks, Func<UiStyle, UiStyle> look)
    {
        if (marks.Count == 0) return row;
        var marked = new Row(row.Count + marks.Count * 2);
        int at = 0, next = 0;
        foreach (TextSegment segment in row)
        {
            int done = 0;
            while (done < segment.Text.Length)
            {
                while (next < marks.Count && marks[next].To <= at + done) next++;
                bool inside = next < marks.Count && marks[next].From <= at + done;
                int end = next >= marks.Count ? segment.Text.Length : Math.Min(segment.Text.Length, (inside ? marks[next].To : marks[next].From) - at);
                marked.Put(segment.Text[done..end], inside ? look(segment.Style) : segment.Style);
                done = end;
            }

            at += segment.Text.Length;
        }

        return marked;
    }
}
