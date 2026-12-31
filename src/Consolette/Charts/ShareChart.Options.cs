namespace Consolette;

// Changing values later, their order and how they are written.
public sealed partial class ShareChart
{
    private string _unit = string.Empty;
    private string? _format;

    /// <summary>Changes the value of a part, or adds it when there is none with this name.</summary>
    public ShareChart Set(StyledLine label, double value)
    {
        string name = RowKit.OneRow(label.Plain());
        lock (Gate)
        {
            int at = _items.FindIndex(item => item.Label == name);
            if (at < 0) return Add(label, value);
            _items[at] = _items[at] with { Value = value };
        }

        return Redrawn();
    }

    /// <summary>Sorts the parts that are there now, the largest one first.</summary>
    public ShareChart Sorted(bool largestFirst = true)
    {
        lock (Gate)
        {
            (string Label, double Value, UiColor? Color)[] sorted =
                [.. largestFirst ? _items.OrderByDescending(item => item.Value) : _items.OrderBy(item => item.Value)];
            _items.Clear();
            _items.AddRange(sorted);
        }

        return Redrawn();
    }

    /// <summary>Sets the format of the values: "0.00", "bytes", "money €".</summary>
    public ShareChart Format(string format)
    {
        _format = format;
        return Redrawn();
    }

    /// <summary>Writes a text behind every value, for example " GB".</summary>
    public ShareChart Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return Redrawn();
    }

    private string Number(double value, int decimals) => ChartNumbers.Text(value, _format, decimals) + _unit;
}
