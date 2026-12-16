using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// A terminal in memory. It understands what this library and most programs write, and keeps the rows that scrolled out
/// of the window. <see cref="UI.Record"/> and <see cref="UI.Test"/> use it.
/// </summary>
internal sealed class MemoryOutput(int width, int height, bool interactive) : UiOutput
{
    private readonly Lock _gate = new();
    private readonly LiveStage _stage = new(drawsByItself: false);
    private readonly int _width = Math.Max(1, width), _height = Math.Max(1, height);
    private readonly Decoder _utf8 = Encoding.UTF8.GetDecoder();
    private List<Cell[]> _rows = [];
    private (List<Cell[]> Rows, int Top, int Row, int Column)? _main; // the normal screen, while a full screen is shown
    private int _top, _row, _column; // the first row of the window, and the cursor
    private UiStyle _style;
    private string _rest = string.Empty; // a code that is not complete yet

    public override bool IsInteractive => interactive;

    public override ColorMode Colors => ColorMode.TrueColor;

    public override (int Width, int Height) Size => (_width, _height);

    // Moving pictures are drawn before every key of the test, so the result never depends on the speed of the computer.
    internal override LiveStage? Stage => interactive && !UI.Plain ? _stage : null;

    /// <summary>Draws what moves, as it is now.</summary>
    public void Tick() => _stage.Tick();

    /// <summary>The last picture of a program that used the whole screen.</summary>
    public Recording? FullScreen { get; private set; }

    /// <summary>Everything that was written, also what scrolled away.</summary>
    public Recording All()
    {
        lock (_gate) return Picture(0);
    }

    /// <summary>What the window shows now.</summary>
    public Recording Window()
    {
        lock (_gate) return Picture(_top);
    }

    private Recording Picture(int first)
    {
        int last = _rows.Count;
        while (last > first && _rows[last - 1].All(c => c.Rune.Value is 0 or ' ' && c.Style.Background.Kind == ColorKind.None && !c.IsContinuation)) last--;
        var buffer = ScreenBuffer.Create(_width, Math.Max(0, last - first));
        for (int row = 0; row < buffer.Height; row++) _rows[first + row].CopyTo(buffer.Cells.AsSpan(row * _width));
        return new Recording(buffer);
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        if (!_stage.Take(this, bytes)) WriteRaw(bytes);
    }

    internal override void WriteRaw(ReadOnlySpan<byte> bytes)
    {
        var text = new char[_utf8.GetCharCount(bytes, flush: false)];
        lock (_gate) Read(new string(text, 0, _utf8.GetChars(bytes, text, flush: false)));
    }

    internal override void WriteText(string text)
    {
        // A program that ends its lines with \n alone means a new line, as every terminal shows it.
        WriteBytes(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\r\n")));
    }

    private void Read(string text)
    {
        if (_rest.Length > 0) (text, _rest) = (_rest + text, string.Empty);
        for (int i = 0; i < text.Length;)
        {
            char c = text[i];
            if (c == '\x1b')
            {
                int length = Code(text.AsSpan(i));
                if (length == 0)
                {
                    _rest = text[i..];
                    return;
                }

                i += length;
                continue;
            }

            i++;
            switch (c)
            {
                case '\r': _column = 0; break;
                case '\n': NextRow(); break;
                case '\b': _column = Math.Max(0, _column - 1); break;
                case '\t': _column = Math.Min(_width - 1, (_column / 8 + 1) * 8); break;
                case >= ' ' and not '\x7f':
                    int used = CharacterWidth.NextCluster(text.AsSpan(--i), out int columns);
                    Put(text.Substring(i, used), columns);
                    i += used;
                    break;
            }
        }
    }

    private void NextRow()
    {
        _row++;
        if (_row - _top < _height) return;
        if (_main is null) _top++;
        else
        {
            // The full screen has no rows above it.
            Row(_row);
            _rows.RemoveAt(0);
            _row--;
        }
    }

    private Cell[] Row(int row)
    {
        while (_rows.Count <= row) _rows.Add(new Cell[_width]);
        return _rows[row];
    }

    private void Put(string character, int columns)
    {
        if (columns == 0) return;
        if (_column + columns > _width)
        {
            _column = 0;
            NextRow();
        }

        // One row as a buffer: it knows what happens when half of a wide character is written over.
        Cell[] row = Row(_row);
        var line = ScreenBuffer.Create(_width, 1);
        row.CopyTo(line.Cells.AsSpan());
        line.WriteText(_column, 0, character, _style);
        line.Cells.AsSpan(0, _width).CopyTo(row);
        _column += columns; // stays behind the last column until the next character comes
    }

    /// <summary>Reads one code and returns its length, or 0 when its end is missing.</summary>
    private int Code(ReadOnlySpan<char> text)
    {
        if (text.Length < 2) return 0;
        if (text[1] == ']')
        {
            int end = text.IndexOf('\a'), other = text.IndexOf("\x1b\\");
            if (end < 0 && other < 0) return 0;
            bool bell = end >= 0 && (other < 0 || end < other);
            ReadOnlySpan<char> command = text[2..(bell ? end : other)];
            if (command.StartsWith("8;") && command[2..].IndexOf(';') is >= 0 and var from)
            {
                string address = command[(from + 3)..].ToString();
                _style = address.Length > 0 ? _style.Link(address) : _style.WithoutLink;
            }

            return bell ? end + 1 : other + 2;
        }

        if (text[1] != '[') return text[1] is '(' or ')' ? Math.Min(3, text.Length) : 2;
        int stop = 2;
        while (stop < text.Length && text[stop] is < '@' or > '~') stop++;
        if (stop == text.Length) return 0;
        Act(text[2..stop].ToString(), text[stop]);
        return stop + 1;
    }

    private void Act(string values, char what)
    {
        if (values.StartsWith('?'))
        {
            if (values.Contains("1049") && what is 'h' or 'l') Switch(what == 'h');
            return;
        }

        int[] numbers = [.. values.Split(';').Select(v => int.TryParse(v, out int n) ? n : 0)];
        int first = numbers[0], count = Math.Max(1, first), bottom = _top + _height - 1;
        _column = Math.Min(_column, _width - 1);
        switch (what)
        {
            case 'A': _row = Math.Max(_top, _row - count); break;
            case 'B': _row = Math.Min(bottom, _row + count); break;
            case 'C': _column = Math.Min(_width - 1, _column + count); break;
            case 'D': _column = Math.Max(0, _column - count); break;
            case 'G': _column = Math.Min(_width, count) - 1; break;
            case 'd': _row = Math.Min(bottom, _top + count - 1); break;
            case 'H' or 'f':
                _row = Math.Min(bottom, _top + count - 1);
                _column = Math.Clamp((numbers.Length > 1 ? numbers[1] : 1) - 1, 0, _width - 1);
                break;
            case 'K':
                Row(_row).AsSpan(first == 0 ? _column : 0, first == 0 ? _width - _column : first == 1 ? _column + 1 : _width).Clear();
                break;
            case 'J':
                if (first == 0) Row(_row).AsSpan(_column).Clear();
                int from = first == 0 ? _row + 1 : _top;
                if (first is 0 or 2 && from < _rows.Count) _rows.RemoveRange(from, _rows.Count - from);
                break;
            case 'm':
                string? link = _style.LinkAddress;
                _style = TestTerminal.Sgr(values, _style.WithoutLink);
                if (link is not null) _style = _style.Link(link);
                break;
        }
    }

    private void Switch(bool full)
    {
        if (full == _main is not null) return;
        if (full)
        {
            _main = (_rows, _top, _row, _column);
            (_rows, _top, _row, _column) = ([], 0, 0, 0);
        }
        else
        {
            FullScreen = Picture(0);
            (_rows, _top, _row, _column) = _main!.Value;
            _main = null;
        }
    }
}
