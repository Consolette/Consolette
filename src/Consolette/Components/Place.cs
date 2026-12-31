namespace Consolette;

/// <summary>
/// Says where a component stands: in the middle, on the right, with space around it, in a given height or on a
/// colored background. Usually written as <c>table.Center()</c> or <c>table.Pad(2, 1)</c>.
/// </summary>
public sealed class Place : UiBlock<Place>
{
    private readonly UiComponent _content;
    private TextAlignment _across = TextAlignment.Left;
    private TextAlignment _down = TextAlignment.Left;
    private int _left, _right, _top, _bottom, _height;
    private UiColor _background;
    private ComponentSpot? _spot;

    /// <summary>Moves a component inside of its room.</summary>
    public Place(UiComponent content) => _content = content ?? throw new ArgumentNullException(nameof(content));

    /// <summary>In the middle of the width.</summary>
    public new Place Center() => Across(TextAlignment.Center);

    /// <summary>On the right side.</summary>
    public Place Right() => Across(TextAlignment.Right);

    /// <summary>On the left side. The default.</summary>
    public Place Left() => Across(TextAlignment.Left);

    /// <summary>In the middle of the height that <see cref="Height"/> sets, or of the screen or area it stands in.</summary>
    public Place Middle() => Down(TextAlignment.Center);

    /// <summary>At the end of the height that <see cref="Height"/> sets, or of the screen or area it stands in.</summary>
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

    /// <summary>Does this when somebody clicks on the component, or on its background when it has one. It needs a window with <see cref="UiScreen.Mouse"/>.</summary>
    public new Place OnClick(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return OnClick(() =>
        {
            action();
            return Task.CompletedTask;
        });
    }

    /// <summary>The same for work that waits. The window goes on, and a new picture is drawn at the end.</summary>
    public new Place OnClick(Func<Task> action)
    {
        (_spot ??= new ComponentSpot()).Run = action ?? throw new ArgumentNullException(nameof(action));
        return this;
    }

    /// <summary>
    /// The menu of the component, for the right button of the mouse and for Shift+F10: <c>.OnMenu(menu => menu.Add("Reload", Reload))</c>. It is filled each
    /// time it opens. What is inside can have a menu of its own, for example every row of a table.
    /// </summary>
    public new Place OnMenu(Action<Menu> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        (_spot ??= new ComponentSpot()).Menu = (screen, at) => screen.Ask(fill, at);
        return this;
    }

    /// <summary>
    /// Says what the component is for: <c>.Hint("Loads the data again")</c>. In a window with <see cref="UiScreen.Mouse"/> it stands beside the pointer that
    /// rests there for half a second, and in the list of all keys while the component has the focus.
    /// </summary>
    public new Place Hint(StyledLine text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text?.PlainText, nameof(text));
        (_spot ??= new ComponentSpot()).Hint = text;
        return this;
    }

    /// <summary>The columns of a <see cref="Grid"/> that the component goes over.</summary>
    internal int Columns { get; private set; } = 1;

    /// <summary>Goes over several columns of a <see cref="Grid"/>.</summary>
    public new Place Span(int columns)
    {
        Columns = Math.Max(1, columns);
        return this;
    }

    /// <summary>The space at the right is a part of the size, also when nothing is drawn there.</summary>
    public override (int Width, int Height) Measure(int availableWidth)
    {
        (int width, int height) = base.Measure(availableWidth);
        return (Math.Min(Math.Max(1, availableWidth), width + (_background.Kind == ColorKind.None && _across == TextAlignment.Left ? _right : 0)), height);
    }

    internal override IEnumerable<UiComponent> Nested => [_content];

    internal override bool WantsHeight => _content.WantsHeight;

    internal override bool CanGrow => _across == TextAlignment.Left && _down == TextAlignment.Left && _content.CanGrow;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, _height, fill: false);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => Layout(width, Math.Max(height, _height), fill: true);

    private List<Row> Layout(int width, int height, bool fill)
    {
        // In a very narrow window the space goes first, then the content.
        int left = Math.Min(_left, Math.Max(0, width - 1) / 2), right = Math.Min(_right, Math.Max(0, width - 1 - left));
        // Without a side to stand on, the component fills the area; else it keeps its own size.
        fill &= _across == TextAlignment.Left && _down == TextAlignment.Left;
        ComponentSpot? spot = _spot is not null && UiScreen.Marks(_spot) ? _spot : null;
        List<Row> rows = UiScreen.Inside(spot, () => fill || (height > 0 && _content.WantsHeight)
            ? _content.Fill(width - left - right, Math.Max(1, height - _top - _bottom))
            : _content.RowsFor(width - left - right));
        if (spot is not null) rows = [.. rows.Select(row => ClickMap.Mark(row, spot))];
        bool wide = _across != TextAlignment.Left || _background.Kind != ColorKind.None;
        int inner = wide ? width - left - right : RowKit.Widest(rows);
        // Every row of a text stands in the middle; the rows of a table or a chart stay together.
        bool alone = _content.AsText is not null;
        int widest = RowKit.Widest(rows);
        int Before(Row row)
        {
            int free = inner - (alone ? row.Columns() : widest);
            return _across switch { TextAlignment.Center => free / 2, TextAlignment.Right => free, _ => 0 };
        }

        var placed = new List<Row>(rows.Count + _top + _bottom);
        int free = Math.Max(0, height - rows.Count - _top - _bottom);
        int above = _down switch { TextAlignment.Center => free / 2, TextAlignment.Right => free, _ => 0 };
        placed.AddRange(Enumerable.Range(0, _top + above).Select(_ => new Row()));
        foreach (Row row in rows)
        {
            Row own = new Row().Put(RowKit.Space(left + Before(row)), default).Put(row);
            // The space behind it belongs to it too, or a frame around it would end directly behind the text.
            placed.Add(_across == TextAlignment.Center ? own.Pad(left + inner) : own);
        }

        placed.AddRange(Enumerable.Range(0, _bottom + free - above).Select(_ => new Row()));
        if (_background.Kind == ColorKind.None) return placed;
        List<Row> filled = [.. placed.Select(row => row.Pad(width).On(_background))];
        if (spot is not null) ClickMap.Mark(filled, spot);
        return filled;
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
