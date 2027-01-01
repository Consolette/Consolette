using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The common part of the components that are made of rows of text: a title, a largest width,
/// printing, measuring and drawing. A component only says which rows it has at a width.
/// It takes the width it gets, so it follows the window by itself.
/// </summary>
public abstract class UiBlock<TSelf> : UiComponent where TSelf : UiBlock<TSelf>
{
    private int _maxWidth = int.MaxValue;

    private protected UiBlock()
    {
    }

    private StyledLine? _title;

    internal int LargestWidth => _maxWidth;

    /// <summary>The title without colors, or an empty text.</summary>
    private protected string TitleText => _title?.PlainText ?? string.Empty;

    /// <summary>The title as a line of its own, for a pipe. Null when there is none.</summary>
    internal StyledLine? TitleLine => TitleText.Length > 0 ? _title!.InOneRow() : null;

    /// <summary>The title in one row. The parts that have no color of their own get <paramref name="style"/>.</summary>
    private protected Row TitleRow(UiTheme theme, UiStyle style) => _title?.Row(theme, style) ?? [];

    /// <summary>True for components that put the title into their own frame or line.</summary>
    private protected virtual bool DrawsTitle => false;

    /// <summary>True when the chosen look must use only ASCII characters.</summary>
    private protected virtual bool IsAscii => false;

    /// <summary>
    /// What is held while the rows are made and while the data changes. A component has one when every thread can change it while it is shown.
    /// </summary>
    private protected virtual Lock? Gate => null;

    /// <summary>What a call returns that changes the component: itself, and the windows that show it draw it again.</summary>
    private protected TSelf Redrawn()
    {
        Wake();
        return (TSelf)this;
    }

    /// <summary>The rows at this width.</summary>
    private protected abstract List<Row> Layout(int width, UiTheme theme);

    /// <summary>The rows in an area of this size. Only what can fill a height overrides it.</summary>
    private protected virtual List<Row> Layout(int width, int height, UiTheme theme) => Layout(width, theme);

    /// <summary>
    /// The rows for <see cref="UI.Plain"/>. Only what says something with a drawing, such as a chart, overrides it: there it
    /// becomes a list. For everything else the drawing is taken away from the normal rows.
    /// </summary>
    private protected virtual List<Row> PlainLayout(int width, UiTheme theme) => Layout(width, theme);

    /// <summary>Sets the title. In <c>$"…"</c> tags and formats work.</summary>
    public TSelf Title(StyledLine? title)
    {
        // A title in a frame or in a line has only one row.
        _title = DrawsTitle && title is not null && title.PlainText.AsSpan().ContainsAny('\r', '\n') ? title.Change(RowKit.OneRow) : title;
        return Redrawn();
    }

    /// <summary>Sets the largest width. Without it the component uses what it needs, at most the window.</summary>
    public TSelf Width(int columns)
    {
        _maxWidth = Math.Max(1, columns);
        return Redrawn();
    }

    internal override ScreenBuffer Draw(int width)
    {
        List<Row> rows = RowsFor(width);
        var buffer = ScreenBuffer.Create(Math.Max(1, RowKit.Widest(rows)), rows.Count);
        TextLayout.Draw(buffer, 0, 0, rows, rows.Count);
        return buffer;
    }

    internal override List<Row> RowsFor(int width) => Rows(width, 0);

    /// <summary>The rows when they are data for other programs too, such as JSON or code without a frame, else null.</summary>
    private protected virtual List<Row>? RowsOfData(UiTheme theme) => null;

    internal override List<Row>? LinesForFile()
    {
        if (_maxWidth < int.MaxValue) return null; // somebody wants this width
        using DrawPass pass = DrawPass.Begin();
        UiTheme theme = ThemeManager.Current;
        List<Row>? rows = RowsOfData(theme);
        if (TitleLine is { } title) rows?.Insert(0, title.Row(theme, theme.HeadingStyle));
        return rows;
    }

    internal override List<Row> Fill(int width, int height) => Rows(width, Math.Max(1, height));

    /// <summary>The rows with the title; a height of 0 means as high as the content.</summary>
    private List<Row> Rows(int width, int height)
    {
        if (Gate is not { } gate) return Made(width, height);
        lock (gate) return Made(width, height);
    }

    private List<Row> Made(int width, int height)
    {
        width = Math.Clamp(width, 1, _maxWidth);
        using DrawPass pass = DrawPass.Begin();
        UiTheme theme = ThemeManager.Current;
        UiScreen.Meet(this);
        if (UI.Plain) return PlainForm(width, theme);
        List<Row> title = TitleText.Length > 0 && !DrawsTitle ? TextLayout.Wrap(TitleRow(theme, theme.HeadingStyle), width) : [];
        List<Row> rows = height > 0 ? Layout(width, Math.Max(1, height - title.Count), theme) : FreeLayout(width, theme);
        if (title.Count > 0) rows.InsertRange(0, title);
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i].Cut(width);
            rows[i] = ascii ? RowKit.ToAscii(row) : row;
        }

        if (this is IKeyTaker part && UiScreen.TakesClicks(part)) ClickMap.Mark(rows, part);
        return rows;
    }

    private List<Row> FreeLayout(int width, UiTheme theme)
    {
        bool outside = Areas.HeightIsFree;
        Areas.HeightIsFree = true;
        try
        {
            return Layout(width, theme);
        }
        finally
        {
            Areas.HeightIsFree = outside;
        }
    }

    private List<Row> PlainForm(int width, UiTheme theme)
    {
        List<Row> rows = PlainRows.Of(PlainLayout(width, theme));
        if (TitleText.Length > 0 && !DrawsTitle) rows.InsertRange(0, TextLayout.Wrap(PlainRows.Of(TitleRow(theme, theme.HeadingStyle)), width));
        // Beside other parts everybody has to hear which one has the keys. A list says its name for that too, and not only the item with the cursor.
        if (UiScreen.SaysFocus && this is IKeyTaker { HasFocus: true } part && rows.Count > 0 && (part is IQuestion { Name.Length: > 0 } || !rows.Exists(PlainRows.IsHere)))
            rows[0] = PlainRows.Marked(rows[0], theme);
        return PlainRows.Within(rows, width);
    }

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public override (int Width, int Height) Measure(int availableWidth)
    {
        List<Row> rows = RowsFor(availableWidth);
        return (RowKit.Widest(rows), rows.Count);
    }

    /// <summary>Draws the component into the rectangle and returns the rows used.</summary>
    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (width < 1 || height < 1) return 0;
        using DrawPass pass = DrawPass.Begin();
        List<Row> rows = RowsFor(width);
        if (WantsHeight && Math.Min(height, buffer.Height - y) is > 0 and var room && room != rows.Count) rows = Fill(width, room);
        return TextLayout.Draw(buffer, x, y, rows, height);
    }
}
