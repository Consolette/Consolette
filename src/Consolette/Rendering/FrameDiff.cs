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
    private int _rowOffset;
    private bool _endWithNewline;

    public FrameDiff()
    {
        _buffer = new byte[256];
    }

    /// <summary>
    /// When greater than zero, target positions are emitted relative to the cursor's
    /// starting row: buffer row 0 draws one line below the prompt instead of on the
    /// prompt's own line, and a frame is one screen taller than the terminal.
    /// Must be set before <see cref="Compute(ScreenBuffer, ScreenBuffer, ColorMode)"/>.
    /// </summary>
    public void SetTargetRowOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        _rowOffset = offset;
    }

    /// <summary>
    /// Appends a carriage return + line feed after the diff so the terminal cursor
    /// lands at the start of the next line (used by the showcase to hand a clean
    /// position back to the shell).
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
        _rowOffset = 0;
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

        int cursorRow = -1;
        int cursorCol = -1;
        UiStyle activeStyle = default;
        bool hasActiveStyle = false;

        for (int i = 0; i < compared; i++)
        {
            // Anchored mode never touches the untouched tail of the final row.
            if (_rowOffset > 0 && i % width >= width - _rowOffset && newCells[i].IsEmpty)
                continue;

            ref readonly Cell next = ref newCells[i];
            ref readonly Cell old = ref oldCells[i];
            if (next.Rune == old.Rune && next.Style == old.Style && next.IsContinuation == old.IsContinuation)
                continue;

            int row = i / width;
            int col = i % width;

            // A cell empty in both buffers has nothing to draw.
            if (next.IsEmpty && old.IsEmpty)
                continue;

            // Move cursor if it is not already there.
            if (cursorRow != row || cursorCol != col)
            {
                Ensure(16);
                WriteCursor(row, col);
            }

            if (next.IsContinuation)
            {
                // Wide-character continuation cell: skip writing, just advance position.
                cursorCol = col + 1;
                continue;
            }

            // Emit style change only when the sequence actually differs from what is
            // active: an empty style emits nothing, and the reset code only appears once.
            UiStyle adapted = next.Style.Adapt(mode);
            if (!hasActiveStyle || (next.Style != activeStyle && !adapted.IsEmpty))
            {
                StyleSequence seq = StyleSequence.For(next.Style, mode);
                Ensure(seq.Utf8.Length);
                seq.Utf8.CopyTo(_buffer.AsSpan(_length));
                _length += seq.Utf8.Length;
                activeStyle = next.Style;
                hasActiveStyle = true;
            }

            Ensure(4);
            Rune rune = next.Rune.Value == 0 ? new Rune(' ') : next.Rune;
            _length += WriteRune(rune);

            cursorCol = col + 1;
            cursorRow = row;
        }

        if (hasActiveStyle)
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

    private void WriteCursor(int row, int col)
    {
        // CSI row ; col H (1-based), anchored below the cursor's starting row.
        Span<byte> tmp = stackalloc byte[16];
        int pos = 0;
        tmp[pos++] = 0x1b;
        tmp[pos++] = (byte)'[';
        pos += WriteNumber(tmp[pos..], row + _rowOffset + 1);
        tmp[pos++] = (byte)';';
        pos += WriteNumber(tmp[pos..], col + 1);
        tmp[pos++] = (byte)'H';
        tmp[..pos].CopyTo(_buffer.AsSpan(_length));
        _length += pos;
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