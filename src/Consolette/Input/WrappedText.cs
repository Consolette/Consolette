namespace Consolette;

/// <summary>
/// A text with several lines, broken into the rows of a window. Every row knows where it stands in the text, so the
/// cursor can move up and down in what the user sees.
/// </summary>
internal sealed class WrappedText
{
    private const int Tab = 4;

    /// <summary>One row: its place in the text without the new line, and the number of its line when it is the first row of it.</summary>
    internal readonly record struct Piece(int Start, int End, int Line);

    private readonly string _text;
    private readonly List<Piece> _rows = [];

    public WrappedText(string text, int width)
    {
        (_text, Width) = (text, Math.Max(1, width));
        int start = 0, line = 0;
        while (true)
        {
            int end = text.IndexOf('\n', start);
            Break(start, end < 0 ? text.Length : end, ++line);
            if (end < 0) break;
            start = end + 1;
        }

        Lines = line;
    }

    /// <summary>The columns for the text. The cursor may stand one column behind them.</summary>
    public int Width { get; }

    /// <summary>The number of lines, as the user typed them.</summary>
    public int Lines { get; }

    public IReadOnlyList<Piece> Rows => _rows;

    public bool IsOf(string text, int width) => ReferenceEquals(text, _text) && Width == Math.Max(1, width);

    /// <summary>Breaks one line between words. Blanks at the end of a row stay there, also when there is no room for them.</summary>
    private void Break(int start, int end, int number)
    {
        int from = start, column = 0, word = start;
        for (int i = start; i < end;)
        {
            int length = Next(i, column, out int columns);
            bool blank = _text[i] is ' ' or '\t';
            if (!blank && column + columns > Width && i > from)
            {
                int cut = word > from ? word : i;
                _rows.Add(new Piece(from, cut, from == start ? number : 0));
                (from, word) = (cut, cut);
                column = Columns(cut, i);
                continue;
            }

            column += columns;
            i += length;
            if (blank) word = i;
        }

        _rows.Add(new Piece(from, end, from == start ? number : 0));
    }

    /// <summary>The next visible character: its length and its columns.</summary>
    private int Next(int at, int column, out int columns)
    {
        if (_text[at] == '\t')
        {
            columns = Tab - column % Tab;
            return 1;
        }

        int length = CharacterWidth.NextCluster(_text.AsSpan(at), out columns);
        columns = Math.Max(1, columns);
        return length;
    }

    private int Columns(int from, int to)
    {
        int column = 0;
        for (int i = from; i < to;)
        {
            i += Next(i, column, out int columns);
            column += columns;
        }

        return column;
    }

    /// <summary>The row and the column of a place in the text.</summary>
    public (int Row, int Column) Find(int place)
    {
        int low = 0, high = _rows.Count - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_rows[middle].Start <= place) low = middle;
            else high = middle - 1;
        }

        return (low, Columns(_rows[low].Start, Math.Min(place, _rows[low].End)));
    }

    /// <summary>The place in the text at this column of a row, or at its end when the row is shorter.</summary>
    public int Place(int row, int column)
    {
        Piece piece = _rows[row];
        bool goesOn = row + 1 < _rows.Count && _rows[row + 1].Start == piece.End;
        int at = piece.Start, used = 0;
        while (at < piece.End)
        {
            int length = Next(at, used, out int columns);
            // The place behind the last character of a broken row is already the next row.
            if (used + columns > column || (goesOn && at + length >= piece.End)) break;
            used += columns;
            at += length;
        }

        return at;
    }

    /// <summary>One row in color, with the cursor when it stands in it. It is at most one column wider than <see cref="Width"/>.</summary>
    /// <param name="row">The number of the row.</param>
    /// <param name="cursor">The place of the cursor in the text, or -1.</param>
    /// <param name="normal">The look of the text.</param>
    /// <param name="atCursor">The look of the character under the cursor.</param>
    /// <param name="colors">The color of every <c>char</c>, for code.</param>
    /// <param name="marked">The part of the text that is marked.</param>
    public Row Show(int row, int cursor, UiStyle normal, UiStyle atCursor, UiStyle[]? colors = null, (int From, int To) marked = default)
    {
        Piece piece = _rows[row];
        bool here = cursor >= piece.Start && (cursor < piece.End || (cursor == piece.End && (row + 1 == _rows.Count || _rows[row + 1].Start > piece.End)));
        var shown = new Row();
        var text = new System.Text.StringBuilder();
        int column = 0;
        UiStyle style = normal;
        for (int i = piece.Start; i < piece.End;)
        {
            int length = Next(i, column, out int columns);
            UiStyle own = colors is not null && i < colors.Length ? colors[i] : normal;
            if (IsMarked(i)) own = own.AsMarked(ThemeManager.Current);
            if (own != style)
            {
                shown.Put(text.ToString(), style);
                text.Clear();
                style = own;
            }

            if (_text[i] is ' ' or '\t')
            {
                // Blanks that hang over the end are not shown. A cursor on them stands behind the row.
                columns = Math.Min(columns, Width - column);
                if (columns < 1) break;
            }

            if (here && i == cursor)
            {
                shown.Put(text.ToString(), style);
                text.Clear();
                UiStyle caret = IsMarked(i) ? Rendering.Caret.On(style) : atCursor;
                shown.Put(_text[i] == '\t' ? " " : _text.Substring(i, length), caret).Put(_text[i] == '\t' ? RowKit.Space(columns - 1) : string.Empty, style);
                here = false;
            }
            else if (_text[i] == '\t') text.Append(' ', columns);
            else text.Append(_text, i, length);

            column += columns;
            i += length;
        }

        shown.Put(text.ToString(), style);
        // A marked end of a line is one marked blank, or nobody would see it.
        bool ends = IsMarked(piece.End) && piece.End < _text.Length && _text[piece.End] == '\n';
        UiStyle end = normal.AsMarked(ThemeManager.Current);
        return here ? shown.Put(" ", ends ? Rendering.Caret.On(end) : atCursor) : ends ? shown.Put(" ", end) : shown;

        bool IsMarked(int place) => place >= marked.From && place < marked.To;
    }
}
