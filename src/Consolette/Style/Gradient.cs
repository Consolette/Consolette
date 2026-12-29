namespace Consolette;

/// <summary>
/// Colors that flow into each other: <c>new Gradient("#ff5f6d", "#ffc371")</c>. Titles, borders, bars and big
/// text can use one. A theme brings its own gradient.
/// </summary>
public sealed class Gradient
{
    private readonly UiColor[] _colors;

    /// <summary>Colors that flow into each other, from the first one to the last one.</summary>
    public Gradient(params UiColor[] colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        _colors = colors.Length > 0 ? colors.AsSpan().ToArray() : [UiColor.None];
    }

    /// <summary>The colors in their order.</summary>
    public IReadOnlyList<UiColor> Colors => _colors;

    /// <summary>The color at a position from 0 (start) to 1 (end).</summary>
    public UiColor At(double position)
    {
        if (_colors.Length == 1) return _colors[0];
        // Palette colors cannot be mixed: a terminal draws them the way its owner likes. The nearest one is used.
        double at = Math.Clamp(double.IsNaN(position) ? 0 : position, 0, 1) * (_colors.Length - 1);
        int left = Math.Min((int)at, _colors.Length - 2);
        UiColor from = _colors[left], to = _colors[left + 1];
        if (from.Kind != ColorKind.Rgb || to.Kind != ColorKind.Rgb) return at - left < 0.5 ? from : to;
        return from.Mix(to, at - left);
    }

    /// <summary>The same colors in the opposite order.</summary>
    public Gradient Reversed()
    {
        UiColor[] colors = _colors.AsSpan().ToArray();
        Array.Reverse(colors);
        return new(colors);
    }

    /// <summary>Warm red to yellow.</summary>
    public static Gradient Sunset { get; } = new("#ff5f6d", "#ff9966", "#ffd166");

    /// <summary>Deep blue to turquoise.</summary>
    public static Gradient Ocean { get; } = new("#4c6fff", "#22b8e6", "#4ff0c5");

    /// <summary>Violet over pink to orange.</summary>
    public static Gradient Neon { get; } = new("#7b5cff", "#ff4fd8", "#ff9f43");

    /// <summary>Fresh greens.</summary>
    public static Gradient Forest { get; } = new("#1f9d55", "#8bdc65", "#f0f3a5");

    /// <summary>Dark red over orange to light yellow.</summary>
    public static Gradient Fire { get; } = new("#c81d25", "#ff7b00", "#ffe66d");

    /// <summary>All colors of the rainbow.</summary>
    public static Gradient Rainbow { get; } = new("#ff5c5c", "#ffb03a", "#f4e64f", "#4fd675", "#43b7ff", "#9a7bff", "#ff6fd0");

    /// <summary>Green over yellow to red: good to bad.</summary>
    public static Gradient Traffic { get; } = new("#3fb950", "#f2cc60", "#f85149");
}
