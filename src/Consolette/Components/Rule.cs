namespace Consolette;

/// <summary>A line over the whole width, with or without a title. It separates two parts of the output.</summary>
public sealed class Rule : UiBlock<Rule>
{
    private RuleStyle _style { get => UI.Plain ? RuleStyles.Line : field; set; } = RuleStyles.Line;

    /// <summary>A line, with or without a title.</summary>
    public Rule(StyledLine? title = null) => Title(title);

    /// <summary>Applies a preset from <see cref="RuleStyles"/>.</summary>
    public Rule Style(RuleStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets where the title stands in the line.</summary>
    public Rule TitleAt(TextAlignment alignment) => Style(_style with { Alignment = alignment });

    /// <summary>The title stands in the middle. The line has the whole width in any case.</summary>
    public new Rule Center() => TitleAt(TextAlignment.Center);

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        var line = _style.AccentLine ? theme.AccentStyle.Bold(false) : theme.MutedStyle;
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
