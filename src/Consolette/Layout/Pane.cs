using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A frame around anything: a text, a table, a chart, other panes. It is as big as its content; <see cref="Expand"/>
/// makes it as wide as the window.
/// </summary>
public sealed class Pane : UiBlock<Pane>
{
    private readonly Stack _content = new();
    private StyledLine? _footer;
    private TextAlignment? _footerAlignment;
    private PaneStyle _style = PaneStyles.Rounded;
    private UiStyle? _titleStyle, _borderStyle;
    private TextAlignment? _titleAlignment;
    private int _sides = 1, _rows, _height, _least;
    private bool _border = true, _expand;

    /// <summary>A frame around components that stand below each other.</summary>
    public Pane(params IEnumerable<UiComponent> content)
    {
        foreach (UiComponent part in content) _content.Add(part);
    }

    /// <summary>Adds a component below the ones that are already inside. A text works too.</summary>
    public Pane Add(UiComponent content)
    {
        _content.Add(content);
        return this;
    }

    /// <summary>Applies a preset from <see cref="PaneStyles"/>.</summary>
    public Pane Style(PaneStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets a short text in the line at the bottom, for example a hint or a count.</summary>
    public Pane Footer(StyledLine text)
    {
        _footer = text?.InOneRow();
        return this;
    }

    /// <summary>Puts the text of the lower line on the left, in the middle or on the right.</summary>
    public Pane FooterAt(TextAlignment alignment)
    {
        _footerAlignment = alignment;
        return this;
    }

    /// <summary>Colors the frame by its meaning, for example <c>Tone.Error</c>.</summary>
    public Pane Border(Tone tone)
    {
        _style = _style with { BorderTone = tone, Gradient = false };
        return this;
    }

    /// <summary>Colors the frame.</summary>
    public Pane Border(UiColor color) => BorderStyle(color);

    /// <summary>Draws the frame or leaves it out.</summary>
    public Pane Border(bool show)
    {
        _border = show;
        return this;
    }

    /// <summary>Sets color and effects of the frame.</summary>
    public Pane BorderStyle(UiStyle style)
    {
        _borderStyle = style;
        return this;
    }

    /// <summary>Sets color and effects of the title.</summary>
    public Pane TitleStyle(UiStyle style)
    {
        _titleStyle = style;
        return this;
    }

    /// <summary>Puts the title on the left, in the middle or on the right.</summary>
    public Pane TitleAt(TextAlignment alignment)
    {
        _titleAlignment = alignment;
        return this;
    }

    /// <summary>Sets the empty space between frame and content.</summary>
    public new Pane Pad(int sides, int rows = 0)
    {
        (_sides, _rows) = (Math.Max(0, sides), Math.Max(0, rows));
        return this;
    }

    /// <summary>Uses the whole width.</summary>
    public Pane Expand(bool expand = true)
    {
        _expand = expand;
        return this;
    }

    /// <summary>Sets the height with the frame. Content that does not fit is cut.</summary>
    public Pane Height(int rows)
    {
        _height = Math.Max(1, rows);
        return this;
    }

    /// <summary>Sets the smallest height with the frame.</summary>
    public Pane MinHeight(int rows)
    {
        _least = Math.Max(0, rows);
        return this;
    }

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    internal override IEnumerable<UiComponent> Nested => [_content];

    internal override bool WantsHeight => _height == 0 && _content.WantsHeight;

    internal override bool CanGrow => _height == 0 && _content.CanGrow;

    private protected override List<Row> Layout(int width, UiTheme theme) => Build(width, _expand, _height, theme);

    // In an area the frame goes around all of it.
    private protected override List<Row> Layout(int width, int height, UiTheme theme) =>
        Build(width, whole: true, _height > 0 ? Math.Min(_height, height) : height, theme, note: true);

    private List<Row> Build(int width, bool whole, int height, UiTheme theme, bool note = false)
    {
        if (!_border)
        {
            // Without a frame the title is a heading above the content.
            List<Row> head = TitleText.Length > 0 && height != 1 ? TextLayout.Wrap(TitleRow(theme, _titleStyle ?? theme.HeadingStyle), width) : [];
            int before = UiScreen.FocusMark;
            List<Row> bare = height > 0 ? _content.Fill(width, Math.Max(1, height - head.Count)) : _content.RowsFor(width);
            if (head.Count > 0 && UiScreen.SaysFocus && UiScreen.HasFocusSince(before)) head[0] = PlainRows.Marked(head[0], theme);
            if (head.Count > 0) bare = [.. _titleAlignment is { } side ? Areas.Across(head, width, side) : head, .. bare];
            if (height > 0 && bare.Count > height) bare.RemoveRange(height, bare.Count - height);
            return bare;
        }

        UiStyle titleStyle = _titleStyle ?? _style.TitleTone.Style(theme).Bold(!_style.TitleNotBold);
        var frame = new Frame(_style with { TitleAlignment = _titleAlignment ?? _style.TitleAlignment }, theme)
        {
            Border = _borderStyle,
            // In a tiny pane every column counts, if the content needs it.
            Sides = width < 8 && _content.Measure(8).Width > width - 2 - 2 * _sides ? 0 : _sides,
            Rows = _rows,
            Title = TitleRow(theme, titleStyle),
            Footer = _footer?.Row(theme, theme.MutedStyle) ?? [],
            FooterAlignment = _footerAlignment ?? _titleAlignment ?? _style.TitleAlignment,
        };
        int columns = Math.Max(1, width - frame.Across), mark = UiScreen.FocusMark;
        List<Row> rows = height > frame.Down ? _content.Fill(columns, height - frame.Down) : _content.RowsFor(columns);
        if (note) Areas.Limit(rows, columns, height - frame.Down, theme);
        if (UiScreen.HasFocusSince(mark))
        {
            if (_borderStyle is null && _style is { BorderTone: null, Gradient: false }) frame.Border = theme.AccentStyle.Bold(false);
            if (UiScreen.SaysFocus && frame.Title.Count > 0) frame.Title = PlainRows.Marked(frame.Title, theme);
        }

        if (!whole) width = Math.Clamp(Math.Max(RowKit.Widest(rows) + frame.Across, frame.LeastWidth), 1, width);
        return frame.Around(rows, width, height, _least);
    }

    /// <summary>Draws the pane into a rectangle and fills it completely, for screens with a fixed layout.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (width < 1 || height < 1) return;
        UiTheme theme = ThemeManager.Current;
        List<Row> rows = Build(width, whole: true, height, theme);
        bool ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        TextLayout.Draw(buffer, x, y, [.. rows.Select(r => ascii ? RowKit.ToAscii(r.Cut(width)) : r.Cut(width))], height);
    }

    /// <summary>The rectangle inside the frame, for screens that draw the content themselves.</summary>
    public (int ContentX, int ContentY, int ContentWidth, int ContentHeight) GetContentArea(int x, int y, int width, int height) =>
        _border ? (x + 1, y + 1, Math.Max(0, width - 2), Math.Max(0, height - 2)) : (x, y, width, height);
}
