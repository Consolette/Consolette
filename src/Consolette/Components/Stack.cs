
namespace Consolette;

/// <summary>Puts components below each other. With it a whole screen is one component.</summary>
public sealed class Stack : UiBlock<Stack>
{
    private readonly List<UiComponent> _items = [];
    private int _gap;
    private TextAlignment _alignment = TextAlignment.Left;

    /// <summary>Components below each other.</summary>
    public Stack(params UiComponent[] items) => _items.AddRange(items);

    /// <summary>The components of a list below each other.</summary>
    public Stack(IEnumerable<UiComponent> items) => _items.AddRange(items);

    /// <summary>The texts of a list below each other.</summary>
    public Stack(IEnumerable<string> texts) => _items.AddRange(texts.Select(text => (UiComponent)text));

    /// <summary>Adds a component below the others.</summary>
    public Stack Add(UiComponent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
        return this;
    }

    /// <summary>Adds a line of text below the others.</summary>
    public Stack Add(string text) => Add(UI.Line(text));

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

    internal override bool WantsHeight => _items.Any(item => item.WantsHeight);

    private protected override List<Row> Layout(int width, UiTheme theme) => Join([.. _items.Select(item => item.RowsFor(width))], width);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        // The components that can grow share what the others leave.
        List<Row>[] parts = [.. _items.Select(item => item.WantsHeight ? [] : item.RowsFor(width))];
        int open = _items.Count(item => item.WantsHeight);
        int free = height - parts.Sum(p => p.Count) - _gap * Math.Max(0, _items.Count - 1);
        for (int i = 0; i < parts.Length; i++)
        {
            if (!_items[i].WantsHeight) continue;
            int rows = Math.Max(1, free / open--);
            parts[i] = _items[i].Fill(width, rows);
            free -= rows;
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
