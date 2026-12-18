
namespace Consolette;

/// <summary>A very small chart in one line. It shows how a value moves, not how big it is.</summary>
public sealed partial class Sparkline : UiBlock<Sparkline>
{
    private readonly double[] _values;
    private string _label = string.Empty;
    private bool _numbers;
    private SparklineStyle _style = SparklineStyles.Bars;

    /// <summary>A small chart in one row.</summary>
    public Sparkline(params double[] values) => _values = values ?? throw new ArgumentNullException(nameof(values));

    /// <summary>A small chart in one row.</summary>
    public Sparkline(IEnumerable<double> values) : this([.. values])
    {
    }

    /// <summary>One value for every item of a list.</summary>
    public static Sparkline From<T>(IEnumerable<T> items, Func<T, double> value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(value);
        return new Sparkline(items.Select(value));
    }

    /// <summary>Sets the text on the left.</summary>
    public Sparkline Label(string label)
    {
        _label = label ?? string.Empty;
        return this;
    }

    /// <summary>Shows the last value, the lowest and the highest one on the right.</summary>
    public Sparkline ShowNumbers(bool show = true)
    {
        _numbers = show;
        return this;
    }

    /// <summary>Applies a preset from <see cref="SparklineStyles"/>.</summary>
    public Sparkline Style(SparklineStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        double[] real = [.. _values.Where(double.IsFinite)];
        string left = _label.Length == 0 ? "" : RowKit.Shorten(_label, Math.Max(1, width / 2)) + " ";
        if (real.Length == 0) return [RowKit.Of(left, theme.TextStyle).Put(RowKit.NoData(theme)[0])];

        string right = _numbers ? $" {RowKit.Number(real[^1])} ({RowKit.Number(real.Min())} to {RowKit.Number(real.Max())})" : "";
        int label = RowKit.Of(left, default).Columns();
        if (width - label - right.Length < Math.Min(8, _values.Length)) right = "";
        List<Row> rows = Draw(_values, width - label - right.Length, _style, theme);
        for (int i = 0; i < rows.Count; i++)
        {
            bool last = i == rows.Count - 1;
            rows[i] = RowKit.Of(last ? left : RowKit.Space(label), theme.TextStyle).Put(rows[i]).Put(last ? right : "", theme.MutedStyle);
        }

        return rows;
    }

    /// <summary>Draws the values. More values than columns: every column shows the average of its values.</summary>
    internal static List<Row> Draw(double[] values, int width, SparklineStyle look, UiTheme theme, UiStyle? color = null)
    {
        double[] columns = Fit(values, Math.Max(1, width));
        double[] real = [.. columns.Where(double.IsFinite)];
        double low = real.DefaultIfEmpty(0).Min(), high = real.DefaultIfEmpty(0).Max();
        string levels = look.Levels;
        int steps = levels.Length * look.Height;
        // All values the same: a line in the middle, not at the bottom.
        int[] step = [.. columns.Select(v => !double.IsFinite(v) ? 0 : high > low ? 1 + (int)Math.Round((v - low) / (high - low) * (steps - 1)) : (steps + 1) / 2)];

        var rows = new List<Row>();
        for (int y = look.Height - 1; y >= 0; y--)
        {
            var row = new Row();
            for (int i = 0; i < columns.Length; i++)
            {
                int filled = Math.Clamp(step[i] - y * levels.Length, 0, levels.Length);
                UiStyle style = color ?? theme.AccentStyle.WithBold(false);
                if (look.MarkHighLow && high > low)
                    style = columns[i] == high ? theme.SuccessStyle : columns[i] == low ? theme.ErrorStyle : theme.MutedStyle;
                string glyph = filled == 0 ? " " : levels[filled - 1].ToString();
                if (row.Count > 0 && row[^1].Style == style) row[^1] = new(row[^1].Text + glyph, style);
                else row.Put(glyph, style);
            }

            rows.Add(row);
        }

        return rows;
    }

    private static double[] Fit(double[] values, int width)
    {
        if (values.Length <= width) return values;
        var fitted = new double[width];
        for (int i = 0; i < width; i++)
        {
            int start = (int)((long)i * values.Length / width), end = (int)((long)(i + 1) * values.Length / width);
            fitted[i] = values[start..end].Where(double.IsFinite).DefaultIfEmpty(double.NaN).Average();
        }

        return fitted;
    }
}

/// <summary>The look of a <see cref="Sparkline"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record SparklineStyle
{
    /// <summary>The characters from the lowest to the highest value.</summary>
    public string Levels { get; init; } = "▁▂▃▄▅▆▇█";

    /// <summary>The height in rows.</summary>
    public int Height { get; init; } = 1;

    /// <summary>The highest value has the success color, the lowest one the error color.</summary>
    public bool MarkHighLow { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Sparkline"/>.</summary>
public static class SparklineStyles
{
    /// <summary>Bars of eight heights. The default.</summary>
    public static SparklineStyle Bars { get; } = new();

    /// <summary>A thin line that moves up and down.</summary>
    public static SparklineStyle Line { get; } = new() { Levels = "⎽⎼─⎻⎺" };

    /// <summary>From light to dark.</summary>
    public static SparklineStyle Shade { get; } = new() { Levels = "░▒▓█" };

    /// <summary>Marks the highest and the lowest value.</summary>
    public static SparklineStyle HighLow { get; } = new() { MarkHighLow = true };

    /// <summary>Three rows high.</summary>
    public static SparklineStyle Tall { get; } = new() { Height = 3 };

    /// <summary>Columns of dots.</summary>
    public static SparklineStyle Dots { get; } = new() { Levels = "⣀⣤⣶⣿" };

    /// <summary>ASCII characters only.</summary>
    public static SparklineStyle Ascii { get; } = new() { Levels = "_.-=+*#", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SparklineStyle> All { get; } = [Bars, Line, Shade, HighLow, Tall, Dots, Ascii];
}
