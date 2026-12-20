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
    public TSelf Crop() => Set(s => s.Overflow = Overflow.Crop);

    /// <summary>Colors the cells by their meaning.</summary>
    public TSelf Tone(Tone tone) => Set(s => s.Tone = tone);

    /// <summary>Sets color and effects of the cells. A color works too: <c>.Look(UiColor.Orange)</c>.</summary>
    public TSelf Look(UiStyle style) => Set(s => s.Style = style);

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

    internal TableColumn(string header, Func<T, object?> value) : this(new ColumnSpec { Header = header }, value)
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
}

/// <summary>
/// A cell with settings of its own: <c>table.Row(new TableCell("Total").Span(2).Right(), 120)</c>.
/// A plain value needs no cell object.
/// </summary>
public sealed class TableCell
{
    internal string Text { get; private set; } = string.Empty;
    internal readonly UiComponent? Block;
    internal readonly bool IsNumber;
    internal int Columns = 1;
    internal TextAlignment? Alignment;
    internal Tone Meaning;
    internal UiStyle? Own;
    private int _width = -1;
    private object? _open; // the value, as long as the column decides how it is written
    private int _decimals = -1;
    private string? _format;

    /// <summary>A cell with a text, a number or any other value.</summary>
    public TableCell(object? content) : this(content, null)
    {
    }

    internal TableCell(object? content, string? format)
    {
        if (content is UiComponent block)
        {
            Block = block;
            return;
        }

        if (content is not null && format is null && UI.Values.Of(content) is { } kind)
        {
            if (kind.IsRight) Alignment = TextAlignment.Right;
            Block = kind.Look(content);
            if (Block is not null) return;
        }

        IsNumber = ValueFormat.IsNumber(content) || content is TimeSpan;
        if (content is null) Meaning = Consolette.Tone.Muted;
        if (format is null && content is IFormattable && UI.Values.Of(content) is null) _open = content;
        Text = RowKit.Expand(RowKit.CellText(content, format));
    }

    /// <summary>True for a number or a date that has no format of its own.</summary>
    internal bool IsOpen => _open is not null;

    /// <summary>The decimals that the number needs to keep its value.</summary>
    internal int Decimals => _open switch
    {
        double number => ValueFormat.Decimals(number),
        float number => ValueFormat.Decimals(number),
        decimal exact => ValueFormat.Decimals(exact),
        _ => 0,
    };

    /// <summary>The number without its sign, or 0 for everything else.</summary>
    internal double Size => _open switch
    {
        double number => Math.Abs(number),
        float number => Math.Abs(number),
        decimal exact => (double)Math.Abs(exact),
        _ => 0,
    };

    /// <summary>Writes the value again, in the way of its column.</summary>
    internal void Settle(int decimals, string? format)
    {
        if (_open is null || (_decimals == decimals && _format == format)) return;
        (_decimals, _format) = (decimals, format);
        string? text = format is not null ? RowKit.CellText(_open, format) : _open switch
        {
            double number => ValueFormat.Aligned(number, decimals),
            float number => ValueFormat.Aligned(number, decimals),
            decimal exact => ValueFormat.Aligned(exact, decimals),
            _ => null,
        };
        if (text is not null) (Text, _width) = (RowKit.Expand(text), -1);
    }

    /// <summary>True when the text would break a table in Markdown.</summary>
    internal bool NeedsEscape => BreaksMarkdown(Block switch { null => Text, StyledLine line => line.PlainText, _ => Block.ToText(WidestBlock) });

    /// <summary>True for a text with "|" or a line break.</summary>
    internal static bool BreaksMarkdown(string text) => text.AsSpan().IndexOfAny('|', '\n', '\r') >= 0;

    /// <summary>The same cell for a table in Markdown. A component becomes a text, and a wide cell a normal one.</summary>
    internal TableCell Escaped() =>
        new(Block switch { null => Escape(Text), StyledLine line => line.Change(Escape), _ => Escape(Block.ToText(WidestBlock)) }) { Alignment = Alignment ?? (IsNumber ? TextAlignment.Right : null), Meaning = Meaning, Own = Own };

    internal static string Escape(string text) => text.Replace("|", "\\|").ReplaceLineEndings("<br>");

    internal static TableCell From(object? content, string? format = null) => content as TableCell ?? new TableCell(content, format);

    /// <summary>The same cell with another text, for numbers that must look exactly as they were written.</summary>
    internal TableCell WithText(string text)
    {
        (Text, _open) = (text, null);
        return this;
    }

    /// <summary>The cell goes over several columns.</summary>
    public TableCell Span(int columns)
    {
        Columns = Math.Max(1, columns);
        return this;
    }

    /// <summary>Puts the content to the left side.</summary>
    public TableCell Left() => At(TextAlignment.Left);

    /// <summary>Puts the content into the middle.</summary>
    public TableCell Center() => At(TextAlignment.Center);

    /// <summary>Puts the content to the right side.</summary>
    public TableCell Right() => At(TextAlignment.Right);

    /// <summary>Colors the text by its meaning.</summary>
    public TableCell Tone(Tone tone)
    {
        Meaning = tone;
        return this;
    }

    /// <summary>Sets color and effects of the text. A background fills the whole cell.</summary>
    public TableCell Look(UiStyle style)
    {
        Own = style;
        return this;
    }

    private const int WidestBlock = 80;

    private TableCell At(TextAlignment alignment)
    {
        Alignment = alignment;
        return this;
    }

    /// <summary>The width in one row, at most <paramref name="limit"/>.</summary>
    internal int Natural(int limit)
    {
        // A component that takes all it gets would never end without a limit.
        if (Block is not null) return Block.Measure(Block is StyledLine ? limit : Math.Min(limit, WidestBlock)).Width;
        if (_width < 0) _width = Text.Contains('\n') ? Text.Split('\n').Max(CharacterWidth.Width) : CharacterWidth.Width(Text);
        return _width;
    }

    /// <summary>The width of the longest word: with less, words break inside. A number and its unit belong together.</summary>
    internal int LongestWord()
    {
        if (IsNumber && Block is null) return Natural(WidestBlock);
        string text = Block switch { null => Text, StyledLine line => line.PlainText, _ => string.Empty };
        if (Block is not null and not StyledLine) return Math.Min(8, Natural(80));
        int longest = 0;
        foreach (Range word in text.AsSpan().SplitAny(' ', '\n')) longest = Math.Max(longest, CharacterWidth.Width(text[word]));
        return longest;
    }

    /// <summary>True when the text stands in one row as it is.</summary>
    internal bool FitsPlain(int width) => Block is null && Natural(width) <= width && !Text.Contains('\n') && !Text.Contains('\t');
}
