
namespace Consolette;

/// <summary>
/// Puts components side by side. When the window is too narrow, the columns that do not fit move
/// below, so the same code works in 200 and in 40 columns.
/// </summary>
public sealed class Columns : UiBlock<Columns>
{
    private const int LeastWidth = 18;

    private readonly List<UiComponent> _items = [];
    private ColumnsStyle _style = ColumnsStyles.Plain;
    private int? _gap;
    private TextAlignment _down = TextAlignment.Left;
    private bool _sameHeight;

    /// <summary>Components side by side.</summary>
    public Columns(params UiComponent[] items) => _items.AddRange(items);

    /// <summary>Adds a component to the right of the others.</summary>
    public Columns Add(UiComponent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
        return this;
    }

    /// <summary>Applies a preset from <see cref="ColumnsStyles"/>.</summary>
    public Columns Style(ColumnsStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the number of empty columns between two components.</summary>
    public Columns Gap(int columns)
    {
        _gap = Math.Max(0, columns);
        return this;
    }

    /// <summary>Panes that stand side by side get the height of the highest one.</summary>
    public Columns SameHeight(bool same = true)
    {
        _sameHeight = same;
        return this;
    }

    /// <summary>Puts lower components into the middle of the row.</summary>
    public Columns Middle()
    {
        _down = TextAlignment.Center;
        return this;
    }

    /// <summary>Puts lower components at the end of the row.</summary>
    public Columns Bottom()
    {
        _down = TextAlignment.Right;
        return this;
    }

    internal override bool WantsHeight => _items.Any(item => item.WantsHeight);

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        if (UI.Plain) return PlainRows.Below(_items, width);
        int gap = _gap ?? _style.Gap;
        int between = _style.Divider is null ? gap : gap * 2 + 1;
        int frame = _style.Frame is null ? 0 : 4;
        int[] wanted = [.. _items.Select(item => Math.Max(1, item.Measure(Math.Max(1, width - frame)).Width) + frame)];
        var rows = new List<Row>();
        for (int first = 0; first < _items.Count;)
        {
            int count = _items.Count - first;
            while (count > 1 && !Fits(wanted.AsSpan(first, count), width - between * (count - 1))) count--;
            int[] widths = Share(wanted[first..(first + count)], width - between * (count - 1));
            if (rows.Count > 0) rows.Add([]);
            AddLine(rows, first, widths, gap, theme, count == _items.Count ? height : 0); // one row of columns fills an area
            first += count;
        }

        return rows;
    }

    /// <summary>True when every column gets the width it wants, or at least a width that can be read.</summary>
    private static bool Fits(ReadOnlySpan<int> wanted, int width)
    {
        int least = 0;
        foreach (int w in wanted) least += Math.Min(w, LeastWidth);
        return least <= width;
    }

    /// <summary>Small columns get what they want, the others share the rest.</summary>
    private int[] Share(int[] wanted, int width)
    {
        if (_style.Equal) return [.. wanted.Select((_, i) => Math.Max(1, (width + i) / wanted.Length))];
        var widths = new int[wanted.Length];
        int free = width, open = wanted.Length;
        foreach (int i in Enumerable.Range(0, wanted.Length).OrderBy(i => wanted[i]))
        {
            widths[i] = Math.Max(1, Math.Min(wanted[i], free / open));
            free -= widths[i];
            open--;
        }

        return widths;
    }

    private void AddLine(List<Row> rows, int first, int[] widths, int gap, UiTheme theme, int area)
    {
        int Inside(int i) => _style.Frame is null ? widths[i] : Math.Max(1, widths[i] - 4);
        int least = _style.Frame is null ? area : Math.Max(0, area - 2);
        List<Row>[] cells = [.. widths.Select((_, i) => least > 0 ? _items[first + i].Fill(Inside(i), least) : _items[first + i].RowsFor(Inside(i)))];
        int height = Math.Max(least, cells.Max(c => c.Count));
        if (_sameHeight && least == 0) cells = [.. widths.Select((_, i) => cells[i].Count < height ? _items[first + i].Fill(Inside(i), height) : cells[i])];
        if (_down != TextAlignment.Left) cells = [.. cells.Select(cell => Areas.Down(cell, height, _down))];
        if (_style.Frame is { } look)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                while (cells[i].Count < height) cells[i].Add([]);
                cells[i] = RowKit.Frame(cells[i], widths[i], look, null, theme);
            }

            height = cells.Max(c => c.Count); // the frame can add rows
        }

        for (int y = 0; y < height; y++)
        {
            var row = new Row();
            int end = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0)
                {
                    row.Pad(end);
                    if (_style.Divider is { } line) row.Put(RowKit.Space(gap), default).Put(line.ToString(), theme.MutedStyle);
                    row.Put(RowKit.Space(gap), default);
                }

                end = row.Columns() + widths[i];
                if (y < cells[i].Count) row.Put(cells[i][y].Cut(widths[i]));
            }

            rows.Add(row);
        }
    }
}

/// <summary>The look of <see cref="Columns"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ColumnsStyle
{
    /// <summary>Empty columns between two components.</summary>
    public int Gap { get; init; } = 2;

    /// <summary>All columns get the same width.</summary>
    public bool Equal { get; init; }

    /// <summary>A line between two components, or null.</summary>
    public char? Divider { get; init; }

    /// <summary>A frame around every component, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for <see cref="Columns"/>.</summary>
public static class ColumnsStyles
{
    /// <summary>Two spaces between the columns. The default.</summary>
    public static ColumnsStyle Plain { get; } = new();

    /// <summary>All columns are equally wide and use the whole window.</summary>
    public static ColumnsStyle Equal { get; } = new() { Equal = true };

    /// <summary>More space between the columns.</summary>
    public static ColumnsStyle Wide { get; } = new() { Gap = 6 };

    /// <summary>A thin line between the columns.</summary>
    public static ColumnsStyle Divided { get; } = new() { Gap = 1, Divider = '│' };

    /// <summary>A heavy line between the columns.</summary>
    public static ColumnsStyle Heavy { get; } = new() { Gap = 1, Divider = '┃' };

    /// <summary>A dotted line between the columns.</summary>
    public static ColumnsStyle Dotted { get; } = new() { Gap = 1, Divider = '┊' };

    /// <summary>A rounded frame around every column.</summary>
    public static ColumnsStyle Boxed { get; } = new() { Gap = 1, Frame = PaneStyles.Rounded };

    /// <summary>Frames of the same width.</summary>
    public static ColumnsStyle Tiles { get; } = new() { Gap = 1, Equal = true, Frame = PaneStyles.Heavy };

    /// <summary>ASCII characters only.</summary>
    public static ColumnsStyle Ascii { get; } = new() { Gap = 1, Divider = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ColumnsStyle> All { get; } = [Plain, Equal, Wide, Divided, Heavy, Dotted, Boxed, Tiles, Ascii];
}
