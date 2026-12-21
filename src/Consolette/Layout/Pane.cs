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
    public Pane(params UiComponent[] content)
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
        _footer = text;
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

    internal override bool WantsHeight => _height == 0 && _content.WantsHeight;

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
            List<Row> bare = height > 0 ? _content.Fill(width, Math.Max(1, height - head.Count)) : _content.RowsFor(width);
            if (head.Count > 0) bare = [.. _titleAlignment is { } side ? Areas.Across(head, width, side) : head, .. bare];
            if (height > 0 && bare.Count > height) bare.RemoveRange(height, bare.Count - height);
            return bare;
        }

        UiStyle titleStyle = _titleStyle ?? _style.TitleTone.Style(theme).WithBold(!_style.TitleNotBold);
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
        if (UiScreen.HasFocusSince(mark) && _borderStyle is null && _style is { BorderTone: null, Gradient: false }) frame.Border = theme.AccentStyle.WithBold(false);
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

/// <summary>Draws a frame around rows. Panes, columns, cards and callouts use it.</summary>
internal sealed class Frame(PaneStyle look, UiTheme theme)
{
    public UiStyle? Border { get; set; }
    public int Sides { get; init; } = 1;
    public int Rows { get; init; }
    public Row Title { get; init; } = [];
    public Row Footer { get; init; } = [];
    public TextAlignment FooterAlignment { get; init; }

    private bool Has(PaneSides side) => (look.Sides & side) != 0;

    /// <summary>The columns that are not content: lines, space and shadow.</summary>
    public int Across => UI.Plain ? 0 : (Has(PaneSides.Left) ? 1 : 0) + (Has(PaneSides.Right) ? 1 : 0) + 2 * Sides + (look.Shadow ? 1 : 0);

    /// <summary>The rows that are not content: lines, title, space and shadow.</summary>
    public int Down => UI.Plain ? Math.Min(1, Title.Count) + Math.Min(1, Footer.Count) : ((Has(PaneSides.Top) && !look.TitleBand) || Title.Count > 0 ? 1 : 0) + (Has(PaneSides.Bottom) ? 1 : 0) + 2 * Rows + (look.Shadow ? 1 : 0);

    /// <summary>The width that title and footer need.</summary>
    public int LeastWidth => Math.Max(Title.Count > 0 ? Title.Columns() + 6 : 0, Footer.Count > 0 ? Footer.Columns() + 6 : 0) + (look.Shadow ? 1 : 0);

    public List<Row> Around(List<Row> content, int width, int height = 0, int least = 0)
    {
        if (UI.Plain) return PlainRows.Framed(Title, content, Footer, Math.Max(height, least));
        int outer = Math.Max(1, width - (look.Shadow && width > 4 ? 1 : 0));
        bool top = Has(PaneSides.Top) && !look.TitleBand, bottom = Has(PaneSides.Bottom);
        bool band = look.TitleBand && Title.Count > 0;
        bool titleRow = !top && !band && Title.Count > 0; // no line that could carry the title
        int inside = height > 0 ? Math.Max(0, height - Down) : Math.Max(content.Count, least - Down);
        int total = inside + Down - (look.Shadow ? 1 : 0);

        var rows = new List<Row>(total + 1);
        if (top) rows.Add(Edge(look.TopLeft, look.Horizontal, look.TopRight, outer, 0, total, Title, look.TitleAlignment));
        if (band)
        {
            UiStyle fill = RowKit.Filled(Paint(0, 0, outer, total).Foreground).Bold();
            string text = " " + RowKit.Shorten(string.Concat(Title.Select(s => s.Text)), outer - 2) + " ";
            rows.Add(RowKit.Of(text, fill).Aligned(outer, look.TitleAlignment).OnStyle(fill));
        }

        if (titleRow) rows.Add(Side(Title, outer, rows.Count, total));
        for (int i = 0; i < Rows; i++) rows.Add(Side([], outer, rows.Count, total));
        for (int i = 0; i < inside; i++) rows.Add(Side(i < content.Count ? content[i] : [], outer, rows.Count, total));
        for (int i = 0; i < Rows; i++) rows.Add(Side([], outer, rows.Count, total));
        if (bottom) rows.Add(Edge(look.BottomLeft, look.Bottom ?? look.Horizontal, look.BottomRight, outer, total - 1, total, Footer, FooterAlignment));
        if (!look.Shadow || width <= 4) return rows;

        UiStyle shade = theme.IsLight ? UiColor.Rgb(176, 180, 190) : UiColor.Rgb(72, 76, 88);
        for (int i = 1; i < rows.Count; i++) rows[i] = rows[i].Pad(outer).Put("█", shade);
        rows.Add(new Row().Put(" ", default).Put(RowKit.Repeat('▀', outer), shade));
        return rows;
    }

    private UiStyle Paint(int column, int row, int width, int height)
    {
        if (Border is { } own) return own;
        if (look.Gradient) return theme.Gradient.At((column + 2.0 * row) / Math.Max(1, width - 1 + 2.0 * (height - 1)));
        return look.BorderTone is { } tone ? tone.Style(theme).WithBold(false) : theme.BorderStyle;
    }

    /// <summary>A horizontal line with a text in it.</summary>
    private Row Edge(char left, char line, char right, int width, int y, int height, Row text, TextAlignment alignment)
    {
        if (width == 1) return RowKit.Of(line.ToString(), Paint(0, y, 1, height));
        string glyphs = left + RowKit.Repeat(line, width - 2) + right;
        int room = width - 6;
        Row label = text.Count > 0 && room > 0 ? new Row().Put(" ", default).Put(text.Cut(room)).Put(" ", default) : [];
        int columns = label.Columns();
        int start = alignment switch
        {
            TextAlignment.Center => (width - columns) / 2,
            TextAlignment.Right => width - columns - 2,
            _ => 2,
        };
        if (columns == 0) return Line(glyphs, 0, y, width, height);
        return Line(glyphs[..start], 0, y, width, height).Put(label).Put(Line(glyphs[(start + columns)..], start + columns, y, width, height));
    }

    private Row Line(string glyphs, int start, int y, int width, int height)
    {
        if (!look.Gradient || Border is not null) return RowKit.Of(glyphs, Paint(start, y, width, height));
        var row = new Row(glyphs.Length);
        for (int i = 0; i < glyphs.Length; i++) row.Put(glyphs[i].ToString(), Paint(start + i, y, width, height));
        return row;
    }

    /// <summary>A row of content between the lines at the sides.</summary>
    private Row Side(Row content, int width, int y, int height)
    {
        int left = Has(PaneSides.Left) && width > 1 ? 1 : 0, right = Has(PaneSides.Right) && width > 1 ? 1 : 0;
        int space = Math.Min(Sides, Math.Max(0, width - left - right - 1) / 2);
        int inner = Math.Max(0, width - left - right - 2 * space);
        Row middle = new Row().Put(RowKit.Space(space), default).Put(content.Cut(inner)).Pad(width - left - right);
        if (look.Filled) middle = middle.On(theme.Surface);
        var row = new Row();
        if (left > 0) row.Put(look.Vertical.ToString(), look.Filled ? Paint(0, y, width, height).On(theme.Surface) : Paint(0, y, width, height));
        row.Put(middle);
        if (right > 0) row.Put((look.Right ?? look.Vertical).ToString(), Paint(width - 1, y, width, height));
        return row;
    }
}
