namespace Consolette;

/// <summary>
/// One line with short facts at both ends, for the top or the bottom of a window:
/// <c>new StatusBar().Left("READY", Tone.Success).Left("main").Right("UTF-8").Right("12:45").Print()</c>. When the window is narrow the parts in the
/// middle go first.
/// </summary>
public sealed partial class StatusBar : UiBlock<StatusBar>
{
    private readonly List<(StyledLine Text, Tone? Tone)> _left = [], _right = [];
    private StatusBarStyle _style = StatusBarStyles.Band;

    /// <summary>A bar with these facts at the left side.</summary>
    public StatusBar(params StyledLine[] facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        foreach (StyledLine fact in facts) Left(fact);
    }

    /// <summary>Adds a fact at the left side, behind the ones before. With a tone it is the one that everybody sees.</summary>
    public StatusBar Left(StyledLine text, Tone? tone = null) => Add(_left, text, tone);

    /// <summary>Adds a fact at the right side, behind the ones before. The last one stands at the edge.</summary>
    public StatusBar Right(StyledLine text, Tone? tone = null) => Add(_right, text, tone);

    /// <summary>Applies a preset from <see cref="StatusBarStyles"/>.</summary>
    public StatusBar Style(StatusBarStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private StatusBar Add(List<(StyledLine, Tone?)> side, StyledLine text, Tone? tone)
    {
        ArgumentNullException.ThrowIfNull(text);
        side.Add((text.Change(RowKit.OneRow), tone));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_left.Count + _right.Count == 0) return [];
        Row[] left = [.. _left.Select(fact => One(fact.Text, fact.Tone, theme))], right = [.. _right.Select(fact => One(fact.Text, fact.Tone, theme))];
        (int first, int last) = Shown(left, right, width);

        Row start = Side(_left, left, 0, first, points: "►", theme), end = Side(_right, right, right.Length - last, right.Length, points: "◄", theme);
        if (_style.Line != '\0' && first > 0) start = Edge(1, theme).Put(start);
        if (_style.Line != '\0' && last > 0) end.Put(Edge(1, theme));
        int free = width - end.Columns();
        start = start.Cut(Math.Max(0, free));
        Row row = start.Put(Edge(free - start.Columns(), theme)).Put(end).Cut(width);
        return [_style.Band ? row.On(theme.Surface) : row];
    }

    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        var row = new Row();
        foreach (var (text, _) in _left.Concat(_right))
            row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(text.Row(theme, theme.TextStyle));
        return TextLayout.Wrap(row, width);
    }

    private Row One(StyledLine text, Tone? tone, UiTheme theme)
    {
        if (tone is not { } strong) return _style.Shape == StatusBarShape.Pills ? Pill(text.Row(theme, theme.TextStyle).On(theme.Surface), theme.Surface) : Around(text.Row(theme, _style.Quiet ? theme.MutedStyle : theme.TextStyle));
        UiColor color = strong.Color(theme);
        UiStyle filled = RowKit.Filled(color).Bold();
        return _style.Shape switch
        {
            StatusBarShape.Text => Around(text.Row(theme, strong.Style(theme).Bold())),
            StatusBarShape.Pills => Pill(text.Row(theme, filled).On(color), color),
            _ => RowKit.Of(" ", filled).Put(text.Row(theme, filled).On(color)).Put(" ", filled),
        };
    }

    private Row Around(Row text) => RowKit.Of(_style.Before, default).Put(text).Put(_style.After, default);

    private static Row Pill(Row text, UiColor color) => RowKit.Of("▐", color).Put(text).Put("▌", color);

    /// <summary>How many facts stay at each side. The ones in the middle go first: they are the least important ones.</summary>
    private (int Left, int Right) Shown(Row[] left, Row[] right, int width)
    {
        int first = left.Length, last = right.Length, gap = CharacterWidth.Width(_style.Between), edges = _style.Line == '\0' ? 0 : 2;
        int used = Sum(left) + Sum(right) + gap * (Math.Max(0, first - 1) + Math.Max(0, last - 1)) + edges;
        while (first + last > 1 && used + (first > 0 && last > 0 ? 2 : 0) > width)
        {
            bool fromRight = last > 0 && (last >= first || first <= 1);
            Row gone = fromRight ? right[^last--] : left[--first];
            used -= gone.Columns() + ((fromRight ? last : first) > 0 ? gap : 0);
        }

        return (first, last);

        static int Sum(Row[] rows)
        {
            int columns = 0;
            foreach (Row row in rows) columns += row.Columns();
            return columns;
        }
    }

    private Row Side(List<(StyledLine Text, Tone? Tone)> facts, Row[] rows, int from, int to, string points, UiTheme theme)
    {
        var side = new Row();
        bool arrows = _style.Shape == StatusBarShape.Arrows;
        for (int i = from; i < to; i++)
        {
            Tone? tone = facts[i].Tone;
            if (arrows && points == "◄" && tone is { } before) side.Put(points, before.Style(theme).WithBold(false));
            else if (i > from && !(arrows && facts[i - 1].Tone is not null)) side.Put(_style.Between, theme.BorderStyle);
            side.Put(rows[i]);
            if (arrows && points == "►" && tone is { } after) side.Put(points, after.Style(theme).WithBold(false));
        }

        return side;
    }

    /// <summary>What stands between the two sides and at the edges.</summary>
    private Row Edge(int columns, UiTheme theme)
    {
        if (_style.Line == '\0') return RowKit.Of(RowKit.Space(columns), default);
        string line = RowKit.Repeat(_style.Line, columns);
        return _style.Gradient ? RowKit.Paint(line, theme.Gradient) : RowKit.Of(line, theme.BorderStyle);
    }
}

/// <summary>How the facts of a <see cref="StatusBar"/> look.</summary>
public enum StatusBarShape
{
    /// <summary>Text. A fact with a tone has its color.</summary>
    Text,

    /// <summary>A fact with a tone is a filled block.</summary>
    Blocks,

    /// <summary>Every fact is a small label of its own.</summary>
    Pills,

    /// <summary>A filled block that ends in an arrow.</summary>
    Arrows,
}

/// <summary>The look of a <see cref="StatusBar"/>. Make your own with <c>StatusBarStyles.Lines with { Line = '═' }</c>.</summary>
public sealed record StatusBarStyle
{
    /// <summary>How the facts look.</summary>
    public StatusBarShape Shape { get; init; }

    /// <summary>What stands between two facts.</summary>
    public string Between { get; init; } = " │ ";

    /// <summary>What stands before the text of a fact that is not filled.</summary>
    public string Before { get; init; } = string.Empty;

    /// <summary>What stands behind the text of a fact that is not filled.</summary>
    public string After { get; init; } = string.Empty;

    /// <summary>A character that fills the space between the two sides, or 0 for none.</summary>
    public char Line { get; init; }

    /// <summary>The line flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>The whole line has the quiet color of the theme behind it.</summary>
    public bool Band { get; init; }

    /// <summary>Facts without a tone are muted.</summary>
    public bool Quiet { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="StatusBar"/>.</summary>
public static class StatusBarStyles
{
    /// <summary>A filled band, and a block for what is important. The default.</summary>
    public static StatusBarStyle Band { get; } = new() { Shape = StatusBarShape.Blocks, Band = true, Between = "│", Before = " ", After = " " };

    /// <summary>Every fact is a small label.</summary>
    public static StatusBarStyle Pills { get; } = new() { Shape = StatusBarShape.Pills, Between = " " };

    /// <summary>Blocks that point to the middle.</summary>
    public static StatusBarStyle Arrows { get; } = new() { Shape = StatusBarShape.Arrows, Band = true, Between = "·", Before = " ", After = " " };

    /// <summary>The facts stand in a thin line.</summary>
    public static StatusBarStyle Lines { get; } = new() { Line = '─', Between = "──", Before = " ", After = " " };

    /// <summary>The facts stand in a line that flows through the gradient of the theme.</summary>
    public static StatusBarStyle Gradient { get; } = new() { Line = '━', Gradient = true, Between = "·", Before = " ", After = " " };

    /// <summary>Only quiet text with dots.</summary>
    public static StatusBarStyle Quiet { get; } = new() { Between = " · ", Quiet = true };

    /// <summary>ASCII characters only.</summary>
    public static StatusBarStyle Ascii { get; } = new() { Between = "|", Before = " ", After = " ", Line = '-', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<StatusBarStyle> All { get; } = [Band, Pills, Arrows, Lines, Gradient, Quiet, Ascii];
}
