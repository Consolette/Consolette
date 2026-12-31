namespace Consolette;

/// <summary>
/// What a <see cref="Canvas"/> draws with. A color, a name such as <c>"orange"</c>, a <see cref="Tone"/> of the theme or a
/// <see cref="Gradient"/> can stand here. Without one, the main color of the theme is used.
/// </summary>
public readonly struct Ink
{
    private enum Kind : byte { Accent, Color, Tone, Series, Gradient }

    private readonly Kind _kind;
    private readonly UiColor _color;
    private readonly int _number;
    private readonly Gradient? _gradient;

    private Ink(Kind kind, UiColor color = default, int number = 0, Gradient? gradient = null) =>
        (_kind, _color, _number, _gradient) = (kind, color, number, gradient);

    /// <summary>Draws in this color.</summary>
    public static implicit operator Ink(UiColor color) => color.Kind == ColorKind.None ? default : new Ink(Kind.Color, color);

    /// <summary>Draws in a color such as "orange" or "#ff8800".</summary>
    public static implicit operator Ink(string color) => UiColor.Parse(color);

    /// <summary>Draws in a color of the theme.</summary>
    public static implicit operator Ink(Tone tone) => new(Kind.Tone, number: (int)tone);

    /// <summary>The color flows from the upper left to the lower right corner of the shape.</summary>
    public static implicit operator Ink(Gradient gradient) => gradient is null ? default : new Ink(Kind.Gradient, gradient: gradient);

    /// <summary>A color of the theme for the parts of a chart, counted from 0.</summary>
    public static Ink Series(int index) => new(Kind.Series, number: Math.Max(0, index));

    /// <summary>Notes what decides how it looks.</summary>
    internal void AddTo(ref PicturePrint print, UiTheme theme)
    {
        const int Steps = 8;
        for (int i = 0; i <= (_kind == Kind.Gradient ? Steps : 0); i++) print.Add(At(i / (double)Steps, theme));
    }

    /// <summary>The color at a place of the shape, from 0 to 1.</summary>
    internal UiColor At(double place, UiTheme theme)
    {
        UiColor color = _kind switch
        {
            Kind.Color => _color,
            Kind.Tone => ((Tone)_number).Style(theme).Foreground,
            Kind.Series => theme.SeriesColor(_number),
            Kind.Gradient => _gradient!.At(place),
            _ => theme.Accent,
        };
        return color.Kind == ColorKind.None ? UiColor.White : color;
    }
}
