using System.Diagnostics.CodeAnalysis;
using Consolette.Rendering;
using Consolette.Style;

namespace Consolette;

/// <summary>
/// The visual language of a <see cref="BarChart"/>: bar glyph, direction, colors and
/// value labels. Immutable — make your own variant with a <c>with</c> expression,
/// e.g. <c>BarChartStyles.Gradient with { ShowValues = false }</c>. Colors left null
/// come from the active theme, so presets work everywhere.
/// </summary>
public sealed record BarChartStyle
{
    /// <summary>The glyph used to draw bar cells.</summary>
    public char BarGlyph { get; init; } = '█';

    /// <summary>Draw bars horizontally (default) or vertically as columns.</summary>
    public BarChartOrientation Orientation { get; init; } = BarChartOrientation.Horizontal;

    /// <summary>Color each bar with a step of the accent family instead of one flat color.</summary>
    public bool Gradient { get; init; }

    /// <summary>Color bars by value: accent below 50%, warning 50–89%, error 90%+.</summary>
    public bool ColorByValue { get; init; }

    /// <summary>Show the numeric value after each bar.</summary>
    public bool ShowValues { get; init; } = true;

    /// <summary>Render the label inside the bar (over the fill) when the bar is wide enough.</summary>
    public bool LabelInside { get; init; }

    /// <summary>Use a light fill glyph instead of the solid block.</summary>
    public bool Dim { get; init; }

    /// <summary>Force the ASCII bar glyph (#) regardless of the theme.</summary>
    public bool Ascii { get; init; }

    /// <summary>Explicit bar color; null = theme accent.</summary>
    public UiColor? BarColor { get; init; }

    /// <summary>Explicit label color; null = theme text.</summary>
    public UiColor? LabelColor { get; init; }

    /// <summary>Explicit value color; null = theme muted.</summary>
    public UiColor? ValueColor { get; init; }
}

/// <summary>Bar chart drawing direction.</summary>
public enum BarChartOrientation
{
    /// <summary>Horizontal bars (label, then bar to the right).</summary>
    Horizontal,

    /// <summary>Vertical columns (baseline at the bottom).</summary>
    Vertical,
}

/// <summary>Ready-made <see cref="BarChartStyle"/> presets. All work in every theme and have ASCII fallbacks.</summary>
public static class BarChartStyles
{
    /// <summary>Solid blocks, accent color, values shown: the default look.</summary>
    public static BarChartStyle Default { get; } = new();

    /// <summary>Solid blocks with a gradient across the accent family.</summary>
    public static BarChartStyle Blocks { get; } = new() { BarGlyph = '█', Gradient = true };

    /// <summary>Heavy bars (▓) with a calmer look.</summary>
    public static BarChartStyle Heavy { get; } = new() { BarGlyph = '▓' };

    /// <summary>Light shade bars (░).</summary>
    public static BarChartStyle Light { get; } = new() { BarGlyph = '░' };

    /// <summary>Medium shade bars (▒).</summary>
    public static BarChartStyle Medium { get; } = new() { BarGlyph = '▒' };

    /// <summary>Bars colored by value: accent, warning above 50%, error above 90%.</summary>
    public static BarChartStyle ByValue { get; } = new() { ColorByValue = true };

    /// <summary>No value labels: just labels and bars.</summary>
    public static BarChartStyle Bare { get; } = new() { ShowValues = false };

    /// <summary>Vertical columns instead of horizontal bars.</summary>
    public static BarChartStyle Columns { get; } = new() { Orientation = BarChartOrientation.Vertical };

    /// <summary>ASCII fallback: # bars, pure ASCII.</summary>
    public static BarChartStyle Ascii { get; } = new() { BarGlyph = '#', Ascii = true, ShowValues = true };

    /// <summary>Dim, minimal: light glyphs, no values, muted labels.</summary>
    public static BarChartStyle Minimal { get; } = new() { BarGlyph = '░', ShowValues = false, Dim = true };

    /// <summary>Every preset, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<BarChartStyle> All { get; } =
    [
        Default, Blocks, Heavy, Light, Medium, ByValue, Bare, Columns, Ascii, Minimal,
    ];
}

/// <summary>
/// Fluent builder returned by <see cref="BarChart.From{T}"/>. Mirrors the
/// <see cref="Table"/> builder: configure columns-free data binding, then <see cref="Print"/>.
/// </summary>
public sealed class BarChartBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>
    where T : class
{
    private BarChartStyle _style = BarChartStyles.Default;
    private readonly List<T> _items;
    private readonly Func<T, string> _labelSelector;
    private readonly Func<T, double> _valueSelector;
    private readonly List<(string Header, Func<T, object?> Selector)> _extra = [];

    internal BarChartBuilder(IEnumerable<T> items, Func<T, string> labelSelector, Func<T, double> valueSelector)
    {
        _items = items.ToList();
        _labelSelector = labelSelector;
        _valueSelector = valueSelector;
    }

    /// <summary>Applies a visual style preset.</summary>
    public BarChartBuilder<T> Style(BarChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the chart width (reserved; charts adapt to the terminal by default).</summary>
    public BarChartBuilder<T> Width(int width) => this;

    /// <summary>Fluent builder entry point: returns this so calls can be chained.</summary>
    public BarChartBuilder<T> Align(TextAlignment alignment) => this;

    /// <summary>Renders the chart at the current cursor position.</summary>
    public void Print()
    {
        BarChart chart = Build();
        UI.Print(chart);
    }

    /// <summary>Builds the underlying <see cref="BarChart"/> for manual rendering.</summary>
    public BarChart Build()
    {
        var chart = new BarChart();
        chart.WithStyle(_style);
        foreach (T item in _items)
        {
            chart.Add(_labelSelector(item), _valueSelector(item));
        }

        return chart;
    }
}