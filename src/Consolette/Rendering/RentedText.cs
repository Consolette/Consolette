using System.Buffers;

namespace Consolette.Rendering;

/// <summary>Builds a long text in rented memory, so that only the finished text is allocated.</summary>
internal sealed class RentedText(int capacity) : IDisposable
{
    private char[] _text = ArrayPool<char>.Shared.Rent(Math.Max(16, capacity));
    private int _length;

    public void Append(char c)
    {
        if (_length == _text.Length) Grow(1);
        _text[_length++] = c;
    }

    public void Append(ReadOnlySpan<char> text)
    {
        if (_text.Length - _length < text.Length) Grow(text.Length);
        text.CopyTo(_text.AsSpan(_length));
        _length += text.Length;
    }

    /// <summary>Adds what the cells show, without their styles.</summary>
    public void Append(ReadOnlySpan<Cell> cells)
    {
        if (_text.Length - _length < cells.Length) Grow(cells.Length);
        foreach (ref readonly Cell cell in cells)
        {
            if (cell.IsContinuation) continue;
            if (cell.Cluster == 0 && cell.Rune.IsBmp) Append(cell.Rune.Value == 0 ? ' ' : (char)cell.Rune.Value);
            else Append(cell.Text.AsSpan());
        }
    }

    public override string ToString() => new(_text, 0, _length);

    public void Dispose() => ArrayPool<char>.Shared.Return(Interlocked.Exchange(ref _text, []));

    private void Grow(int more)
    {
        char[] larger = ArrayPool<char>.Shared.Rent(Math.Max(_text.Length * 2, _length + more));
        _text.AsSpan(0, _length).CopyTo(larger);
        ArrayPool<char>.Shared.Return(_text);
        _text = larger;
    }
}
