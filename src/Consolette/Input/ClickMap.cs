using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Where somebody can click in the picture of a window. The parts mark their rows while they are drawn, the marks go through frames, panes and
/// scrolled areas like links, and here they come out of the finished picture. So the terminal gets the same characters as without a mouse.
/// </summary>
internal sealed class ClickMap
{
    /// <summary>The item of a click that hits a part, but nothing special in it.</summary>
    public const int Nothing = -1;

    private const int Text = -1_000_000; // from here down an item is a place in a typed text
    private const int Keys = -1000; // from here down an item is a key

    // What a page of UI.Serve has to know of a place: "t" for a typed text, "w" for the row of a table, "c" and "r" for a line that moves to the side or up
    // and down, "p" for a part that a program has made itself, and "-" for the rest.
    private const string Kinds = "-twcrp";
    private static readonly LinkTarget?[] ForPage = new LinkTarget?[2 * 6]; // a picture has only their numbers, so somebody has to hold them

    private readonly LinkTarget?[] _places;
    private readonly int _width;

    private ClickMap(LinkTarget?[] places, int width) => (_places, _width) = (places, width);

    /// <summary>Takes all marks out of the picture and gives the real links back.</summary>
    /// <param name="frame">The finished picture.</param>
    /// <param name="hasMenu">
    /// The picture goes to a page of <c>UI.Serve</c>. There the mouse marks every text without the program, and the right button opens the menu of the
    /// browser. So the page has to know where both belong to the program, and this says whether a part has a menu. Null for every other terminal.
    /// </param>
    public static ClickMap Take(ScreenBuffer frame, Func<IKeyTaker, bool>? hasMenu = null)
    {
        Span<Cell> cells = frame.Cells.AsSpan(0, frame.Width * frame.Height);
        var places = new LinkTarget?[cells.Length];
        (IKeyTaker? Part, bool HasMenu) last = default; // mostly the same part stands in many cells
        for (int i = 0; i < cells.Length; i++)
        {
            UiStyle style = cells[i].Style;
            if (style.Target is not { Part: { } part } mark) continue;
            places[i] = mark;
            if (hasMenu is not null && !ReferenceEquals(part, last.Part)) last = (part, hasMenu(part));
            cells[i].Style = style.WithTarget(mark.Below ?? (hasMenu is null ? null : TargetOf(KindOf(mark), last.HasMenu)));
        }

        return new ClickMap(places, frame.Width);
    }

    /// <summary>Its place in <see cref="Kinds"/>.</summary>
    private static int KindOf(LinkTarget mark) => mark.Part switch
    {
        _ when IndexOf(mark.Item) is not null => 1,
        IMarking rows when rows.IsPlace(mark.Item) => 2,
        SplitBorder { IsUpright: true } => 3,
        SplitBorder => 4,
        _ => mark.Row >= 0 ? 5 : 0,
    };

    /// <summary>The same as an address, with "m" behind it for a menu: <c>at:tm</c>. Null when the page needs to know nothing.</summary>
    private static LinkTarget? TargetOf(int kind, bool hasMenu) =>
        kind == 0 && !hasMenu ? null : ForPage[(2 * kind) + (hasMenu ? 1 : 0)] ??= LinkTarget.To($"at:{Kinds[kind]}{(hasMenu ? "m" : "")}");

    /// <summary>
    /// The part at this place and what was hit in it. A row ends with its text, so a click behind the text belongs to what stands at the left of it.
    /// Null when nothing there takes a click.
    /// </summary>
    public (IKeyTaker Part, int Item, bool IsBehind)? At(int column, int row)
    {
        if (column < 0 || column >= _width || row < 0 || row >= _places.Length / Math.Max(1, _width)) return null;
        int start = row * _width + column;
        for (int i = start; i >= row * _width; i--)
        {
            if (_places[i] is not { Part: { } part } mark) continue;
            if (part is Beginning || (i < start && part is SplitBorder)) return null; // what stands at the left of it is something else
            if (i < start && part is ClickSpot) continue;
            // Behind a typed text stand blanks or a quiet word of the same question. A click there is one behind the text.
            for (int text = i; mark.Item == Nothing && text >= row * _width && ReferenceEquals(_places[text]?.Part, part); text--)
            {
                if (IndexOf(_places[text]!.Item) is not null) return (part, _places[text]!.Item, true);
            }

            return (part, mark.Item, i < start);
        }

        return null;
    }

    /// <summary>
    /// The place in this typed text or table that is nearest to the pointer: the one below it, or the first or the last one of its row, and above or below
    /// everything one of the row at its edge. Null when nothing of it is in the picture.
    /// </summary>
    public MarkDrag? Near(object part, IMarking marking, int column, int row, bool rests)
    {
        int top = Array.FindIndex(_places, IsPlace), bottom = Array.FindLastIndex(_places, IsPlace);
        if (top < 0) return null;
        (top, bottom) = (top / _width, bottom / _width);
        int at = Math.Clamp(row, top, bottom), start = at * _width;
        int first = Array.FindIndex(_places, start, _width, IsPlace);
        if (first < 0) return null; // something covers this row, or it is a line between two rows of a table
        first -= start;
        int last = Array.FindLastIndex(_places, start + _width - 1, _width, IsPlace) - start, nearest = Math.Clamp(column, first, last);
        while (!IsPlace(_places[start + nearest])) nearest--;
        int edge = row <= 0 && top == 0 ? -1 : (row + 1) * _width >= _places.Length && (bottom + 1) * _width >= _places.Length ? 1 : 0;
        return new MarkDrag(_places[start + nearest]!.Item, column < first ? -1 : column > last ? 1 : 0, column - first, row - at, edge, rests);

        bool IsPlace(LinkTarget? mark) => mark is not null && ReferenceEquals(mark.Part, part) && marking.IsPlace(mark.Item);
    }

    /// <summary>The first cell of a part, or of an item in it. Null when it is not in the picture.</summary>
    public (int Column, int Row)? PlaceOf(IKeyTaker part, int? item = null)
    {
        int at = Array.FindIndex(_places, mark => mark is not null && ReferenceEquals(mark.Part, part) && (item is null || mark.Item == item));
        return at < 0 ? null : (at % _width, at / _width);
    }

    /// <summary>The left upper corner of the part that was hit at this place. It is above the window when its first rows are scrolled away.</summary>
    public (int Column, int Row) CornerOf(IKeyTaker part, int column, int row)
    {
        int left = _width, top = -1;
        for (int i = 0; i < _places.Length; i++)
        {
            if (!ReferenceEquals(_places[i]?.Part, part)) continue;
            if (top < 0) top = i / _width;
            left = Math.Min(left, i % _width);
        }

        for (int i = row * _width + column; i >= row * _width; i--)
        {
            if (_places[i] is { Row: >= 0 } mark && ReferenceEquals(mark.Part, part)) return (left, row - mark.Row);
        }

        return (Math.Min(left, column), top < 0 ? row : top);
    }

    /// <summary>The item for a place in a typed text.</summary>
    public static int TextAt(int index) => Text - index;

    /// <summary>The place in a typed text, or null for another item.</summary>
    public static int? IndexOf(int item) => item <= Text ? Text - item : null;

    /// <summary>The item for a sign that works like a key of its question.</summary>
    public static int ItemOf(ConsoleKey key) => Keys - (int)key;

    /// <summary>The key of such a sign, or null for another item.</summary>
    public static ConsoleKeyInfo? KeyOf(int item) => Keys - item is >= 0 and <= 255 and var key ? new ConsoleKeyInfo('\0', (ConsoleKey)key, false, false, false) : null;

    /// <summary>Makes a sign and the blank beside it a place that works like a key. It is the first of these <paramref name="signs"/> in the row.</summary>
    public static Row Sign(Row row, IKeyTaker part, string signs, ConsoleKey key)
    {
        int at = row.FindIndex(piece => piece.Text.AsSpan().IndexOfAny(signs) >= 0);
        if (at < 0) return row;
        TextSegment whole = row[at];
        int from = whole.Text.AsSpan().IndexOfAny(signs), to = from + 1;
        if (from > 0 && whole.Text[from - 1] == ' ') from--;
        if (to < whole.Text.Length && whole.Text[to] == ' ') to++;
        return [.. row[..at], .. new Row().Put(whole.Text[..from], whole.Style),
            whole with { Text = whole.Text[from..to], Style = whole.Style.WithTarget(LinkTarget.To(part, ItemOf(key), null)) },
            .. new Row().Put(whole.Text[to..], whole.Style), .. row[(at + 1)..]];
    }

    /// <summary>Marks every character. <paramref name="item"/> gives the item for its column.</summary>
    public static Row Each(Row row, IKeyTaker part, Func<int, int> item)
    {
        var marked = new Row();
        int column = 0;
        foreach (TextSegment piece in row)
        {
            for (int i = 0; i < piece.Text.Length;)
            {
                int length = CharacterWidth.NextCluster(piece.Text.AsSpan(i), out int width);
                marked.Add(new TextSegment(piece.Text.Substring(i, length), piece.Style.WithTarget(LinkTarget.To(part, item(column), piece.Style.Target))));
                column += width;
                i += length;
            }
        }

        return marked;
    }

    /// <summary>
    /// The style of the first cell of a component that stands beside another one. A click behind it does not belong to what is at the left side any more.
    /// </summary>
    public static UiStyle Begins(UiStyle style) =>
        !UiScreen.IsForMouse || style.Target is { Part: not null } ? style : style.WithTarget(LinkTarget.To(Beginning.Here, Nothing, style.Target));

    /// <summary>What else this style is besides the beginning of a component: a link, a place to click, or nothing.</summary>
    public static LinkTarget? LinkOf(UiStyle style) => style.Target is { Part: Beginning } begins ? begins.Below : style.Target;

    /// <summary>Marks what was put into the row after its first <paramref name="from"/> pieces.</summary>
    public static void MarkFrom(Row row, int from, IKeyTaker part, int item)
    {
        for (int i = from; i < row.Count; i++) row[i] = row[i] with { Style = row[i].Style.WithTarget(LinkTarget.To(part, item, row[i].Style.Target)) };
    }

    /// <summary>The name of a key as a place to click: the key is pressed then. Names such as "type" or "↑↓" stay as they are.</summary>
    public static Row Key(Row row, string name) => UiScreen.IsForMouse && KeyText.ToPress(name) is { } key ? Mark(row, new KeyMark(key, UiScreen.Asked)) : row;

    /// <summary>Marks every piece of these rows that has no mark yet. What is inside of a part was marked before it.</summary>
    public static void Mark(List<Row> rows, IKeyTaker part, int item = Nothing)
    {
        for (int i = 0; i < rows.Count; i++) rows[i] = Mark(rows[i], part, item);
    }

    /// <summary>Marks the rows of a component that a program has made, when it takes keys. An empty one gets a blank, so a click there counts too.</summary>
    public static List<Row> Own(List<Row> rows, UiComponent component)
    {
        if (component is not IKeyTaker part || !UiScreen.TakesClicks(part)) return rows;
        var marked = new List<Row>(rows.Count);
        foreach (Row row in rows) marked.Add(Mark(row.Count == 0 ? RowKit.Of(" ", default) : row, part, Nothing, marked.Count));
        return marked;
    }

    /// <summary>The same for one that has drawn into this rectangle of a buffer.</summary>
    public static void Own(ScreenBuffer buffer, int x, int y, int width, int height, UiComponent component)
    {
        if (component is not IKeyTaker part || !UiScreen.TakesClicks(part)) return;
        for (int row = 0; row < height; row++)
        {
            LinkTarget? mark = null;
            for (int column = 0; column < width; column++)
            {
                Cell cell = buffer.ReadCell(x + column, y + row);
                if ((cell.IsEmpty && column > 0) || LinkOf(cell.Style) is { Part: not null }) continue;
                LinkTarget? link = LinkOf(cell.Style);
                buffer.SetStyle(x + column, y + row, cell.Style.WithTarget(link is null ? mark ??= LinkTarget.To(part, Nothing, null, row) : LinkTarget.To(part, Nothing, link, row)));
            }
        }
    }

    /// <summary>The same row with marks. The old one stays as it is, because a part can keep it for the next picture.</summary>
    /// <param name="row">The row.</param>
    /// <param name="part">What gets the click.</param>
    /// <param name="item">What was hit in it then.</param>
    /// <param name="number">The number of the row in the part, or -1.</param>
    public static Row Mark(Row row, IKeyTaker part, int item = Nothing, int number = -1)
    {
        var marked = new Row();
        LinkTarget? plain = null;
        foreach (TextSegment piece in row)
        {
            LinkTarget? link = LinkOf(piece.Style);
            if (link is { Part: not null })
            {
                marked.Add(piece);
                continue;
            }

            LinkTarget? mark = link is null ? plain ??= LinkTarget.To(part, item, null, number) : LinkTarget.To(part, item, link, number);
            marked.Add(piece with { Style = piece.Style.WithTarget(mark) });
        }

        return marked;
    }

    /// <summary>Nothing to click. It only says that another component begins there.</summary>
    private sealed class Beginning : ClickSpot
    {
        public static readonly Beginning Here = new();
    }
}

/// <summary>Something in a picture that is no part and has no focus, but does something after a click.</summary>
internal abstract class ClickSpot : IKeyTaker
{
    public bool HasFocus { get => false; set { } }

    public bool TakeKey(ConsoleKeyInfo key) => false;
}

/// <summary>A component that does something when it is clicked, or has a menu or a hint.</summary>
internal sealed class ComponentSpot : ClickSpot
{
    /// <summary>What a click does, or null.</summary>
    public Func<Task>? Run { get; set; }

    /// <summary>Opens the menu at this place of a window. False when nothing stands in it. Null when there is none.</summary>
    public Func<UiScreen, (int Column, int Row)?, bool>? Menu { get; set; }

    /// <summary>What stands beside the pointer that rests on it, or null.</summary>
    public StyledLine? Hint { get; set; }

    /// <summary>The one around it in the last picture. It gets what means nothing here.</summary>
    public ComponentSpot? Outer { get; set; }

    /// <summary>This one, or the nearest one around it, that has what is asked for.</summary>
    public ComponentSpot? With(Func<ComponentSpot, bool> has)
    {
        ComponentSpot? spot = this;
        while (spot is not null && !has(spot)) spot = spot.Outer;
        return spot;
    }
}

/// <summary>The name of a key in a picture. A click on it presses the key.</summary>
/// <param name="key">The key.</param>
/// <param name="question">The question that names its keys, or null for a window.</param>
internal sealed class KeyMark(ConsoleKeyInfo key, IQuestion? question) : ClickSpot
{
    public ConsoleKeyInfo Key => key;

    public IQuestion? Question => question;
}
