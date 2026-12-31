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
    private bool _sameHeight, _auto;

    /// <summary>Components side by side.</summary>
    public Columns(params IEnumerable<UiComponent> items) => _items.AddRange(items);

    /// <summary>The texts of a list side by side, usually with <see cref="Auto"/>.</summary>
    public Columns(IEnumerable<string> texts) => _items.AddRange(texts.Select(text => (UiComponent)text));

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

    /// <summary>
    /// Many small items in as many even columns as the window has room for, sorted from top to bottom:
    /// <c>new Columns(names).Auto()</c>.
    /// </summary>
    public Columns Auto(bool auto = true)
    {
        _auto = auto;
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

    internal override IEnumerable<UiComponent> Nested => _items;

    internal override bool WantsHeight => _items.Any(item => item.WantsHeight);

    internal override bool CanGrow => _items.Any(item => item.CanGrow);

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        if (UI.Plain) return PlainRows.Below(_items, width);
        int gap = _gap ?? _style.Gap;
        int between = _style.Divider is null ? gap : gap * 2 + 1;
        int frame = _style.Frame is null ? 0 : 4;
        int[] wanted = [.. _items.Select(item => Math.Max(1, item.Measure(Math.Max(1, width - frame)).Width) + frame)];
        // The number of a card can be read when all of it is there.
        int[] least = [.. _items.Select((item, i) => Math.Min(wanted[i], item is StatCard card ? Math.Max(LeastWidth, card.ValueWidth + frame) : LeastWidth))];
        var rows = new List<Row>();
        if (_auto && _items.Count > 0)
        {
            int[] each = EvenColumns(wanted, between, width);
            int high = (_items.Count + each.Length - 1) / each.Length;
            for (int y = 0; y < high; y++) AddLine(rows, [.. _items.Where((_, i) => i % high == y)], each, gap, theme, 0);
            return rows;
        }

        for (int first = 0; first < _items.Count;)
        {
            int count = Fitting(least.AsSpan(first), between, width);
            int[] widths = Share(wanted[first..(first + count)], least[first..(first + count)], width - between * (count - 1));
            if (rows.Count > 0) rows.Add([]);
            AddLine(rows, _items.GetRange(first, count), widths, gap, theme, count == _items.Count ? height : 0); // one row of columns fills an area
            first += count;
        }

        return rows;
    }

    /// <summary>The widths of the most columns that fit when the items are filled in from top to bottom.</summary>
    private static int[] EvenColumns(int[] wanted, int between, int width)
    {
        for (int count = Math.Min(wanted.Length, (width + between) / (wanted.Min() + between)); count > 1; count--)
        {
            int high = (wanted.Length + count - 1) / count;
            if ((wanted.Length + high - 1) / high != count) continue; // the last columns would be empty
            var widths = new int[count];
            for (int i = 0; i < wanted.Length; i++) widths[i / high] = Math.Max(widths[i / high], wanted[i]);
            if (widths.Sum() + between * (count - 1) <= width) return widths;
        }

        return [Math.Min(width, wanted.Max())];
    }

    /// <summary>How many of the next columns get the width they want, or at least a width that can be read. At least one.</summary>
    private int Fitting(ReadOnlySpan<int> readable, int between, int width)
    {
        int least = 0, most = 0;
        for (int count = 1; count <= readable.Length; count++)
        {
            least += readable[count - 1];
            most = Math.Max(most, readable[count - 1]);
            // Even columns are only good when the widest one can be read too. A further column never makes it narrower again.
            if ((_style.Equal ? most * count : least) + between * (count - 1) > width) return Math.Max(1, count - 1);
        }

        return readable.Length;
    }

    /// <summary>Small columns get what they want, the others share the rest. Everyone can be read.</summary>
    private int[] Share(int[] wanted, int[] least, int width)
    {
        if (_style.Equal) return [.. wanted.Select((_, i) => Math.Max(1, (width + i) / wanted.Length))];
        var widths = new int[wanted.Length];
        int free = width, open = wanted.Length, kept = least.Sum();
        foreach (int i in Enumerable.Range(0, wanted.Length).OrderBy(i => wanted[i]))
        {
            kept -= least[i]; // the others need this much
            widths[i] = Math.Max(1, Math.Min(Math.Max(least[i], Math.Min(wanted[i], free / open)), free - kept));
            free -= widths[i];
            open--;
        }

        return widths;
    }

    private void AddLine(List<Row> rows, List<UiComponent> items, int[] widths, int gap, UiTheme theme, int area)
    {
        int Inside(int i) => _style.Frame is null ? widths[i] : Math.Max(1, widths[i] - 4);
        int least = _style.Frame is null ? area : Math.Max(0, area - 2);
        List<Row>[] cells = [.. items.Select((item, i) => least > 0 ? item.Fill(Inside(i), least) : item.RowsFor(Inside(i)))];
        int height = Math.Max(least, cells.Max(c => c.Count));
        if (_sameHeight && least == 0) cells = [.. items.Select((item, i) => cells[i].Count < height ? Areas.AsHighAsOthers(item, Inside(i), height) : cells[i])];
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
                    row.Put(RowKit.Space(gap), ClickMap.Begins(default));
                }

                end = row.Columns() + widths[i];
                if (y < cells[i].Count) row.Put(cells[i][y].Cut(widths[i]));
            }

            rows.Add(row);
        }
    }
}
