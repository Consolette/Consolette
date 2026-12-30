
namespace Consolette;

/// <summary>Puts components below each other. With it a whole screen is one component.</summary>
public sealed class Stack : UiBlock<Stack>
{
    private readonly List<UiComponent> _items = [];
    private int _gap;
    private TextAlignment _alignment = TextAlignment.Left;

    /// <summary>Components below each other.</summary>
    public Stack(params IEnumerable<UiComponent> items) => _items.AddRange(items);

    /// <summary>The texts of a list below each other.</summary>
    public Stack(IEnumerable<string> texts) => _items.AddRange(texts.Select(text => (UiComponent)text));

    /// <summary>Adds a component below the others.</summary>
    public Stack Add(UiComponent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
        return this;
    }

    /// <summary>Sets the number of empty rows between the components. The default is none.</summary>
    public Stack Gap(int rows)
    {
        _gap = Math.Max(0, rows);
        return this;
    }

    /// <summary>Puts every component to the left, into the middle or to the right of the width.</summary>
    public Stack Align(TextAlignment alignment)
    {
        _alignment = alignment;
        return this;
    }

    internal override IEnumerable<UiComponent> Nested => _items;

    internal override bool WantsHeight => _items.Any(item => item.WantsHeight);

    internal override bool CanGrow => _items.Any(item => item.CanGrow);

    private protected override List<Row> Layout(int width, UiTheme theme) => Join([.. _items.Select(item => item.RowsFor(width))], width);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        // The components that can grow share what the others leave. They are drawn last, but Tab goes from the top to the bottom.
        var parts = new List<Row>[_items.Count];
        int[] above = new int[_items.Count];
        int open = 0;
        bool[] growing = [.. _items.Select(item => item.WantsHeight)];
        if (!growing.Contains(true)) growing = [.. _items.Select(item => item.CanGrow)]; // without a log or a grid the charts get the rows
        for (int i = 0; i < parts.Length; i++)
        {
            above[i] = UiScreen.Met;
            if (growing[i]) open++;
            parts[i] = growing[i] ? [] : _items[i].RowsFor(width);
        }

        int free = height - parts.Sum(p => p.Count) - _gap * Math.Max(0, _items.Count - 1);
        // As in a split: when there are enough rows for all of them, nothing is hidden to make the shares equal.
        int[] needed = Areas.HeightIsFree && open > 1 ? [.. _items.Select((item, i) => growing[i] ? item.RowsFor(width).Count : 0)] : [];
        int later = needed.Sum();
        if (later > free) needed = [];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!growing[i]) continue;
            int rows = Math.Max(1, free / open--);
            if (needed.Length > 0) rows = Math.Clamp(rows, needed[i], free - (later -= needed[i]));
            int before = UiScreen.Met;
            parts[i] = _items[i].Fill(width, rows);
            free -= rows;
            int found = UiScreen.Met - before;
            UiScreen.Reorder(before, above[i]);
            for (int next = i + 1; next < above.Length; next++) above[next] += found;
        }

        return Join(parts, width);
    }

    private List<Row> Join(List<Row>[] parts, int width)
    {
        var rows = new List<Row>();
        foreach (List<Row> part in parts)
        {
            if (part.Count == 0) continue;
            List<Row> own = _alignment == TextAlignment.Left ? part : Areas.Across(part, width, _alignment);
            for (int i = 0; i < _gap && rows.Count > 0; i++) rows.Add([]);
            rows.AddRange(own);
        }

        return rows;
    }
}
