using System.Buffers;
using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// An in-memory terminal for testing. Feed it escape-code output (or use it as the
/// <see cref="ITerminalOutput"/> of the library) and ask what the screen looks like.
/// Understands the subset of escape codes the library itself emits plus common ones
/// (cursor movement, erase, SGR colors as opaque state).
/// </summary>
public sealed class TestTerminal
{
    private ScreenBuffer _screen;
    private readonly List<StyleEvent> _styleEvents = [];
    private int _cursorCol;
    private int _cursorRow;
    private UiStyle _activeStyle;
    private int _width;
    private int _height;
    private bool _wrapNext; // the last column is written: the next character starts a new row
    private (ScreenBuffer Screen, int Row, int Column)? _main; // the normal screen, while a full screen is shown

    /// <summary>A write that happened with a non-default style.</summary>
    public readonly record struct StyleEvent(int Row, int Col, UiStyle Style);

    /// <summary>Creates a test terminal with the given size.</summary>
    public TestTerminal(int width = 80, int height = 24)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        _width = width;
        _height = height;
        _screen = ScreenBuffer.Create(width, height);
    }

    /// <summary>Width in columns.</summary>
    public int Width => _width;

    /// <summary>Height in rows.</summary>
    public int Height => _height;

    /// <summary>Current cursor column (0-based).</summary>
    public int CursorColumn => _cursorCol;

    /// <summary>Current cursor row (0-based).</summary>
    public int CursorRow => _cursorRow;

    /// <summary>False while the program hides the cursor.</summary>
    public bool CursorVisible { get; private set; } = true;

    /// <summary>What the tab or the taskbar shows: "1;40" is 40 percent, null is nothing.</summary>
    public string? TabProgress { get; private set; }

    /// <summary>The title of the window, null when the program has not set one or has given it back.</summary>
    public string? WindowTitle { get; private set; }

    /// <summary>The style currently active on the terminal.</summary>
    public UiStyle ActiveStyle => _activeStyle;

    /// <summary>Creates an <see cref="ITerminalOutput"/> that renders into this terminal.</summary>
    public ITerminalOutput CreateOutput() => new Output(this);

    /// <summary>Returns the text of one row (trailing blanks included up to the last non-blank).</summary>
    public string GetRowText(int row)
    {
        if ((uint)row >= (uint)_height) throw new ArgumentOutOfRangeException(nameof(row));
        var sb = new StringBuilder();
        int lastNonBlank = 0;
        for (int col = 0; col < _width; col++)
        {
            var cell = _screen.ReadCell(col, row);
            sb.Append(cell.Text);
            if (cell.Rune.Value != 0 && cell.Rune.Value != ' ') lastNonBlank = sb.Length;
        }

        return sb.ToString(0, lastNonBlank);
    }

    /// <summary>Returns all rows as text (trailing blanks trimmed per row).</summary>
    public IReadOnlyList<string> GetRows()
    {
        var rows = new string[_height];
        for (int r = 0; r < _height; r++) rows[r] = GetRowText(r);
        return rows;
    }

    /// <summary>Returns the whole screen as one string with rows separated by newlines.</summary>
    public string GetScreenText() => string.Join('\n', GetRows());

    /// <summary>
    /// Gives the window another size. Like most terminals it wraps rows that are too long for a narrower window,
    /// and moves the text up when there is not enough room for all rows.
    /// </summary>
    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        var rows = new List<Cell[]>();
        int cursorRow = 0, cursorCol = Math.Min(_cursorCol, width - 1);
        for (int y = 0; y < _height; y++)
        {
            int used = _width;
            while (used > 0 && _screen.ReadCell(used - 1, y) is { IsContinuation: false, Rune.Value: 0 or ' ' }) used--;
            if (y == _cursorRow && used <= width) cursorRow = rows.Count;
            for (int start = 0, end; start == 0 || start < used; start = end)
            {
                // A wide character that does not fit goes to the next row with both halves.
                end = start + width;
                while (end > start + 1 && _screen.ReadCell(end, y).IsContinuation) end--;
                if (y == _cursorRow && used > width && _cursorCol >= start && _cursorCol < end) (cursorRow, cursorCol) = (rows.Count, _cursorCol - start);
                rows.Add([.. Enumerable.Range(start, width).Select(x => x < end ? _screen.ReadCell(x, y) : default)]);
            }
        }

        while (rows.Count > height && rows.Count - 1 > cursorRow && rows[^1].All(c => c.Rune.Value is 0 or ' ')) rows.RemoveAt(rows.Count - 1);
        int cut = Math.Max(0, rows.Count - height);
        var screen = ScreenBuffer.Create(width, height);
        for (int y = 0; y < rows.Count - cut; y++)
        {
            for (int x = 0; x < width; x++) screen.Put(x, y, rows[y + cut][x]);
        }

        _screen = screen; // only now: the one before holds the links of these cells
        (_width, _height, _wrapNext) = (width, height, false);
        (_cursorCol, _cursorRow) = (cursorCol, Math.Clamp(cursorRow - cut, 0, height - 1));
    }

    /// <summary>One line down. In the last row everything moves up instead.</summary>
    private void LineFeed()
    {
        _wrapNext = false;
        if (_cursorRow < _height - 1)
        {
            _cursorRow++;
            return;
        }

        Cell[] cells = _screen.Cells;
        Array.Copy(cells, _width, cells, 0, cells.Length - _width);
        Array.Clear(cells, cells.Length - _width, _width);
    }

    /// <summary>Shows an empty screen, and later the normal one again as it was.</summary>
    private void Switch(bool full)
    {
        if (full)
        {
            _main ??= (_screen, _cursorRow, _cursorCol);
            _screen = ScreenBuffer.Create(_width, _height);
            (_cursorRow, _cursorCol) = (0, 0);
        }
        else if (_main is { } main)
        {
            _screen = ScreenBuffer.Create(_width, _height);
            _screen.Copy(main.Screen, 0, 0); // the window can have another size now
            (_cursorRow, _cursorCol) = (Math.Min(main.Row, _height - 1), Math.Min(main.Column, _width - 1));
            _main = null;
        }

        _wrapNext = false;
    }

    /// <summary>The rows up to the last one that shows something, with their colors.</summary>
    internal UiComponent Picture()
    {
        List<Row> rows = RowKit.FromBuffer(_screen);
        while (rows.Count > 0 && rows[^1].All(s => string.IsNullOrWhiteSpace(s.Text))) rows.RemoveAt(rows.Count - 1);
        return new Still(rows);
    }

    private sealed class Still(List<Row> rows) : UiBlock<Still>
    {
        private protected override List<Row> Layout(int width, UiTheme theme) => [.. rows];
    }

    /// <summary>Finds the row whose text contains <paramref name="text"/>, or -1.</summary>
    public int FindRow(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (int r = 0; r < _height; r++)
            if (GetRowText(r).Contains(text, StringComparison.Ordinal)) return r;
        return -1;
    }

    /// <summary>Returns the style of the cell at (column, row).</summary>
    public UiStyle GetStyle(int column, int row)
    {
        var cell = _screen.ReadCell(column, row);
        return cell.IsContinuation ? _activeStyle : cell.Style;
    }

    /// <summary>Returns every (row, col, style) written with a non-default style, in order.</summary>
    public IReadOnlyList<StyleEvent> StyledWrites => _styleEvents;

    /// <summary>Feeds raw bytes (as the library would emit them) into this terminal.</summary>
    public void Write(ReadOnlySpan<byte> data) => Write(Encoding.UTF8.GetString(data));

    /// <summary>Feeds a string into this terminal.</summary>
    public void Write(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (int i = 0; i < text.Length;)
        {
            ReadOnlySpan<char> rest = text.AsSpan(i);
            int length = 1;
            switch (rest[0])
            {
                case '\x1b':
                    length = EscapeCodes.Length(rest, out bool complete);
                    if (complete) Act(rest[..length]);
                    break;
                case '\r':
                    _cursorCol = 0;
                    _wrapNext = false;
                    break;
                case '\n':
                    LineFeed();
                    break;
                case '\b':
                    _cursorCol = Math.Max(0, _cursorCol - 1);
                    _wrapNext = false;
                    break;
                case '\t':
                    _cursorCol = Math.Min(_width - 1, (_cursorCol / 8 + 1) * 8);
                    break;
                case >= ' ': // other control characters show nothing
                    length = CharacterWidth.NextCluster(rest, out int columns);
                    Place(text.Substring(i, length), columns);
                    break;
            }

            i += length;
        }
    }

    private void Act(ReadOnlySpan<char> code)
    {
        if (code.StartsWith("\x1b["))
        {
            bool isPrivate = code[2] == '?';
            ParseCsi(code[2..^1].ToString(), code[^1], isPrivate);
        }
        else if (code.StartsWith("\x1b]9;4;"))
        {
            string progress = code[6..].TrimEnd("\a\x1b\\").ToString();
            TabProgress = progress.StartsWith('0') ? null : progress;
        }
        else if (code.StartsWith("\x1b]0;") || code.StartsWith("\x1b]2;"))
        {
            string title = code[4..].TrimEnd("\a\x1b\\").ToString();
            WindowTitle = title.Length == 0 ? null : title;
        }
    }

    private void ParseCsi(string paramText, char final, bool isPrivate)
    {
        if (isPrivate)
        {
            switch (final)
            {
                case 'h': // DEC private mode set
                    if (paramText.Contains("25")) CursorVisible = true;
                    if (paramText.Contains("1049")) Switch(full: true);
                    break;
                case 'l': // DEC private mode reset
                    if (paramText.Contains("25")) CursorVisible = false;
                    if (paramText.Contains("1049")) Switch(full: false);
                    break;
                default:
                    break; // other private modes: ignore
            }

            return;
        }

        if (final is not 'm') _wrapNext = false;
        switch (final)
        {
            case 'H':
            case 'f':
            {
                var (a, b) = ParseParams(paramText);
                _cursorRow = Math.Clamp(a - 1, 0, _height - 1);
                _cursorCol = Math.Clamp(b - 1, 0, _width - 1);
                break;
            }
            case 'A':
                _cursorRow = Math.Max(0, _cursorRow - ParseSingle(paramText, 1));
                break;
            case 'B':
                _cursorRow = Math.Min(_height - 1, _cursorRow + ParseSingle(paramText, 1));
                break;
            case 'C':
                _cursorCol = Math.Min(_width - 1, _cursorCol + ParseSingle(paramText, 1));
                break;
            case 'D':
                _cursorCol = Math.Max(0, _cursorCol - ParseSingle(paramText, 1));
                break;
            case 'J':
            {
                int part = ParseSingle(paramText, 0);
                for (int row = part == 0 ? _cursorRow + 1 : 0; row < (part == 1 ? _cursorRow : _height); row++) _screen.Erase(0, row, _width);
                (int from, int to) = Erased(part);
                _screen.Erase(from, _cursorRow, to - from);
                break;
            }
            case 'K':
            {
                (int from, int to) = Erased(ParseSingle(paramText, 0));
                _screen.FillRun(from, _cursorRow, to - from, new Rune(' '), UiStyle.Plain.On(_activeStyle.Background));
                break;
            }
            case 'G':
                _cursorCol = Math.Min(_width, ParseSingle(paramText, 1)) - 1;
                break;
            case 'd':
                _cursorRow = Math.Min(_height, ParseSingle(paramText, 1)) - 1;
                break;
            case 'm':
                _activeStyle = EscapeCodes.Apply(_activeStyle, $"\x1b[{paramText}m");
                break;
            default:
                break; // unhandled: ignore
        }
    }

    /// <summary>The columns that a code erases in the row of the cursor: 0 from the cursor on, 1 up to the cursor, else all.</summary>
    private (int From, int To) Erased(int part) => (part == 0 ? _cursorCol : 0, part == 1 ? _cursorCol + 1 : _width);

    private void Place(string character, int columns)
    {
        if (_cursorRow >= _height || columns == 0) return;
        if (_wrapNext || _cursorCol + columns > _width)
        {
            LineFeed();
            _cursorCol = 0;
        }

        _screen.WriteText(_cursorCol, _cursorRow, character, _activeStyle);
        if (!_activeStyle.IsEmpty)
            _styleEvents.Add(new StyleEvent(_cursorRow, _cursorCol, _activeStyle));
        _cursorCol += columns;
        if (_cursorCol < _width) return;
        _cursorCol = _width - 1;
        _wrapNext = true;
    }

    private static (int, int) ParseParams(string text)
    {
        int a = 1, b = 1;
        var parts = text.Split(';', StringSplitOptions.None);
        if (parts.Length > 0 && int.TryParse(parts[0], out int p1)) a = p1;
        if (parts.Length > 1 && int.TryParse(parts[1], out int p2)) b = p2;
        return (a, b);
    }

    private static int ParseSingle(string text, int fallback) =>
        int.TryParse(text, out int v) && v > 0 ? v : fallback;

    private sealed class Output(TestTerminal terminal) : ITerminalOutput
    {
        public long BytesWritten { get; private set; }

        public void Write(ReadOnlySpan<byte> data)
        {
            terminal.Write(data);
            BytesWritten += data.Length;
        }

        public void Flush() { }

        public void Dispose() { }
    }
}
