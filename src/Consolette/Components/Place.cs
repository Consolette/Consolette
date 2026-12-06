namespace Consolette;

/// <summary>
/// Says where a component stands: in the middle, on the right, with space around it, in a given height or on a
/// colored background. Usually written as <c>table.Centered()</c> or <c>table.Pad(2, 1)</c>.
/// </summary>
public sealed class Place : UiBlock<Place>
{
    private readonly UiComponent _content;
    private TextAlignment _across = TextAlignment.Left;
    private TextAlignment _down = TextAlignment.Left;
    private int _left, _right, _top, _bottom, _height;
    private UiColor _background;

    public Place(UiComponent content) => _content = content ?? throw new ArgumentNullException(nameof(content));

    /// <summary>In the middle of the width.</summary>
    public Place Center() => Across(TextAlignment.Center);

    /// <summary>On the right side.</summary>
    public Place Right() => Across(TextAlignment.Right);

    /// <summary>On the left side. The default.</summary>
    public Place Left() => Across(TextAlignment.Left);

    /// <summary>In the middle of the height that <see cref="Height"/> sets.</summary>
    public Place Middle() => Down(TextAlignment.Center);

    /// <summary>At the end of the height that <see cref="Height"/> sets.</summary>
    public Place Bottom() => Down(TextAlignment.Right);

    /// <summary>Sets the smallest number of rows.</summary>
    public Place Height(int rows)
    {
        _height = Math.Max(0, rows);
        return this;
    }

    /// <summary>Empty columns on both sides and empty rows above and below.</summary>
    public new Place Pad(int sides, int rows = 0) => Pad(sides, rows, sides, rows);

    /// <summary>Empty space on every side.</summary>
    public Place Pad(int left, int top, int right, int bottom)
    {
        (_left, _top, _right, _bottom) = (Math.Max(0, left), Math.Max(0, top), Math.Max(0, right), Math.Max(0, bottom));
        return this;
    }

    /// <summary>Fills the background of the whole place.</summary>
    public Place Fill(UiColor color)
    {
        _background = color;
        return this;
    }

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        // In a very narrow window the space goes first, then the content.
        int left = Math.Min(_left, Math.Max(0, width - 1) / 2), right = Math.Min(_right, Math.Max(0, width - 1 - left));
        List<Row> rows = _content.RowsFor(width - left - right);
        bool wide = _across != TextAlignment.Left || _background.Kind != ColorKind.None;
        int inner = wide ? width - left - right : RowKit.Widest(rows);
        int widest = RowKit.Widest(rows), before = _across switch
        {
            TextAlignment.Center => (inner - widest) / 2,
            TextAlignment.Right => inner - widest,
            _ => 0,
        };

        var placed = new List<Row>(rows.Count + _top + _bottom);
        int free = Math.Max(0, _height - rows.Count - _top - _bottom);
        int above = _down switch { TextAlignment.Center => free / 2, TextAlignment.Right => free, _ => 0 };
        placed.AddRange(Enumerable.Range(0, _top + above).Select(_ => new Row()));
        placed.AddRange(rows.Select(row => new Row().Put(RowKit.Space(left + before), default).Put(row)));
        placed.AddRange(Enumerable.Range(0, _bottom + free - above).Select(_ => new Row()));
        if (_background.Kind == ColorKind.None) return placed;
        return [.. placed.Select(row => row.Pad(width).On(_background))];
    }

    private Place Across(TextAlignment alignment)
    {
        _across = alignment;
        return this;
    }

    private Place Down(TextAlignment alignment)
    {
        _down = alignment;
        return this;
    }
}
