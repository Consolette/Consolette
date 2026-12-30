namespace Consolette;

// Cells without a number of columns: as many as fit, as "ls" does it.
public sealed partial class Grid
{
    private List<UiComponent>? _flow;
    private readonly List<object?> _values = []; // the same as they are, and not how they look

    /// <summary>
    /// Puts the items into as many columns as fit, from the top to the bottom: <c>new Grid().Cells(names).Print()</c>. Say how an item looks when it
    /// is not a text: <c>.Cells(files, file => file.Name)</c>.
    /// </summary>
    public Grid Cells<T>(IEnumerable<T> items, Func<T, UiComponent>? show = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        _flow ??= [];
        foreach (T item in items)
        {
            UiComponent? shown = show?.Invoke(item);
            _values.Add(shown ?? (object?)item);
            _flow.Add(shown ?? item as UiComponent ?? RowKit.CellText(item));
        }

        return this;
    }

    // Names beside each other are a list, as they are with "ls". A grid with rows only gives others a place.
    internal override bool HasData => _rows.Count == 0 && _flow?.TrueForAll(item => item.AsText is not null) == true;

    internal override void WriteData(DataWriter data)
    {
        if (HasData) data.List(_values, data.Value);
        else base.WriteData(data);
    }

    internal override IEnumerable<UiComponent> Nested => [.. _rows.SelectMany(row => row), .. _flow ?? []];

    /// <summary>The same grid with rows for this width.</summary>
    private Grid InRows(List<UiComponent> flow, int width)
    {
        int gap = Between(_gap ?? _style.Gap), inside = 2 * _style.Inside;
        int[] wide = new int[flow.Count];
        for (int i = 0; i < wide.Length; i++) wide[i] = Math.Max(1, flow[i].Measure(Math.Max(1, width - inside)).Width) + inside;
        int high = flow.Count;
        for (int columns = Math.Min(flow.Count, (width + gap) / (1 + inside + gap)); columns > 1; columns--)
        {
            int rows = (flow.Count + columns - 1) / columns;
            if (!Fits(wide, rows, gap, width)) continue;
            high = rows;
            break;
        }

        var grid = new Grid { _columns = _columns, _gap = _gap, _rowGap = _rowGap, _style = _style };
        grid._rows.AddRange(_rows);
        int count = (flow.Count + high - 1) / high;
        for (int row = 0; row < high; row++)
        {
            var cells = new UiComponent[count];
            for (int column = 0; column < count; column++) cells[column] = column * high + row < flow.Count ? flow[column * high + row] : string.Empty;
            grid._rows.Add(cells);
        }

        return grid;
    }

    private static bool Fits(int[] wide, int rows, int gap, int width)
    {
        int used = -gap;
        for (int from = 0; from < wide.Length && used <= width; from += rows)
        {
            int widest = 0;
            for (int i = from; i < Math.Min(from + rows, wide.Length); i++) widest = Math.Max(widest, wide[i]);
            used += widest + gap;
        }

        return used <= width;
    }
}
