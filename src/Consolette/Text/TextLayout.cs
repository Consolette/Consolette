
namespace Consolette;

/// <summary>A piece of text in one style, on one row.</summary>
internal readonly record struct TextSegment(string Text, UiStyle Style);

/// <summary>
/// The one place that breaks text into rows. <c>UI.Line</c>, <c>Pane</c> and <c>Confirm</c> use it
/// for measuring and for drawing, so the two can never disagree.
/// </summary>
internal static class TextLayout
{
    /// <summary>
    /// Breaks the runs into rows of at most <paramref name="width"/> columns. Rows break between words;
    /// a word that is wider than a row is broken inside. Runs that touch without a space are one word.
    /// "\n" starts a new row, and spaces at the start of a line stay.
    /// </summary>
    public static List<List<TextSegment>> Wrap(IEnumerable<TextSegment> runs, int width)
    {
        width = Math.Max(1, width);
        var rows = new List<List<TextSegment>>();
        var row = new List<TextSegment>();
        var spaces = new List<TextSegment>();
        var word = new List<TextSegment>();
        int column = 0;

        void NewRow()
        {
            rows.Add(row);
            row = [];
            column = 0;
        }

        void PutSpaces()
        {
            foreach (TextSegment space in spaces)
            {
                int count = Math.Min(space.Text.Length, width - column);
                if (count > 0) row.Add(new TextSegment(space.Text[..count], space.Style));
                column += Math.Max(0, count);
            }

            spaces.Clear();
        }

        void PutWord()
        {
            if (word.Count == 0) return;
            int wordWidth = WidthOf(word);
            bool startOfLine = column == 0;
            if (startOfLine || column + spaces.Sum(s => s.Text.Length) + wordWidth <= width)
            {
                PutSpaces();
            }
            else
            {
                spaces.Clear();
                NewRow();
            }

            if (column + wordWidth <= width)
            {
                row.AddRange(word);
                column += wordWidth;
            }
            else
            {
                // A web address in several rows can still be opened: every piece has the whole address.
                string? address = AddressIn(word);
                foreach (TextSegment segment in word)
                    PutBroken(address is null || segment.Style.LinkId != 0 ? segment : segment with { Style = segment.Style.Link(address) });
            }

            word.Clear();
        }

        void PutBroken(TextSegment segment)
        {
            int start = 0, end = 0;
            while (end < segment.Text.Length)
            {
                int length = CharacterWidth.NextCluster(segment.Text.AsSpan(end), out int columns);
                if (column + columns > width && column > 0)
                {
                    if (end > start) row.Add(new TextSegment(segment.Text[start..end], segment.Style));
                    start = end;
                    NewRow();
                }

                if (columns > width)
                {
                    // A wide character in a single column.
                    row.Add(new TextSegment("…", segment.Style));
                    column += width;
                    start = end += length;
                    continue;
                }

                column += columns;
                end += length;
            }

            if (end > start) row.Add(new TextSegment(segment.Text[start..end], segment.Style));
        }

        foreach (TextSegment run in runs)
        {
            string text = run.Text.Replace("\r\n", "\n");
            int i = 0;
            while (i < text.Length)
            {
                int start = i;
                if (text[i] == '\n')
                {
                    PutWord();
                    PutSpaces();
                    NewRow();
                    i++;
                }
                else if (text[i] == '\t')
                {
                    // A tab goes to the next column that can be divided by four.
                    PutWord();
                    spaces.Add(new TextSegment(RowKit.Space(4 - (column + spaces.Sum(s => s.Text.Length)) % 4), run.Style));
                    i++;
                }
                else if (text[i] == ' ')
                {
                    PutWord();
                    while (i < text.Length && text[i] == ' ') i++;
                    spaces.Add(new TextSegment(text[start..i], run.Style));
                }
                else
                {
                    while (i < text.Length && text[i] is not (' ' or '\t' or '\n')) i++;
                    word.Add(new TextSegment(text[start..i], run.Style));
                }
            }
        }

        PutWord();
        PutSpaces();
        rows.Add(row);
        return rows;
    }

    /// <summary>The web address in a word, without the signs of the sentence around it, or null.</summary>
    private static string? AddressIn(List<TextSegment> word)
    {
        string text = word.Count == 1 ? word[0].Text : string.Concat(word.Select(segment => segment.Text));
        int start = text.IndexOf("http", StringComparison.OrdinalIgnoreCase);
        return start >= 0 && LinkAddress.IsWeb(text.AsSpan(start)) ? text[start..].TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '}', '>', '"', '\'') : null;
    }

    /// <summary>The columns of a row.</summary>
    public static int WidthOf(List<TextSegment> row) => row.Sum(s => CharacterWidth.Width(s.Text));

    /// <summary>The size of wrapped rows.</summary>
    public static (int Width, int Height) SizeOf(List<List<TextSegment>> rows) => (rows.Max(WidthOf), rows.Count);

    /// <summary>Draws wrapped rows, at most <paramref name="height"/> of them, and returns the rows used.</summary>
    public static int Draw(Rendering.ScreenBuffer buffer, int x, int y, List<List<TextSegment>> rows, int height)
    {
        int used = Math.Max(0, Math.Min(rows.Count, height));
        for (int i = 0; i < used; i++)
        {
            int column = x;
            foreach (TextSegment segment in rows[i])
            {
                buffer.WriteText(column, y + i, segment.Text, segment.Style);
                column += CharacterWidth.Width(segment.Text);
            }
        }

        return used;
    }
}
