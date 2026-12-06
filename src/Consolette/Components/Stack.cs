
namespace Consolette;

/// <summary>Puts components below each other. With it a whole screen is one component.</summary>
public sealed class Stack : UiBlock<Stack>
{
    private readonly List<UiComponent> _items = [];
    private int _gap;

    public Stack(params UiComponent[] items) => _items.AddRange(items);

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

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        foreach (UiComponent item in _items)
        {
            List<Row> own = item.RowsFor(width);
            if (own.Count == 0) continue;
            for (int i = 0; i < _gap && rows.Count > 0; i++) rows.Add([]);
            rows.AddRange(own);
        }

        return rows;
    }
}
