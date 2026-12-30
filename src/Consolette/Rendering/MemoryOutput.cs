using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// A terminal in memory. It understands what this library and most programs write, and keeps the rows that scrolled out
/// of the window. <see cref="UI.Record"/> and <see cref="UI.Test"/> use it. With a camera it is for <see cref="UI.Film"/>, and time passes.
/// </summary>
internal sealed class MemoryOutput(int width, int height, bool interactive, FilmCamera? camera = null) : UiOutput
{
    private readonly Lock _gate = new();
    private readonly LiveStage _stage = new(drawsByItself: false);
    private readonly LeapClock _clock = new();
    private readonly int _width = Math.Max(1, width), _height = Math.Max(1, height);
    private readonly Decoder _utf8 = Encoding.UTF8.GetDecoder();
    private readonly HashSet<LinkTarget> _links = []; // the links of all rows
    private List<Cell[]> _rows = [];
    private (List<Cell[]> Rows, int Top, int Row, int Column)? _main; // the normal screen, while a full screen is shown
    private int _top, _row, _column; // the first row of the window, and the cursor
    private UiStyle _style;
    private string _rest = string.Empty; // a code that is not complete yet

    public override bool IsInteractive => interactive;

    public override ColorMode Colors => ColorMode.TrueColor;

    public override TimeProvider Clock => camera?.Clock ?? _clock;

    /// <summary>True for a test, where no time passes.</summary>
    public bool IsTest => camera is null;

    /// <summary>A test does not wait for a time. In a film it passes.</summary>
    public void Pass(TimeSpan time) => camera?.Pass(this, time);

    /// <summary>A picture for the film.</summary>
    public void Look()
    {
        lock (_gate) camera?.Take(() => Picture(_top));
    }

    /// <summary>The program gets this key next.</summary>
    public void BeforeKey(ConsoleKeyInfo key) => camera?.BeforeKey(this, key);

    public override (int Width, int Height) Size => (_width, _height);

    // Moving pictures are drawn before every key of the test, so the result never depends on the speed of the computer.
    internal override LiveStage? OwnStage => interactive && !UI.Plain ? _stage : null;

    internal override bool HasCursor => false;

    /// <summary>Draws what moves, as it is now.</summary>
    public void Tick() => _stage.Here.Tick();

    /// <summary>Lets this time pass at once.</summary>
    public void Leap(TimeSpan time) => _clock.Leap(time);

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
        while (last > first && _rows[last - 1].All(c => c.Rune.Value is 0 or ' ' && c.Background.Kind == ColorKind.None && !c.IsContinuation)) last--;
        var buffer = ScreenBuffer.Create(_width, Math.Max(0, last - first));
        for (int row = 0; row < buffer.Height; row++) buffer.SetRow(row, _rows[first + row], _links);
        return new Recording(buffer);
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        if (!_stage.Take(this, bytes)) WriteRaw(bytes);
    }

    internal override void WriteRaw(ReadOnlySpan<byte> bytes)
    {
        var text = new char[_utf8.GetCharCount(bytes, flush: false)];
        lock (_gate)
        {
            var codes = new string(text, 0, _utf8.GetChars(bytes, text, flush: false));
            camera?.Write(codes, () => Picture(_top));
            Read(codes);
        }
    }

    internal override void WriteText(string text)
    {
        // A program that ends its lines with \n alone means a new line, as every terminal shows it.
        WriteBytes(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n").Replace("\n", "\r\n")));
    }

    private void Read(string text)
    {
        if (_rest.Length > 0) (text, _rest) = (_rest + text, string.Empty);
        for (int i = 0; i < text.Length;)
        {
            char c = text[i];
            if (c == '\x1b')
            {
                int length = EscapeCodes.Length(text.AsSpan(i), out bool complete);
                if (!complete)
                {
                    _rest = text[i..];
                    return;
                }

                Code(text.AsSpan(i, length));
                i += length;
                continue;
            }

            i++;
            switch (c)
            {
                case '\r': _column = 0; break;
                case '\n': NextRow(); break;
                case '\b': _column = Math.Max(0, Math.Min(_column, _width - 1) - 1); break;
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

        Line(_row).WriteText(_column, 0, character, _style);
        _column += columns; // stays behind the last column until the next character comes
    }

    /// <summary>One row as a buffer: it knows what happens when half of a wide character is written over.</summary>
    private ScreenBuffer Line(int row) => ScreenBuffer.Over(Row(row), _links);

    private void Code(ReadOnlySpan<char> code)
    {
        if (code.StartsWith("\x1b[") && code[^1] != 'm') Act(code[2..^1].ToString(), code[^1]);
        else _style = EscapeCodes.Apply(_style, code); // a color never moves the cursor
    }

    /// <summary>Makes a part of a row empty: 0 from the cursor on, 1 up to the cursor, else all of it.</summary>
    private void Erase(int part) => Line(_row).Erase(part == 0 ? _column : 0, 0, part == 0 ? _width - _column : part == 1 ? _column + 1 : _width);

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
            case 'K': Erase(first); break;
            case 'J':
                if (first is 0 or 1) Erase(first);
                for (int row = _top; first == 1 && row < _row; row++) Row(row).AsSpan().Clear();
                int from = first == 0 ? _row + 1 : _top;
                if (first is 0 or 2 && from < _rows.Count) _rows.RemoveRange(from, _rows.Count - from);
                break;
        }
    }

    /// <summary>The clock of the computer, but a test can jump over the time that it does not want to wait for.</summary>
    private sealed class LeapClock : TimeProvider
    {
        private long _ticks;

        public override long GetTimestamp() => base.GetTimestamp() + (long)(Interlocked.Read(ref _ticks) * (TimestampFrequency / (double)TimeSpan.TicksPerSecond));

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddTicks(Interlocked.Read(ref _ticks));

        public void Leap(TimeSpan time) => Interlocked.Add(ref _ticks, time.Ticks);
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
