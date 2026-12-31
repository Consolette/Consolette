using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// Diffs two screen buffers and produces the terminal byte stream that
/// transforms the previous one into the current one.
/// The diff assumes the cursor is at row 0, column 0 of the frame: rows are
/// reached with <c>\r\n</c>, columns with <c>CSI nC</c>/<c>CSI nD</c> — spaces are
/// never written just to move. Every style sequence starts with <c>0;</c>, so a
/// new style always switches off the previous one. When <c>SetEndWithNewline</c>
/// is set, the cursor is moved down to the last row of the frame and a
/// <c>\r\n</c> is emitted: a frame with N rows always occupies exactly N lines.
/// <see cref="CursorRow"/> reports where the cursor ended relative to the frame
/// start, so callers that redraw in place can move up exactly that many rows.
/// A diff of identical buffers produces zero bytes and leaves <see cref="CursorRow"/>
/// at 0.
/// </summary>
public sealed class FrameDiff
{
    private byte[] _buffer;
    private int _length;
    private bool _endWithNewline;
    private int _virtualRow;
    private int _virtualCol;
    private int _lastWrittenRow = -1;

    /// <summary>Compares pictures and writes only what is different.</summary>
    public FrameDiff()
    {
        _buffer = new byte[256];
    }

    /// <summary>
    /// Appends a carriage return + line feed after the diff so the cursor returns
    /// to column 1 of a new line below the last written line. The cursor is first
    /// moved down to the last row of the frame, so a frame with N rows always
    /// occupies exactly N lines regardless of which cells changed.
    /// </summary>
    public void SetEndWithNewline(bool value) => _endWithNewline = value;

    /// <summary>
    /// Erases the end of a row with one code instead of writing spaces over it. A terminal that wraps long rows in a
    /// narrower window then knows that nothing stands there.
    /// </summary>
    internal bool ErasesLineEnds { get; init; }

    /// <summary>The number of bytes produced by the last <see cref="Compute"/> call.</summary>
    public int Length => _length;

    /// <summary>The bytes produced by the last <see cref="Compute"/> call.</summary>
    public ReadOnlySpan<byte> Bytes => _buffer.AsSpan(0, _length);

    /// <summary>
    /// The 0-based row of the frame where the cursor ended after the last diff,
    /// relative to the frame start (0 when nothing was written). Redraw-in-place
    /// callers move up <see cref="CursorRow"/> rows and emit <c>\r</c> to return
    /// to the frame's top-left.
    /// </summary>
    public int CursorRow => _virtualRow;

    /// <summary>Reuses the internal byte buffer (for callers that want to keep results).</summary>
    public void Reset()
    {
        _length = 0;
        _virtualRow = 0;
        _virtualCol = 0;
        _lastWrittenRow = -1;
        _endWithNewline = false;
    }

    /// <summary>
    /// Computes the diff. When <paramref name="current"/> is larger than
    /// <paramref name="previous"/> the diff assumes the screen was cleared first
    /// (emit <c>CSI 2J</c>), which the live engine handles by full redraws on resize.
    /// </summary>
    public void Compute(ScreenBuffer previous, ScreenBuffer current, ColorMode mode)
    {
        _length = 0;
        if (previous.Width != current.Width || previous.Height != current.Height)
        {
            // The previous frame does not describe this screen (the terminal was
            // resized, or this is the first frame): clear and paint every cell.
            Ensure(32);
            WriteAscii("\x1b[2J\x1b[H");
            ComputeCells(ScreenBuffer.Create(current.Width, current.Height), current, mode);
            return;
        }

        ComputeCells(previous, current, mode);
    }

    /// <summary>True when the cells are the same byte for byte. A cell has only numbers and no gaps between them.</summary>
    internal static bool SameBytes(ReadOnlySpan<Cell> first, ReadOnlySpan<Cell> second) =>
        System.Runtime.InteropServices.MemoryMarshal.AsBytes(first).SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(second));

    private void ComputeCells(ScreenBuffer previous, ScreenBuffer current, ColorMode mode)
    {
        int width = current.Width;
        int compared = current.Width * current.Height; // a growing buffer has a longer array
        Cell[] oldCells = previous.Cells;
        Cell[] newCells = current.Cells;

        // The cursor is assumed to be at row 0, column 0 of the frame. Every
        // moved-down cell gets a full "\r\n" (CR keeps column-1 alignment when
        // autowrap is off; the LF scrolls like Console.WriteLine); forward column
        // moves are CSI nC, backward moves CSI nD — spaces are never written to
        // move. Each changed cell emits its style sequence unless the exact same
        // sequence was just emitted; an empty style emits the reset. The first
        // visible cell always emits, because the terminal's active style is unknown.
        _virtualRow = 0;
        _virtualCol = 0;
        _lastWrittenRow = -1;
        Cell emitted = default; // has the style that the terminal has now
        bool emittedAny = false;
        int openLink = 0;

        for (int i = 0; i < compared; i++)
        {
            // Most rows of a picture that moves stay as they are.
            if (i % width == 0 && SameBytes(oldCells.AsSpan(i, width), newCells.AsSpan(i, width)))
            {
                i += width - 1;
                continue;
            }

            ref readonly Cell next = ref newCells[i];
            ref readonly Cell old = ref oldCells[i];
            if (next.Equals(old))
                continue;

            int row = i / width;
            int col = i % width;

            // Blank-over-blank is skippable: an empty cell is empty on screen.
            // A change INTO or OUT OF empty still paints, because the terminal's
            // previous content is unknown (a style may have been left active).
            if (next.IsEmpty && old.IsEmpty)
                continue;

            // The second half of a wide character is written with its first half.
            if (next.IsContinuation) continue;

            // Move down to the cell's row — never write spaces to move.
            if (row > _virtualRow)
            {
                Ensure(8);
                WriteRelativeLines(row - _virtualRow);
            }

            if (col > _virtualCol)
            {
                Ensure(8);
                WriteRelativeColumns(col - _virtualCol);
            }
            else if (col < _virtualCol)
            {
                Ensure(8);
                WriteBackColumns(_virtualCol - col);
            }

            if (ErasesLineEnds && next.IsEmpty && RestIsEmpty(newCells, i, (row + 1) * width))
            {
                if (openLink != 0) WriteUtf8(LinkTarget.End); // the next text can have this style too, but not the link
                openLink = 0;
                WriteUtf8(emittedAny && emitted.HasStyleOf(default) ? "\x1b[K" : "\x1b[0m\x1b[K");
                (emitted, emittedAny) = (default, true);
                _lastWrittenRow = row;
                i = (row + 1) * width - 1;
                continue;
            }

            // Emit style change only when the sequence differs from the one last
            // emitted. Empty styles emit the reset so they switch the previous
            // style off. The first visible cell always emits.
            if (!emittedAny || !next.HasStyleOf(emitted))
            {
                UiStyle style = next.Style;
                if (next.LinkNumber != openLink && mode != ColorMode.None)
                {
                    openLink = next.LinkNumber;
                    WriteUtf8(style.Target?.Code ?? LinkTarget.End);
                }

                StyleSequence seq = StyleSequence.For(style, mode);
                Ensure(seq.Utf8.Length);
                seq.Utf8.CopyTo(_buffer.AsSpan(_length));
                _length += seq.Utf8.Length;
                (emitted, emittedAny) = (next, true);
            }

            _lastWrittenRow = row;
            Ensure(4);
            _virtualCol = col + 1;
            // The cursor is behind a wide character after it, also when its second half did not change.
            while (_virtualCol < width && newCells[i + _virtualCol - col].IsContinuation) _virtualCol++;
            if (next.Cluster != 0)
            {
                // Terminals do not agree how wide such a character is: put the cursor where it belongs.
                WriteUtf8($"{next.Text}\r\x1b[{_virtualCol}C");
                continue;
            }

            _length += WriteRune(next.Rune.Value == 0 ? new Rune(' ') : next.Rune);
        }

        GC.KeepAlive(current); // it holds the links of its cells
        if (openLink != 0) WriteUtf8(LinkTarget.End);
        if (_lastWrittenRow >= 0)
        {
            Ensure(StyleSequence.Reset.Utf8.Length);
            StyleSequence.Reset.Utf8.CopyTo(_buffer.AsSpan(_length));
            _length += StyleSequence.Reset.Utf8.Length;

            if (_endWithNewline)
            {
                // Move down to the last row of the frame, then a fresh line.
                // A frame with N rows always occupies exactly N lines.
                if (_virtualRow < current.Height - 1)
                    WriteRelativeLines(current.Height - 1 - _virtualRow);

                Ensure(2);
                _buffer[_length++] = (byte)'\r';
                _buffer[_length++] = (byte)'\n';
                _virtualRow = current.Height;
                _virtualCol = 0;
            }
        }
    }

    private static bool RestIsEmpty(Cell[] cells, int from, int end)
    {
        for (int i = from; i < end; i++)
        {
            if (!cells[i].IsEmpty) return false;
        }

        return true;
    }

    private void WriteRelativeLines(int rows)
    {
        // Advance `rows` lines, returning to column 1 first. CR before LF keeps
        // column-1 alignment even when the terminal has autowrap off.
        if (rows <= 0) return;
        Ensure(rows + 1);
        _buffer[_length++] = (byte)'\r';
        _buffer[_length++] = (byte)'\n';
        for (int i = 1; i < rows; i++)
        {
            _buffer[_length++] = (byte)'\n';
        }

        _virtualRow += rows;
        _virtualCol = 0;
    }

    private void WriteRelativeColumns(int columns)
    {
        if (columns <= 0) return;
        Span<byte> tmp = stackalloc byte[12];
        int pos = 0;
        tmp[pos++] = 0x1b;
        tmp[pos++] = (byte)'[';
        pos += WriteNumber(tmp[pos..], columns);
        tmp[pos++] = (byte)'C';
        tmp[..pos].CopyTo(_buffer.AsSpan(_length));
        _length += pos;
        _virtualCol += columns;
    }

    private void WriteBackColumns(int columns)
    {
        if (columns <= 0) return;
        Span<byte> tmp = stackalloc byte[12];
        int pos = 0;
        tmp[pos++] = 0x1b;
        tmp[pos++] = (byte)'[';
        pos += WriteNumber(tmp[pos..], columns);
        tmp[pos++] = (byte)'D';
        tmp[..pos].CopyTo(_buffer.AsSpan(_length));
        _length += pos;
        _virtualCol -= columns;
    }

    private int WriteRune(Rune rune)
    {
        Span<byte> tmp = stackalloc byte[4];
        int written;
        if (rune.Value <= 0x7F)
        {
            tmp[0] = (byte)rune.Value;
            written = 1;
        }
        else if (rune.Value <= 0x7FF)
        {
            tmp[0] = (byte)(0xC0 | (rune.Value >> 6));
            tmp[1] = (byte)(0x80 | (rune.Value & 0x3F));
            written = 2;
        }
        else if (rune.Value <= 0xFFFF)
        {
            tmp[0] = (byte)(0xE0 | (rune.Value >> 12));
            tmp[1] = (byte)(0x80 | ((rune.Value >> 6) & 0x3F));
            tmp[2] = (byte)(0x80 | (rune.Value & 0x3F));
            written = 3;
        }
        else
        {
            tmp[0] = (byte)(0xF0 | (rune.Value >> 18));
            tmp[1] = (byte)(0x80 | ((rune.Value >> 12) & 0x3F));
            tmp[2] = (byte)(0x80 | ((rune.Value >> 6) & 0x3F));
            tmp[3] = (byte)(0x80 | (rune.Value & 0x3F));
            written = 4;
        }

        tmp[..written].CopyTo(_buffer.AsSpan(_length));
        return written;
    }

    private static int WriteNumber(Span<byte> target, int value)
    {
        System.Buffers.Text.Utf8Formatter.TryFormat(value, target, out int written);
        return written;
    }

    private void WriteUtf8(string value)
    {
        Ensure(Encoding.UTF8.GetByteCount(value));
        _length += Encoding.UTF8.GetBytes(value, _buffer.AsSpan(_length));
    }

    private void WriteAscii(string value)
    {
        Ensure(value.Length);
        for (int i = 0; i < value.Length; i++)
            _buffer[_length + i] = (byte)value[i];
        _length += value.Length;
    }

    private void Ensure(int extra)
    {
        if (_length + extra <= _buffer.Length) return;
        int newSize = Math.Max(_buffer.Length * 2, _length + extra);
        Array.Resize(ref _buffer, newSize);
    }
}
