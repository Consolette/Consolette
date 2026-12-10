namespace Consolette;

/// <summary>What a piece of code or data is. The theme gives every part its color.</summary>
internal enum CodePart : byte
{
    Text, Keyword, Type, Function, Property, String, Number, Literal, Comment, Sign, Meta, Added, Removed, Place,
}

/// <summary>
/// The colors of code in a theme. They come from the chart colors: strings get the one that is nearest to green,
/// numbers the warmest one, and no two parts share a color as long as the theme has enough of them.
/// </summary>
internal sealed class CodePaint
{
    private static CodePaint? _last;

    private readonly UiTheme _theme;
    private readonly UiStyle[] _styles = new UiStyle[(int)CodePart.Place + 1];

    private CodePaint(UiTheme theme)
    {
        _theme = theme;
        UiColor main = theme.Accent;
        List<UiColor> pool = [.. theme.Series, theme.Success, theme.Info, theme.Secondary, theme.Warning];
        pool.RemoveAll(color => Near(color, main));

        // Without colors in the theme, bold letters show the words of the language.
        this[CodePart.Keyword] = UiStyle.Plain.Color(main).WithBold(Hue(main) < 0);
        this[CodePart.String] = Pick(130);
        this[CodePart.Number] = Pick(30);
        this[CodePart.Function] = Pick(212);
        this[CodePart.Type] = Pick(175);
        this[CodePart.Property] = this[CodePart.Function];
        this[CodePart.Meta] = this[CodePart.Type];
        this[CodePart.Literal] = this[CodePart.Keyword];
        this[CodePart.Text] = theme.TextStyle;
        this[CodePart.Sign] = theme.MutedStyle;
        this[CodePart.Comment] = theme.MutedStyle.Italic();
        this[CodePart.Added] = theme.SuccessStyle;
        this[CodePart.Removed] = theme.ErrorStyle;
        this[CodePart.Place] = theme.InfoStyle;

        UiStyle Pick(double hue)
        {
            if (pool.Count == 0) return theme.TextStyle;
            UiColor best = pool.MinBy(color => Hue(color) is >= 0 and var own ? 180 - Math.Abs(Math.Abs(own - hue) % 360 - 180) : 400);
            pool.RemoveAll(color => Near(color, best));
            return best.Kind == ColorKind.Rgb ? UiTheme.Readable(best, theme.Surface, theme.Text, 4) : best;
        }
    }

    public UiStyle this[CodePart part]
    {
        get => _styles[(int)part];
        private init => _styles[(int)part] = value;
    }

    /// <summary>The colors for a theme. The last ones are kept, because most programs have one theme.</summary>
    public static CodePaint For(UiTheme theme)
    {
        CodePaint? last = _last;
        return last is not null && ReferenceEquals(last._theme, theme) ? last : _last = new CodePaint(theme);
    }

    /// <summary>True for two colors that look almost the same.</summary>
    private static bool Near(UiColor one, UiColor other)
    {
        var (r, g, b) = one.ToRgb();
        var (r2, g2, b2) = other.ToRgb();
        return Math.Abs(r - r2) + Math.Abs(g - g2) + Math.Abs(b - b2) < 60;
    }

    /// <summary>The place on the color wheel from 0 to 360 (red, yellow, green, blue), or -1 for gray.</summary>
    private static double Hue(UiColor color)
    {
        var (r, g, b) = color.ToRgb();
        int max = Math.Max(r, Math.Max(g, b)), span = max - Math.Min(r, Math.Min(g, b));
        if (span < 24) return -1;
        double at = max == r ? (g - b) / (double)span : max == g ? 2 + (b - r) / (double)span : 4 + (r - g) / (double)span;
        return at < 0 ? at * 60 + 360 : at * 60;
    }
}
