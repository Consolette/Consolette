namespace Consolette;

/// <summary>Words of somebody else, with the name of the author: <c>new Quote("Less is more.", "Mies van der Rohe")</c>.</summary>
public sealed class Quote : UiBlock<Quote>
{
    /// <summary>Longer rows are hard to read, so a text uses at most this width.</summary>
    private const int WidestRow = 72;

    private readonly UiComponent _content;
    private StyledLine? _author, _source;
    private QuoteStyle _style { get => UI.Plain ? QuoteStyles.Bar : field; set; } = QuoteStyles.Bar;

    /// <summary>A component as a quote, with the person who said it.</summary>
    public Quote(UiComponent text, StyledLine? author = null)
    {
        _content = text ?? throw new ArgumentNullException(nameof(text));
        _author = author;
    }

    /// <summary>Sets who said it.</summary>
    public Quote Author(StyledLine author)
    {
        _author = author;
        return this;
    }

    /// <summary>Sets where it is from, for example a book. It stands behind the author.</summary>
    public Quote Source(StyledLine source)
    {
        _source = source;
        return this;
    }

    /// <summary>Applies a preset from <see cref="QuoteStyles"/>.</summary>
    public Quote Style(QuoteStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        bool ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        // In a tiny window every column is for the words.
        return width < 12 ? [.. Words(width, theme), .. By(width, theme, _style.Dash)] : _style.Shape switch
        {
            QuoteShape.Marks or QuoteShape.BigMarks when ascii => Marks(width, theme, "\"", "\""),
            QuoteShape.Marks => Marks(width, theme, "“", "”"),
            QuoteShape.BigMarks => BigMarks(width, theme),
            QuoteShape.Frame => Framed(width, theme),
            QuoteShape.Centered => Centered(width, theme),
            QuoteShape.Lines => Lines(width, theme),
            _ => [.. Words(width - _style.Bar.Length, theme).Concat(By(width - _style.Bar.Length, theme, _style.Dash)).Select(r => RowKit.Of(_style.Bar, theme.AccentStyle.WithBold(false)).Put(r))],
        };
    }

    /// <summary>The words. The rows of a text get about the same length, so that no word stands alone in the last one.</summary>
    private List<Row> Words(int width, UiTheme theme)
    {
        width = Math.Max(1, width);
        if (_content is not StyledLine text) return _content.RowsFor(width);
        UiStyle style = theme.TextStyle.WithItalic();
        int most = Math.Min(width, WidestRow);
        List<Row> rows = text.Layout(most, style);
        if (rows.Count == 1) return rows;
        for (int least = most / 2; least < most;)
        {
            int middle = (least + most) / 2;
            List<Row> closer = text.Layout(middle, style);
            if (closer.Count > rows.Count) least = middle + 1;
            else (rows, most) = (closer, middle);
        }

        return rows;
    }

    /// <summary>The author and the source in one row, or an empty row when there is neither.</summary>
    private Row Who(UiTheme theme)
    {
        Row row = _author?.Row(theme, theme.AccentStyle.WithBold(false)) ?? [];
        if (_source is null) return row;
        if (row.Count > 0) row.Put(", ", theme.MutedStyle);
        return row.Put(_source.Row(theme, theme.MutedStyle));
    }

    private List<Row> By(int width, UiTheme theme, string dash)
    {
        Row who = Who(theme);
        return who.Count == 0 ? [] : TextLayout.Wrap(RowKit.Of(dash, theme.MutedStyle).Put(who), Math.Max(1, width));
    }

    /// <summary>Quotation marks around the words, the author at the right below them.</summary>
    private List<Row> Marks(int width, UiTheme theme, string open, string close)
    {
        List<Row> rows = Words(width - 2, theme);
        for (int i = 0; i < rows.Count; i++) rows[i] = RowKit.Of(i == 0 ? open : " ", theme.AccentStyle).Put(rows[i]);
        rows[^1].Put(close, theme.AccentStyle);
        int whole = Math.Max(RowKit.Widest(rows), Math.Min(width, Who(theme).Columns() + _style.Dash.Length));
        rows.AddRange(By(whole, theme, _style.Dash).Select(r => r.Aligned(whole, TextAlignment.Right)));
        return rows;
    }

    /// <summary>Two big marks at the left, the words beside them.</summary>
    private List<Row> BigMarks(int width, UiTheme theme)
    {
        string[] marks = ["▄▀ ▄▀", "██ ██"];
        List<Row> rows = [.. Words(width - 7, theme), .. By(width - 7, theme, _style.Dash)];
        while (rows.Count < marks.Length) rows.Add([]);
        for (int i = 0; i < rows.Count; i++) rows[i] = RowKit.Of(i < marks.Length ? marks[i] : "     ", theme.AccentStyle.WithBold(false)).Put("  ", default).Put(rows[i]);
        return rows;
    }

    /// <summary>A frame with the author in the lower line.</summary>
    private List<Row> Framed(int width, UiTheme theme)
    {
        PaneStyle look = (_style.Frame ?? PaneStyles.Rounded) with { TitleAlignment = TextAlignment.Right };
        bool line = (look.Sides & PaneSides.Bottom) != 0;
        var frame = new Frame(look, theme) { Footer = line ? Who(theme) : [], Rows = look.Filled ? 1 : 0, FooterAlignment = look.TitleAlignment };
        List<Row> rows = Words(width - frame.Across, theme);
        if (!line) rows.AddRange(By(width - frame.Across, theme, _style.Dash));
        return frame.Around(rows, Math.Min(width, Math.Max(RowKit.Widest(rows) + frame.Across, frame.LeastWidth)));
    }

    /// <summary>In the middle of the window, a short line, the author below it.</summary>
    private List<Row> Centered(int width, UiTheme theme)
    {
        // Two columns at each side stay free, so the text does not look like a normal one.
        List<Row> rows = [.. Words(width - 4, theme).Select(r => r.Aligned(width, TextAlignment.Center))];
        Row who = Who(theme);
        if (who.Count == 0) return rows;
        rows.Add(RowKit.Of("─────", theme.BorderStyle).Aligned(width, TextAlignment.Center));
        rows.AddRange(TextLayout.Wrap(who, width).Select(r => r.Aligned(width, TextAlignment.Center)));
        return rows;
    }

    /// <summary>A line above and below, the author in the lower one.</summary>
    private List<Row> Lines(int width, UiTheme theme)
    {
        List<Row> rows = Words(width, theme);
        Row who = Who(theme).Cut(width - 6);
        int whole = Math.Max(RowKit.Widest(rows), who.Count == 0 ? 0 : who.Columns() + 6);
        rows.Insert(0, RowKit.Of(RowKit.Repeat('─', whole), theme.BorderStyle));
        rows.Add(who.Count == 0
            ? RowKit.Of(RowKit.Repeat('─', whole), theme.BorderStyle)
            : RowKit.Of(RowKit.Repeat('─', whole - who.Columns() - 4) + " ", theme.BorderStyle).Put(who).Put(" ──", theme.BorderStyle));
        return rows;
    }
}

/// <summary>How a <see cref="Quote"/> is arranged.</summary>
public enum QuoteShape
{
    /// <summary>A bar at the left.</summary>
    Bar,

    /// <summary>Quotation marks around the words.</summary>
    Marks,

    /// <summary>Big quotation marks at the left.</summary>
    BigMarks,

    /// <summary>A frame with the author in its lower line.</summary>
    Frame,

    /// <summary>In the middle of the window.</summary>
    Centered,

    /// <summary>A line above and below.</summary>
    Lines,
}

/// <summary>The look of a <see cref="Quote"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record QuoteStyle
{
    /// <summary>How the quote is arranged.</summary>
    public QuoteShape Shape { get; init; }

    /// <summary>The text before every row, for the shape with a bar.</summary>
    public string Bar { get; init; } = "▌ ";

    /// <summary>The text before the author.</summary>
    public string Dash { get; init; } = "— ";

    /// <summary>The frame, for the shape with a frame.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Quote"/>.</summary>
public static class QuoteStyles
{
    /// <summary>A bar at the left. The default.</summary>
    public static QuoteStyle Bar { get; } = new();

    /// <summary>Quotation marks, the author at the right.</summary>
    public static QuoteStyle Marks { get; } = new() { Shape = QuoteShape.Marks };

    /// <summary>Two big quotation marks beside the words.</summary>
    public static QuoteStyle BigMarks { get; } = new() { Shape = QuoteShape.BigMarks };

    /// <summary>A rounded frame with the author in its lower line.</summary>
    public static QuoteStyle Boxed { get; } = new() { Shape = QuoteShape.Frame, Frame = PaneStyles.Rounded };

    /// <summary>A card with its own background.</summary>
    public static QuoteStyle Card { get; } = new() { Shape = QuoteShape.Frame, Frame = PaneStyles.Card };

    /// <summary>In the middle of the window.</summary>
    public static QuoteStyle Centered { get; } = new() { Shape = QuoteShape.Centered };

    /// <summary>A line above and below.</summary>
    public static QuoteStyle Lines { get; } = new() { Shape = QuoteShape.Lines };

    /// <summary>ASCII characters only, like in a mail.</summary>
    public static QuoteStyle Ascii { get; } = new() { Bar = "> ", Dash = "-- ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<QuoteStyle> All { get; } = [Bar, Marks, BigMarks, Boxed, Card, Centered, Lines, Ascii];
}
