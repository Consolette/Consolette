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
    private bool _onAltScreen;
    private string _savedMainText = string.Empty;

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
            if (y == _cursorRow)
            {
                cursorRow = rows.Count + (used > width ? _cursorCol / width : 0);
                if (used > width) cursorCol = _cursorCol % width;
            }

            for (int start = 0; start == 0 || start < used; start += width)
                rows.Add([.. Enumerable.Range(start, width).Select(x => _screen.ReadCell(x, y))]);
        }

        while (rows.Count > height && rows.Count - 1 > cursorRow && rows[^1].All(c => c.Rune.Value is 0 or ' ')) rows.RemoveAt(rows.Count - 1);
        int cut = Math.Max(0, rows.Count - height);
        _screen = ScreenBuffer.Create(width, height);
        for (int y = 0; y < rows.Count - cut; y++)
        {
            for (int x = 0; x < width; x++) _screen.Put(x, y, rows[y + cut][x]);
        }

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

    private void RestoreScreen(string text)
    {
        _screen.Clear();
        _cursorCol = 0;
        _cursorRow = 0;
        string[] lines = text.Split('\n');
        for (int r = 0; r < lines.Length && r < _height; r++)
        {
            for (int c = 0; c < lines[r].Length && c < _width; c++)
            {
                _screen.WriteCell(c, r, new Rune(lines[r][c]), _activeStyle);
            }
        }

        _cursorRow = Math.Min(lines.Length, _height) - 1;
        if (_cursorRow < 0) _cursorRow = 0;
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
    public void Write(ReadOnlySpan<byte> data) => Parse(data);

    /// <summary>Feeds a string into this terminal.</summary>
    public void Write(string text) => Parse(Encoding.UTF8.GetBytes(text));

    private void Parse(ReadOnlySpan<byte> data)
    {
        int i = 0;
        while (i < data.Length)
        {
            if (data[i] == 0x1b)
            {
                if (i + 1 < data.Length && data[i + 1] == (byte)'[')
                {
                    int end = i + 2;
                    bool isPrivate = end < data.Length && data[end] == (byte)'?';
                    if (isPrivate) end++;
                    while (end < data.Length && (data[end] is <(byte)'@' or >(byte)'~')) end++;
                    if (end < data.Length)
                    {
                        ParseCsi(data[(i + 2)..end], data[end], isPrivate);
                        i = end + 1;
                        continue;
                    }

                    break; // truncated sequence
                }

                if (i + 1 < data.Length && data[i + 1] == (byte)']')
                {
                    // A command with a text, for example a link: it ends with BEL or ESC \.
                    int start = i + 2;
                    while (i < data.Length && data[i] != 7 && !(data[i] == 0x1b && i + 1 < data.Length && data[i + 1] == (byte)'\\')) i++;
                    string command = Encoding.UTF8.GetString(data[Math.Min(start, i)..i]);
                    if (command.StartsWith("9;4;", StringComparison.Ordinal))
                        TabProgress = command[4..].StartsWith('0') ? null : command[4..];
                    i += i < data.Length && data[i] == 7 ? 1 : 2;
                    continue;
                }

                i += 2; // other two-character escapes: skip
                continue;
            }

            // Control characters.
            if (data[i] == (byte)'\r')
            {
                _cursorCol = 0;
                _wrapNext = false;
                i++;
                continue;
            }

            if (data[i] == (byte)'\n')
            {
                LineFeed();
                i++;
                continue;
            }

            if (data[i] == (byte)'\b')
            {
                _cursorCol = Math.Max(0, _cursorCol - 1);
                i++;
                continue;
            }

            // Everything up to the next control character is text.
            int length = data[i..].IndexOfAnyInRange((byte)0, (byte)0x1f);
            if (length < 0) length = data.Length - i;
            string text = Encoding.UTF8.GetString(data.Slice(i, length));
            for (int at = 0; at < text.Length;)
            {
                int used = CharacterWidth.NextCluster(text.AsSpan(at), out int columns);
                Place(text.Substring(at, used), columns);
                at += used;
            }

            i += Math.Max(1, length); // other control characters show nothing
        }
    }

    private readonly record struct ParsedCsi(int Param1, int Param2, char Final);

    private void ParseCsi(ReadOnlySpan<byte> params_, byte finalByte, bool isPrivate = false)
    {
        char final = (char)finalByte;
        string paramText = Encoding.ASCII.GetString(params_);

        if (isPrivate)
        {
            switch (final)
            {
                case 'h': // DEC private mode set
                    if (paramText.Contains("25")) CursorVisible = true;
                    if (paramText.Contains("1049"))
                    {
                        if (!_onAltScreen)
                        {
                            _savedMainText = GetScreenText();
                            _onAltScreen = true;
                        }

                        _screen.Clear();
                        _cursorRow = 0;
                        _cursorCol = 0;
                    }

                    break;
                case 'l': // DEC private mode reset
                    if (paramText.Contains("25")) CursorVisible = false;
                    if (paramText.Contains("1049") && _onAltScreen)
                    {
                        _onAltScreen = false;
                        RestoreScreen(_savedMainText);
                    }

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
                if (ParseSingle(paramText, 0) is 2) _screen.Clear();
                else _screen.Cells.AsSpan(Math.Min(_cursorRow * _width + _cursorCol, _screen.Cells.Length)).Clear();
                break;
            case 'K':
                EraseLine();
                break;
            case 'm':
                ApplySgr(paramText);
                break;
            default:
                break; // unhandled: ignore
        }
    }

    private void EraseLine()
    {
        for (int col = _cursorCol; col < _width; col++)
        {
            _screen.WriteCell(col, _cursorRow, new Rune(' '), UiStyle.Plain.On(_activeStyle.Background));
        }
    }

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

    private void ApplySgr(string paramText) => _activeStyle = Sgr(paramText, _activeStyle);

    /// <summary>The style after a code such as <c>1;38;5;208</c>.</summary>
    internal static UiStyle Sgr(string paramText, UiStyle style)
    {
        var parts = paramText.Split(';', StringSplitOptions.None);
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], out int code)) continue;
            switch (code)
            {
                case 0: style = UiStyle.Plain; break;
                case 1: style = style.WithBold(); break;
                case 2: style = style.WithDim(); break;
                case 3: style = style.WithItalic(); break;
                case 4: style = style.WithUnderline(); break;
                case 5: style = style.WithBlink(); break;
                case 7: style = style.WithReverse(); break;
                case 9: style = style.WithStrike(); break;
                case 53: style = style.WithOverline(); break;
                case 22: style = style.WithBold(false).WithDim(false); break;
                case 23: style = style.WithItalic(false); break;
                case 24: style = style.WithUnderline(false); break;
                case 27: style = style.WithReverse(false); break;
                case 39: style = style.WithForeground(UiColor.None); break;
                case 49: style = style.WithBackground(UiColor.None); break;
                case 38 when i + 2 < parts.Length && int.TryParse(parts[i + 1], out int kind38) && kind38 == 5
                              && int.TryParse(parts[i + 2], out int idx256):
                    style = style.WithForeground(UiColor.Ansi256((byte)idx256));
                    i += 2;
                    break;
                case 48 when i + 2 < parts.Length && int.TryParse(parts[i + 1], out int kind48) && kind48 == 5
                              && int.TryParse(parts[i + 2], out int idx256b):
                    style = style.WithBackground(UiColor.Ansi256((byte)idx256b));
                    i += 2;
                    break;
                case 38 when i + 4 < parts.Length && int.TryParse(parts[i + 1], out int kind38b) && kind38b == 2
                              && int.TryParse(parts[i + 2], out int r) && int.TryParse(parts[i + 3], out int g)
                              && int.TryParse(parts[i + 4], out int b2):
                    style = style.WithForeground(UiColor.Rgb((byte)r, (byte)g, (byte)b2));
                    i += 4;
                    break;
                case 48 when i + 4 < parts.Length && int.TryParse(parts[i + 1], out int kind48b) && kind48b == 2
                              && int.TryParse(parts[i + 2], out int r2) && int.TryParse(parts[i + 3], out int g2)
                              && int.TryParse(parts[i + 4], out int b3):
                    style = style.WithBackground(UiColor.Rgb((byte)r2, (byte)g2, (byte)b3));
                    i += 4;
                    break;
                default:
                    if (code is >= 30 and <= 37) style = style.WithForeground(UiColor.Ansi16((byte)(code - 30)));
                    else if (code is >= 90 and <= 97) style = style.WithForeground(UiColor.Ansi16((byte)(code - 90 + 8)));
                    else if (code is >= 40 and <= 47) style = style.WithBackground(UiColor.Ansi16((byte)(code - 40)));
                    else if (code is >= 100 and <= 107) style = style.WithBackground(UiColor.Ansi16((byte)(code - 100 + 8)));
                    break;
            }
        }

        return style;
    }

    private sealed class Output(TestTerminal terminal) : ITerminalOutput
    {
        public long BytesWritten { get; private set; }

        public void Write(ReadOnlySpan<byte> data)
        {
            terminal.Parse(data);
            BytesWritten += data.Length;
        }

        public void Flush() { }

        public void Dispose() { }
    }
}