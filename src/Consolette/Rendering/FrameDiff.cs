using System.Buffers;
using System.Text;
using Consolette.Style;

namespace Consolette.Rendering;

/// <summary>
/// Diffs two screen buffers and produces the minimal terminal byte stream that
/// transforms <paramref name="previous"/> into <paramref name="current"/>.
/// Only changed cells are written; style changes emit a new SGR sequence only when
/// the style actually differs from the one currently active on the terminal.
/// A diff of identical buffers produces zero bytes.
/// </summary>
public sealed class FrameDiff
{
    private byte[] _buffer;
    private int _length;
    private int _firstRow = -1;
    private bool _endWithNewline;

    public FrameDiff()
    {
        _buffer = new byte[256];
    }

    /// <summary>
    /// (Obsolete API — kept for compatibility.) The diff is now purely relative:
    /// it starts at the current cursor position and never emits absolute positions.
    /// This method no longer changes behavior; it is a no-op.
    /// </summary>
    public void SetTargetRowOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        // Relative output ignores offsets entirely.
    }

    /// <summary>
    /// Appends a carriage return + line feed after the diff so the cursor returns
    /// to column 1 of a new line below the last written line.
    /// </summary>
    public void SetEndWithNewline(bool value) => _endWithNewline = value;

    /// <summary>The number of bytes produced by the last <see cref="Compute"/> call.</summary>
    public int Length => _length;

    /// <summary>The bytes produced by the last <see cref="Compute"/> call.</summary>
    public ReadOnlySpan<byte> Bytes => _buffer.AsSpan(0, _length);

    /// <summary>Reuses the internal byte buffer (for callers that want to keep results).</summary>
    public void Reset()
    {
        _length = 0;
        _firstRow = -1;
        _virtualRow = -1;
        _virtualCol = 0;
        _endWithNewline = false;
    }

    /// <summary>
    /// Computes the diff. When <paramref name="current"/> is larger than
    /// <paramref name="previous"/> the diff assumes the screen was cleared first
    /// (emit <c>CSI 2J</c>), which the live engine handles by full redraws on resize.
    /// </summary>
    public void Compute(ScreenBuffer previous, ScreenBuffer current, ColorMode mode)
    {
        if (previous.Width != current.Width || previous.Height != current.Height)
        {
            Ensure(32);
            WriteAscii("\x1b[2J\x1b[H");
            ComputeCells(previous, current, mode);
            return;
        }

        ComputeCells(previous, current, mode);
    }

    private void ComputeCells(ScreenBuffer previous, ScreenBuffer current, ColorMode mode)
    {
        int width = current.Width;
        int compared = Math.Min(previous.Capacity, current.Capacity);
        Cell[] oldCells = previous.Cells;
        Cell[] newCells = current.Cells;

        // The terminal's style is unknown when a diff starts, so the first visible
        // cell always emits its style sequence, even if it equals the style of the
        // previous frame; later cells emit only on change. `sawVisibleCell` tracks
        // that the first run is a force-emit regardless of the terminal's mode
        // (None mode adapts every style to empty, yet must still close with a reset
        // because the terminal may have an active style from earlier output).
        UiStyle emittedStyle = default;
        bool emittedAny = false;
        bool sawVisibleCell = false;
        _virtualRow = -1; // uninitialized: the first cell sets the anchor row

        for (int i = 0; i < compared; i++)
        {
            ref readonly Cell next = ref newCells[i];
            ref readonly Cell old = ref oldCells[i];
            if (next.Rune == old.Rune && next.Style == old.Style && next.IsContinuation == old.IsContinuation)
                continue;

            int row = i / width;
            int col = i % width;

            // A cell empty in both buffers has nothing to draw.
            if (next.IsEmpty && old.IsEmpty)
                continue;

            // Move the cursor to this cell — purely relatively: the first
            // visible cell anchors at the current cursor position (its row is
            // assumed to be the row the cursor is already on, so nothing is
            // emitted for row 0); later rows scroll like Console.WriteLine and
            // later columns move with spaces / CSI nD. Absolute positions are
            // never emitted.
            if (_virtualRow < 0)
            {
                _firstRow = row;
                _virtualRow = row;
                _virtualCol = 0;
            }
            else if (row > _virtualRow)
            {
                Ensure(8);
                WriteRelativeLines(row - _virtualRow);
            }
            else
            {
                // Same row: forward moves are spaces, backward moves CSI nD — all relative.
                Ensure(8);
                WriteRelativeColumns(col);
            }

            if (next.IsContinuation)
            {
                // Wide-character continuation cell: skip writing, just advance position.
                _virtualCol = col + 1;
                continue;
            }

            // Emit style change only when the sequence differs from the one last
            // emitted. An empty style emits nothing (and ends the previous run);
            // the reset code only appears once per run. The first visible cell
            // always emits, because the terminal's active style is unknown.
            UiStyle adapted = next.Style.Adapt(mode);
            bool forceEmit = !sawVisibleCell && !adapted.IsEmpty;
            if ((next.Style != emittedStyle || forceEmit) && !adapted.IsEmpty)
            {
                StyleSequence seq = StyleSequence.For(next.Style, mode);
                Ensure(seq.Utf8.Length);
                seq.Utf8.CopyTo(_buffer.AsSpan(_length));
                _length += seq.Utf8.Length;
                emittedAny = true;
            }

            sawVisibleCell = true;
            emittedStyle = next.Style;

            Ensure(4);
            Rune rune = next.Rune.Value == 0 ? new Rune(' ') : next.Rune;
            _length += WriteRune(rune);

            _virtualCol = col + 1;
        }

        if (emittedAny)
        {
            Ensure(StyleSequence.Reset.Utf8.Length);
            StyleSequence.Reset.Utf8.CopyTo(_buffer.AsSpan(_length));
            _length += StyleSequence.Reset.Utf8.Length;
        }

        if (_endWithNewline)
        {
            Ensure(2);
            _buffer[_length++] = (byte)'\r';
            _buffer[_length++] = (byte)'\n';
        }
    }

    // Virtual cursor tracking for relative movement: models "where the terminal
    // cursor is after writing N cells" without querying the terminal.
    private int _virtualRow;
    private int _virtualCol;

    private void WriteRelativeLines(int rows)
    {
        // Advance `rows` lines, returning to column 1 first when the terminal
        // wraps automatically. CR before LF keeps column-1 alignment even when
        // the terminal has autowrap off; a trailing CR+LF is appended by the
        // caller when _endWithNewline is set, so ending exactly at column 1 of
        // a new line is guaranteed.
        if (rows <= 0) return;
        _buffer[_length++] = (byte)'\r';
        _buffer[_length++] = (byte)'\n';
        for (int i = 1; i < rows; i++)
        {
            _buffer[_length++] = (byte)'\n';
        }

        _virtualRow += rows;
        _virtualCol = 0;
    }

    private void WriteRelativeColumns(int col)
    {
        if (col > _virtualCol)
        {
            int spaces = col - _virtualCol;
            Ensure(spaces);
            for (int i = 0; i < spaces; i++)
            {
                _buffer[_length++] = (byte)' ';
            }

            _virtualCol = col;
        }
        else if (col < _virtualCol)
        {
            // Move back: CSI nD
            Span<byte> tmp = stackalloc byte[12];
            int pos = 0;
            tmp[pos++] = 0x1b;
            tmp[pos++] = (byte)'[';
            pos += WriteNumber(tmp[pos..], _virtualCol - col);
            tmp[pos++] = (byte)'D';
            tmp[..pos].CopyTo(_buffer.AsSpan(_length));
            _length += pos;
            _virtualCol = col;
        }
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
        if (value >= 100) { target[0] = (byte)('0' + value / 100); target = target[1..]; }
        if (value >= 10) { target[0] = (byte)('0' + (value / 10) % 10); target = target[1..]; }
        target[0] = (byte)('0' + value % 10);
        return value >= 100 ? 3 : value >= 10 ? 2 : 1;
    }

    private void WriteAscii(string value)
    {
        Ensure(value.Length);
        for (int i = 0; i < value.Length; i++) _buffer[_length + i] = (byte)value[i];
        _length += value.Length;
    }

    private void Ensure(int extra)
    {
        if (_length + extra <= _buffer.Length) return;
        int newSize = Math.Max(_buffer.Length * 2, _length + extra);
        Array.Resize(ref _buffer, newSize);
    }
}