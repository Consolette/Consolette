
namespace Consolette;

/// <summary>A line over the whole width, with or without a title. It separates two parts of the output.</summary>
public sealed class Rule : UiBlock<Rule>
{
    private RuleStyle _style { get => UI.Plain ? RuleStyles.Line : field; set; } = RuleStyles.Line;

    /// <summary>A line, with or without a title.</summary>
    public Rule(string title = "") => Title(title);

    /// <summary>A line with a title that has colors: <c>new Rule(UI.Markup($"Build &lt;accent&gt;{number}&lt;/&gt;"))</c>.</summary>
    public Rule(StyledLine title) => Title(title);

    /// <summary>Applies a preset from <see cref="RuleStyles"/>.</summary>
    public Rule Style(RuleStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        var line = _style.AccentLine ? theme.AccentStyle.WithBold(false) : theme.MutedStyle;
        // The title keeps at least two characters of line on each side.
        Row title = TitleRow(theme, theme.HeadingStyle).Cut(Math.Max(0, width - 4 - _style.Open.Length - _style.Close.Length));
        if (title.Columns() == 0) return [RowKit.Of(Line(0, width, width), line)];

        Row middle = RowKit.Of(_style.Open, line).Put(title).Put(_style.Close, line);
        int free = width - middle.Columns();
        int left = _style.Alignment switch { TextAlignment.Center => free / 2, TextAlignment.Right => free - 2, _ => 2 };
        return [RowKit.Of(Line(0, left, free), line).Put(middle).Put(Line(left, free - left, free), line)];
    }

    /// <summary>A part of the line. A fading line gets thinner from left to right.</summary>
    private string Line(int start, int length, int total)
    {
        if (!_style.Fade) return RowKit.Repeat(_style.Glyph, length);
        const string thinner = "━━━───╌╌···";
        return string.Create(Math.Max(0, length), (start, total), static (span, at) =>
        {
            for (int i = 0; i < span.Length; i++) span[i] = thinner[(at.start + i) * thinner.Length / Math.Max(1, at.total)];
        });
    }
}

/// <summary>The look of a <see cref="Rule"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record RuleStyle
{
    /// <summary>The character of the line.</summary>
    public char Glyph { get; init; } = '─';

    /// <summary>Where the title is.</summary>
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;

    /// <summary>The text before the title.</summary>
    public string Open { get; init; } = " ";

    /// <summary>The text after the title.</summary>
    public string Close { get; init; } = " ";

    /// <summary>The line has the accent color of the theme.</summary>
    public bool AccentLine { get; init; }

    /// <summary>The line gets thinner from left to right.</summary>
    public bool Fade { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Rule"/>.</summary>
public static class RuleStyles
{
    /// <summary>A thin line, the title on the left. The default.</summary>
    public static RuleStyle Line { get; } = new();

    /// <summary>The title in the middle.</summary>
    public static RuleStyle Centered { get; } = new() { Alignment = TextAlignment.Center };

    /// <summary>The title on the right.</summary>
    public static RuleStyle Right { get; } = new() { Alignment = TextAlignment.Right };

    /// <summary>A heavy line.</summary>
    public static RuleStyle Heavy { get; } = new() { Glyph = '━' };

    /// <summary>Two lines.</summary>
    public static RuleStyle Double { get; } = new() { Glyph = '═' };

    /// <summary>A dashed line.</summary>
    public static RuleStyle Dashed { get; } = new() { Glyph = '╌' };

    /// <summary>A line of dots.</summary>
    public static RuleStyle Dotted { get; } = new() { Glyph = '·' };

    /// <summary>The title between brackets.</summary>
    public static RuleStyle Bracket { get; } = new() { Open = "┤ ", Close = " ├", Alignment = TextAlignment.Center };

    /// <summary>The line in the accent color.</summary>
    public static RuleStyle Accent { get; } = new() { Glyph = '━', AccentLine = true };

    /// <summary>The line gets thinner until it is gone.</summary>
    public static RuleStyle Fade { get; } = new() { Fade = true, AccentLine = true };

    /// <summary>ASCII characters only.</summary>
    public static RuleStyle Ascii { get; } = new() { Glyph = '-', Open = "[ ", Close = " ]", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<RuleStyle> All { get; } =
        [Line, Centered, Right, Heavy, Double, Dashed, Dotted, Bracket, Accent, Fade, Ascii];
}
