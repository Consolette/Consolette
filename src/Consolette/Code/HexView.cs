using System.Globalization;

namespace Consolette;

/// <summary>
/// Bytes as numbers with their text beside them: 16, 8 or 4 in a row, as the window allows.
/// <code>
/// new HexView(file).Mark(0, 8, "signature").Mark(16, 8, "size", Tone.Success).Print();
/// </code>
/// </summary>
public sealed partial class HexView : UiBlock<HexView>
{
    private readonly ReadOnlyMemory<byte> _bytes;
    private readonly List<(long From, long To, string Name, Tone Tone)> _marks = [];
    private HexStyle _style = HexStyles.Columns;
    private long _start;
    private int _maxRows;

    /// <summary>Shows these bytes: an array or a part of one.</summary>
    public HexView(ReadOnlyMemory<byte> bytes) => _bytes = bytes;

    /// <summary>Shows the content of a file.</summary>
    public static HexView FromFile(string path) => new(File.ReadAllBytes(path));

    /// <summary>The address of the first byte. Marks use the same numbers. Without it the first byte is 0.</summary>
    public HexView Start(long address)
    {
        _start = Math.Max(0, address);
        return this;
    }

    /// <summary>Colors some bytes and writes their name below.</summary>
    public HexView Mark(long from, int count, StyledLine? name = null, Tone tone = Tone.Default)
    {
        if (count > 0) _marks.Add((from, from + count, CodeText.Clean(name.Plain()).Trim(), tone));
        return this;
    }

    /// <summary>Marks every place where these bytes stand.</summary>
    public HexView Find(ReadOnlySpan<byte> bytes, StyledLine? name = null, Tone tone = Tone.Default)
    {
        if (bytes.IsEmpty) return this;
        ReadOnlySpan<byte> all = _bytes.Span;
        for (int at = 0; all[at..].IndexOf(bytes) is >= 0 and var next; at += next + bytes.Length) Mark(_start + at + next, bytes.Length, name, tone);
        return this;
    }

    /// <summary>Shows only the first rows, and how many bytes there are more.</summary>
    public HexView MaxRows(int rows)
    {
        _maxRows = Math.Max(1, rows);
        return this;
    }

    /// <summary>Applies a preset from <see cref="HexStyles"/>.</summary>
    public HexView Style(HexStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_bytes.IsEmpty) return RowKit.NoData(theme);
        PaneStyle? frame = width >= 30 ? _style.Frame : null;
        int room = frame is null ? width : width - 4;
        List<Row> rows = new HexPainter(_style, theme, _bytes.Span, _start, Colored(theme), room).Draw(_maxRows);
        if (frame is not null) rows = RowKit.Frame(rows, Math.Min(width, RowKit.Widest(rows) + 4), frame, null, theme);
        rows.AddRange(Names(width, theme));
        return rows;
    }

    /// <summary>The marks with their colors. A mark without a tone gets the next color of the theme.</summary>
    private List<(long From, long To, UiColor Color)> Colored(UiTheme theme)
    {
        var colored = new List<(long, long, UiColor)>(_marks.Count);
        foreach ((long from, long to, string name, Tone tone) in _marks) colored.Add((from, to, ColorOf(name, tone, theme)));
        return colored;
    }

    private UiColor ColorOf(string name, Tone tone, UiTheme theme)
    {
        if (tone != Tone.Default) return tone.Color(theme);
        // Marks with the same name have the same color.
        int index = 0;
        for (int i = 0; i < _marks.Count && _marks[i].Name != name; i++)
            if (_marks[i].Tone == Tone.Default && _marks.FindIndex(mark => mark.Name == _marks[i].Name) == i) index++;
        return theme.SeriesColor(index + 1);
    }

    /// <summary>What the marks mean, one row for each name: "■ 0000 – 0007  signature" or "■ 3 times  end of a line".</summary>
    private List<Row> Names(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        int digits = HexPainter.Digits(_start + _bytes.Length);
        for (int i = 0; i < _marks.Count; i++)
        {
            (long from, long to, string name, Tone tone) = _marks[i];
            if (name.Length == 0 || _marks.FindIndex(mark => mark.Name == name && mark.Tone == tone) != i) continue;
            int times = _marks.Count(mark => mark.Name == name && mark.Tone == tone);
            if (rows.Count == 0) rows.Add([]);
            Row row = RowKit.Of("■ ", ColorOf(name, tone, theme));
            string place = times > 1 ? $"{times} times" : to - from == 1 ? HexPainter.Address(from, digits) : $"{HexPainter.Address(from, digits)} – {HexPainter.Address(to - 1, digits)}";
            if (width >= place.Length + 12) row.Put(place + "  ", theme.MutedStyle);
            rows.AddRange(TextLayout.Wrap(row.Put(name, theme.TextStyle), width));
        }

        return rows;
    }

    private static string Count(long bytes) => bytes.ToString("#,0", CultureInfo.InvariantCulture) + (bytes == 1 ? " byte" : " bytes");
}
