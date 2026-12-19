namespace Consolette;

// What views of data say without a drawing.

public sealed partial class HexView
{
    /// <summary>How many bytes, the marks with their bytes, and the text: nobody wants to hear every number.</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        if (_bytes.IsEmpty) return RowKit.NoData(theme);
        const int most = 16;
        List<Row> rows = TextLayout.Wrap(RowKit.Of(Count(_bytes.Length), theme.TextStyle.Bold()), width);
        if (_marks.Count == 0) rows.AddRange(PlainLooks.Line("begins with", Numbers(_start, _start + _bytes.Length), width, theme));
        foreach ((long from, long to, string name, _) in _marks)
            rows.AddRange(PlainLooks.Line(name.Length > 0 ? name : $"byte {from}", Numbers(from, to), width, theme));
        return rows;

        string Numbers(long from, long to)
        {
            int first = (int)Math.Clamp(from - _start, 0, _bytes.Length), end = (int)Math.Clamp(to - _start, first, _bytes.Length);
            ReadOnlySpan<byte> part = _bytes.Span[first..end];
            bool letters = part.Length > 0 && !part.ContainsAnyExceptInRange((byte)0x20, (byte)0x7e);
            string text = letters ? System.Text.Encoding.ASCII.GetString(part[..Math.Min(part.Length, most * 4)])
                : string.Join(' ', Convert.ToHexString(part[..Math.Min(part.Length, most)]).Chunk(2).Select(two => new string(two)));
            return part.Length > (letters ? most * 4 : most) ? text + " ..." : text;
        }
    }
}
