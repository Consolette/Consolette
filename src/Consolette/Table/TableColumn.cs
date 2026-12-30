namespace Consolette;

/// <summary>What a cell does with a text that is wider than its column.</summary>
internal enum Overflow { Wrap, Shorten, Crop }

/// <summary>Where a cell stands when another cell of the row is higher.</summary>
internal enum VerticalPlace { Top, Middle, Bottom }

/// <summary>Everything a table knows about a column.</summary>
internal sealed class ColumnSpec
{
    public StyledLine Header = new(string.Empty);
    public TextAlignment? Alignment;
    public int Width, Least = 1, Most = int.MaxValue;
    public double Share;
    public Overflow Overflow;
    public VerticalPlace Place;
    public UiStyle? Style;
    public Tone Tone;
    public string? Format;
    public int? Decimals; // known before, when most rows are not here
    public string? Property; // the name in the program, when the header is made from it
    public string? Name; // the exact name in JSON
    public bool IsRead; // the values come from a text, so nobody has said which of them are numbers

    /// <summary>The same column with another header.</summary>
    public ColumnSpec With(StyledLine header)
    {
        var copy = (ColumnSpec)MemberwiseClone();
        copy.Header = header;
        return copy;
    }
}

/// <summary>The settings of a column, by chaining: <c>c => c.Right().Width(10).Format("0.0")</c>.</summary>
public abstract class ColumnOptions<TSelf> where TSelf : ColumnOptions<TSelf>
{
    internal ColumnSpec Spec { get; }

    private protected ColumnOptions(ColumnSpec spec) => Spec = spec;

    private TSelf Set(Action<ColumnSpec> change)
    {
        change(Spec);
        return (TSelf)this;
    }

    /// <summary>Puts the cells to the left side.</summary>
    public TSelf Left() => Set(s => s.Alignment = TextAlignment.Left);

    /// <summary>Puts the cells into the middle.</summary>
    public TSelf Center() => Set(s => s.Alignment = TextAlignment.Center);

    /// <summary>Puts the cells to the right side. Numbers stand there without it.</summary>
    public TSelf Right() => Set(s => s.Alignment = TextAlignment.Right);

    /// <summary>Puts the cells to the middle of a high row.</summary>
    public TSelf Middle() => Set(s => s.Place = VerticalPlace.Middle);

    /// <summary>Puts the cells to the bottom of a high row.</summary>
    public TSelf Bottom() => Set(s => s.Place = VerticalPlace.Bottom);

    /// <summary>Always this many columns wide, if the window is wide enough.</summary>
    public TSelf Width(int columns) => Set(s => s.Width = Math.Max(1, columns));

    /// <summary>At least this wide.</summary>
    public TSelf MinWidth(int columns) => Set(s => s.Least = Math.Max(1, columns));

    /// <summary>At most this wide.</summary>
    public TSelf MaxWidth(int columns) => Set(s => s.Most = Math.Max(1, columns));

    /// <summary>Takes a part of the free width: a column with 2 gets twice as much as one with 1.</summary>
    public TSelf Share(double part = 1) => Set(s => s.Share = Math.Max(0, part));

    /// <summary>Keeps every cell in one row. A longer text ends with "…".</summary>
    public TSelf Shorten() => Set(s => s.Overflow = Overflow.Shorten);

    /// <summary>Keeps every cell in one row and cuts a longer text without a mark.</summary>
    public TSelf Cut() => Set(s => s.Overflow = Overflow.Crop);

    /// <summary>Colors the cells by their meaning.</summary>
    public TSelf Tone(Tone tone) => Set(s => s.Tone = tone);

    /// <summary>Sets color and effects of the cells. A color works too: <c>.Style(UiColor.Orange)</c>.</summary>
    public TSelf Style(UiStyle style) => Set(s => s.Style = style);

    /// <summary>Writes numbers and dates with a .NET format such as "0.0", "N2" or "P1", or with "bytes", "duration", "short" or "money €".</summary>
    public TSelf Format(string format) => Set(s => s.Format = format);

    /// <summary>Writes a number of bytes as a size: "820 B", "3.2 MB".</summary>
    public TSelf Bytes() => Format("bytes");

    /// <summary>Writes a time span, or a number of seconds, for reading: "34 ms", "1 min 23 s".</summary>
    public TSelf Duration() => Format("duration");

    /// <summary>Writes large numbers short: "950", "12.4k", "3.1M".</summary>
    public TSelf Short() => Format("short");

    /// <summary>Writes amounts of money with two decimals: <c>c.Money("€")</c> is "1,234.50 €", <c>c.Money("$")</c> is "$1,234.50".</summary>
    public TSelf Money(string sign = "") => Format("money " + sign);

    /// <summary>Sets the header.</summary>
    public TSelf Header(StyledLine text) => Set(s => s.Header = text);

    /// <summary>The name of the values in JSON, for a command with <c>--json</c>. Without it the header makes the name: "Free space" is freeSpace.</summary>
    public TSelf Name(string name) => Set(s => s.Name = name);
}

/// <summary>A column of a <see cref="Table"/>.</summary>
public sealed class TableColumn : ColumnOptions<TableColumn>
{
    internal TableColumn(ColumnSpec spec) : base(spec)
    {
    }
}

/// <summary>A column of a table that is made from a list of <typeparamref name="T"/>.</summary>
public sealed class TableColumn<T> : ColumnOptions<TableColumn<T>>
{
    internal Func<T, object?> Value { get; }
    internal Func<T, object?>? Shown { get; private set; }
    internal List<(Func<T, bool> When, Tone Tone)> Rules { get; } = [];
    private bool? _total;

    /// <summary>The sum of ids says nothing, so a column such as "Id" or "OrderId" has none by itself.</summary>
    internal bool HasTotal => _total ?? !IsId(Spec.Header.PlainText);

    internal TableColumn(StyledLine header, Func<T, object?> value) : this(new ColumnSpec { Header = header }, value)
    {
    }

    internal TableColumn(ColumnSpec spec, Func<T, object?> value) : base(spec) => Value = value;

    /// <summary>Colors the cell when the condition is true for the row. The first rule that fits wins.</summary>
    public TableColumn<T> ToneWhen(Func<T, bool> condition, Tone tone)
    {
        Rules.Add((condition, tone));
        return this;
    }

    /// <summary>Leaves the column out of the totals. The sum of prices or of years says nothing.</summary>
    public TableColumn<T> NoTotal()
    {
        _total = false;
        return this;
    }

    /// <summary>Adds up the column also when its name ends with "Id".</summary>
    public TableColumn<T> Total()
    {
        _total = true;
        return this;
    }

    /// <summary>"Id", "ID", "OrderId", "order_id" and "Order ID", but not "Paid" or "Grid".</summary>
    private static bool IsId(string name)
    {
        name = name.Trim();
        if (!name.EndsWith("id", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Length == 2) return true;
        char before = name[^3];
        return !char.IsLetterOrDigit(before) || (name[^2] == 'I' && !char.IsUpper(before));
    }

    /// <summary>
    /// Shows something else than the value: a text or any component, for example a bar.
    /// Sorting and totals still use the value.
    /// </summary>
    public TableColumn<T> Show(Func<T, object?> show)
    {
        Shown = show;
        return this;
    }

    /// <summary>Shows a text instead of the value: <c>.Show(f => $"&lt;b&gt;{f.Size:bytes}&lt;/&gt;")</c>.</summary>
    public TableColumn<T> Show(Func<T, StyledLine?> show)
    {
        ArgumentNullException.ThrowIfNull(show);
        return Show((Func<T, object?>)(item => show(item)?.AsValue));
    }
}
