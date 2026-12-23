namespace Consolette;

/// <summary>
/// Breaks text into rows, see <see cref="TextLayout.Wrap"/>. It works with places in the text and makes one string for a
/// whole piece of a row, not one for every word, so also a very long text is quick.
/// </summary>
internal sealed class TextBreaker(int width)
{
    private readonly List<Row> _rows = [];
    private readonly List<Piece> _row = [], _spaces = [], _word = [];
    private int _column, _spaceColumns, _wordColumns;

    /// <summary>A part of a text, from the start to before the end.</summary>
    private readonly record struct Piece(string Text, int Start, int End, UiStyle Style)
    {
        public int Length => End - Start;

        public ReadOnlySpan<char> Span => Text.AsSpan(Start, Length);

        public override string ToString() => Length == Text.Length ? Text : Text[Start..End];
    }

    /// <summary>Adds text. The last word waits, because the next text can continue it.</summary>
    public void Add(TextSegment run)
    {
        string text = run.Text.Contains('\r') ? run.Text.Replace("\r\n", "\n") : run.Text;
        for (int start = 0, end; start < text.Length; start = end)
        {
            ReadOnlySpan<char> rest = text.AsSpan(start);
            switch (rest[0])
            {
                case '\n':
                    PutWord();
                    PutSpaces();
                    NewRow();
                    end = start + 1;
                    break;
                case '\t':
                    // A tab goes to the next column that can be divided by four.
                    PutWord();
                    string tab = RowKit.Space(4 - (_column + _spaceColumns) % 4);
                    AddSpaces(new Piece(tab, 0, tab.Length, run.Style));
                    end = start + 1;
                    break;
                case ' ':
                    PutWord();
                    end = EndOf(rest.IndexOfAnyExcept(' '));
                    AddSpaces(new Piece(text, start, end, run.Style));
                    break;
                default:
                    end = EndOf(rest.IndexOfAny(' ', '\t', '\n'));
                    var word = new Piece(text, start, end, run.Style);
                    _word.Add(word);
                    _wordColumns += CharacterWidth.Width(word.Span);
                    break;
            }

            int EndOf(int found) => found < 0 ? text.Length : start + found;
        }
    }

    /// <summary>All rows. There is always at least one.</summary>
    public List<Row> Finish()
    {
        PutWord();
        PutSpaces();
        NewRow();
        return _rows;
    }

    private void AddSpaces(Piece spaces)
    {
        _spaces.Add(spaces);
        _spaceColumns += spaces.Length;
    }

    private void PutSpaces()
    {
        foreach (Piece spaces in _spaces)
        {
            int count = Math.Min(spaces.Length, width - _column);
            if (count <= 0) break;
            Put(spaces with { End = spaces.Start + count });
            _column += count;
        }

        ForgetSpaces();
    }

    private void ForgetSpaces()
    {
        _spaces.Clear();
        _spaceColumns = 0;
    }

    private void PutWord()
    {
        if (_word.Count == 0) return;
        if (_column > 0 && _column + _spaceColumns + _wordColumns > width)
        {
            ForgetSpaces();
            NewRow();
        }

        PutSpaces();
        if (_column + _wordColumns <= width)
        {
            foreach (Piece piece in _word) Put(piece);
            _column += _wordColumns;
        }
        else
        {
            // A web address in several rows can still be opened: every piece has the whole address.
            string? address = AddressIn(string.Concat(_word));
            foreach (Piece piece in _word)
                PutBroken(address is null || piece.Style.Target is not null ? piece : piece with { Style = piece.Style.Link(address) });
        }

        _word.Clear();
        _wordColumns = 0;
    }

    private void PutBroken(Piece word)
    {
        bool simple = CharacterWidth.IsSimple(word.Span);
        int start = word.Start, end = word.Start;
        while (end < word.End)
        {
            // Simple characters go as many as there is room for, others one by one.
            int columns = Math.Clamp(width - _column, 1, word.End - end);
            int length = simple ? columns : CharacterWidth.NextCluster(word.Text.AsSpan(end, word.End - end), out columns);
            if (_column + columns > width && _column > 0)
            {
                Put(word with { Start = start, End = end });
                start = end;
                NewRow();
                continue;
            }

            end += length;
            if (columns > width)
            {
                // A wide character in a single column.
                Put(new Piece("…", 0, 1, word.Style));
                columns = width;
                start = end;
            }

            _column += columns;
        }

        Put(word with { Start = start, End = end });
    }

    private void Put(Piece piece)
    {
        if (piece.Length == 0) return;
        if (_row.Count > 0 && _row[^1] is var last && ReferenceEquals(last.Text, piece.Text) && last.End == piece.Start && last.Style == piece.Style)
            _row[^1] = last with { End = piece.End };
        else
            _row.Add(piece);
    }

    private void NewRow()
    {
        var row = new Row(_row.Count);
        foreach (Piece piece in _row) row.Add(new TextSegment(piece.ToString(), piece.Style));
        _rows.Add(row);
        _row.Clear();
        _column = 0;
    }

    /// <summary>The web address in a word, without the signs of the sentence around it, or null.</summary>
    private static string? AddressIn(string word)
    {
        int start = word.IndexOf("http", StringComparison.OrdinalIgnoreCase);
        return start >= 0 && LinkAddress.IsWeb(word.AsSpan(start)) ? word[start..].TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '}', '>', '"', '\'') : null;
    }
}
