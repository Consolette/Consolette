namespace Consolette;

/// <summary>
/// A list with points, numbers, letters or marks, also with lists in lists:
/// <code>
/// UI.List("Milk", "Bread");
/// new BulletList().Add("Fruit", f => f.Add("Apple").Add("Pear")).Add("Tea").Style(BulletListStyles.Numbers).Print();
/// BulletList.From(tasks, t => t.Name, done: t => t.IsDone).Print();
/// </code>
/// </summary>
public sealed partial class BulletList : UiBlock<BulletList>
{
    private sealed record Item(UiComponent Content, object? Value, BulletList? Inside, bool? Done, Tone Tone);

    /// <summary>Less room than this makes a text a tower of letters, so the levels move together.</summary>
    private const int LeastRoom = 8;

    private const int DeepestLevel = 100;

    private readonly List<Item> _items = [];
    private BulletListStyle? _style;
    private Func<int, string>? _mark;
    private int _start = 1, _gap;
    private bool _checks, _levels; // made from a list whose items can say whether they are done, or have others below them

    /// <summary>A list with these items: texts or any other components.</summary>
    public BulletList(params IEnumerable<UiComponent> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (UiComponent item in items) Add(item);
    }

    /// <summary>
    /// One item for every item of a list: <c>BulletList.From(folders, f => f.Name, f => f.Folders)</c>. The text can be a component
    /// or any value. With <paramref name="done"/> every item gets a mark that says if it is done. An item that is below itself begins with "↺".
    /// </summary>
    public static BulletList From<T>(IEnumerable<T> items, Func<T, object?>? text = null, Func<T, IEnumerable<T>?>? children = null, Func<T, bool>? done = null, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        // The way to the item. An item that is below itself would never end.
        var way = new HashSet<object>(typeof(T).IsValueType || typeof(T) == typeof(string) ? EqualityComparer<object>.Default : ReferenceEqualityComparer.Instance);
        BulletList all = Of(items);
        (all._checks, all._levels) = (done is not null, children is not null);
        return all;

        BulletList Of(IEnumerable<T> some)
        {
            var list = new BulletList();
            foreach (T item in some)
            {
                BulletList? inside = null;
                object? value = text is null ? item : text(item);
                UiComponent content = Shown(value);
                if (children is not null && item is not null)
                {
                    if (way.Count >= DeepestLevel || !way.Add(item))
                    {
                        list.Add(content.AsText is { } line ? UI.Line().Muted("↺ ").Append(line) : content);
                        continue;
                    }

                    if (children(item) is { } more) inside = Of(more);
                    way.Remove(item);
                }

                list._items.Add(new Item(content, value, inside, done?.Invoke(item), tone?.Invoke(item) ?? Tone.Default));
            }

            return list;
        }

        static UiComponent Shown(object? value) => value as UiComponent ?? (value is null ? null : UI.Values.Of(value)?.Look(value)) ?? RowKit.Text(value);
    }

    /// <summary>One item with a text for every item of a list: <c>BulletList.From(files, f => $"{f.Name} {f.Length:bytes}")</c>.</summary>
    public static BulletList From<T>(IEnumerable<T> items, Func<T, StyledLine?> text, Func<T, IEnumerable<T>?>? children = null, Func<T, bool>? done = null, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        return From(items, (Func<T, object?>)(item => text(item)?.AsValue), children, done, tone);
    }

    /// <summary>Adds an item: a text or any component. With <paramref name="done"/> it gets a mark that says if it is done.</summary>
    public BulletList Add(UiComponent content, bool? done = null, Tone tone = Tone.Default)
    {
        ArgumentNullException.ThrowIfNull(content);
        _items.Add(new Item(content, content, null, done, tone));
        return this;
    }

    /// <summary>Adds an item with a list below it: <c>.Add("Fruit", f => f.Add("Apple").Add("Pear"))</c>. The list can have a look of its own.</summary>
    public BulletList Add(UiComponent content, Action<BulletList> inside, bool? done = null, Tone tone = Tone.Default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(inside);
        var list = new BulletList();
        inside(list);
        _items.Add(new Item(content, content, list, done, tone));
        return this;
    }

    /// <summary>Applies a preset from <see cref="BulletListStyles"/>, also for the lists in this one that have no look of their own.</summary>
    public BulletList Style(BulletListStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>
    /// Your own marks, one for every level: <c>.Marks("1.", "a)", "•")</c>. A mark with 1, a, A, i or I counts: 1. 2. 3. or a) b) c).
    /// "1.1" has the numbers of all levels.
    /// </summary>
    public BulletList Marks(params string[] marks)
    {
        ArgumentNullException.ThrowIfNull(marks);
        return Style((_style ?? BulletListStyles.Points) with { Marks = [.. marks.Select(RowKit.OneRow)] });
    }

    /// <summary>Your own mark for every item of this list, made from its number: <c>.Mark(n => $"Day {n}:")</c>.</summary>
    public BulletList Mark(Func<int, StyledLine> mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        _mark = number => mark(number).Plain();
        return this;
    }

    /// <summary>The number of the first item, when the list goes on after something else.</summary>
    public BulletList Start(int number)
    {
        _start = number;
        return this;
    }

    /// <summary>Empty rows between the items.</summary>
    public BulletList Gap(int rows = 1)
    {
        _gap = Math.Max(0, rows);
        return this;
    }

    private protected override bool IsAscii => _style?.Ascii ?? false;

    private protected override List<Row> Layout(int width, UiTheme theme) =>
        _items.Count == 0 ? RowKit.NoData(theme) : Rows(width, 0, string.Empty, BulletListStyles.Points, theme);

    /// <param name="above">The look of the list around this one.</param>
    private List<Row> Rows(int width, int level, string path, BulletListStyle above, UiTheme theme)
    {
        BulletListStyle style = UI.Plain ? Spoken(_style ?? above) : _style ?? above;
        // The marks stand below each other: numbers on the right side, " 9." above "10.".
        bool counts = _mark is null && BulletMark.Counts(style.MarkOf(level));
        var marks = new Row[_items.Count];
        int widest = 0;
        for (int i = 0; i < marks.Length; i++) widest = Math.Max(widest, (marks[i] = MarkOf(i, level, path, style, theme)).Columns());

        int lead = widest == 0 ? 0 : widest + 1;
        if (width - lead < Math.Min(LeastRoom, width - 1)) lead = level > 0 || width <= lead ? 0 : lead;
        var rows = new List<Row>();
        for (int i = 0; i < _items.Count; i++)
        {
            Item item = _items[i];
            bool last = i == _items.Count - 1;
            List<Row> own = TextOf(item, Math.Max(1, width - lead), CheckBefore(item, level, style, theme), theme);
            int texts = own.Count;
            if (item.Inside is { _items.Count: > 0 } inside)
                own.AddRange(inside.Rows(Math.Max(1, width - lead), level + 1, $"{path}{_start + i}.", style, theme));
            if (!last)
            {
                for (int gap = 0; gap < _gap; gap++) own.Add([]);
            }

            Row below = lead == 0 ? [] : style.Lines && !last ? RowKit.Of("│", theme.BorderStyle).Pad(lead) : RowKit.Of(RowKit.Space(lead), default);
            Row first = lead == 0 ? [] : counts ? RowKit.Of(RowKit.Space(widest - marks[i].Columns()), default).Put(marks[i]).Pad(lead) : marks[i].Pad(lead);
            for (int y = 0; y < own.Count; y++) rows.Add(own[y].Count == 0 && !style.Lines && y >= texts ? own[y] : new Row(y == 0 ? first : below).Put(own[y]));
        }

        return rows;
    }

    /// <summary>The text of an item, behind its check mark when it has one here. The text of a finished item is quiet, so that the open ones are seen first.</summary>
    private static List<Row> TextOf(Item item, int width, Row check, UiTheme theme)
    {
        int lead = check.Columns();
        if (width - lead < Math.Min(LeastRoom, width - 1)) lead = 0;
        List<Row> rows = item.Content is not StyledLine text ? item.Content.RowsFor(width - lead)
            : text.Layout(width - lead, item.Done == true ? theme.MutedStyle : item.Tone == Tone.Default ? theme.TextStyle : item.Tone.Style(theme).Bold(false));
        if (rows.Count == 0) rows = [[]];
        if (lead == 0) return rows;
        return [.. rows.Select((row, i) => new Row(i == 0 ? check : RowKit.Of(RowKit.Space(lead), default)).Put(row))];
    }

    private static UiStyle CheckColor(Item item, UiTheme theme) =>
        item.Done == true ? theme.SuccessStyle : item.Tone != Tone.Default ? item.Tone.Style(theme).Bold(false) : theme.MutedStyle;

    /// <summary>True when the check mark stands in the place of the sign. A number, a line and a short sign stay in front of a check mark.</summary>
    private bool TakesPlace(int level, BulletListStyle style) =>
        style.ChecksAll || !(style.Lines || _mark is not null || BulletMark.Counts(style.MarkOf(level)) || CharacterWidth.Width(style.Checks.Open) > CharacterWidth.Width(style.MarkOf(level)));

    private Row CheckBefore(Item item, int level, BulletListStyle style, UiTheme theme) =>
        item.Done is not { } done || TakesPlace(level, style) ? [] : RowKit.Of((done ? style.Checks.Done : style.Checks.Open) + " ", CheckColor(item, theme));

    private Row MarkOf(int index, int level, string path, BulletListStyle style, UiTheme theme)
    {
        Item item = _items[index];
        if ((item.Done is not null || style.ChecksAll) && TakesPlace(level, style)) return RowKit.Of(item.Done == true ? style.Checks.Done : style.Checks.Open, CheckColor(item, theme));
        UiStyle color = item.Tone != Tone.Default ? item.Tone.Style(theme).Bold(false) : style.Lines ? theme.BorderStyle : level switch
        {
            0 => theme.AccentStyle.Bold(false),
            1 => UiStyle.Plain.Color(theme.Secondary),
            _ => theme.MutedStyle,
        };
        string text = _mark is not null ? _mark(_start + index) : style.Lines ? index == _items.Count - 1 ? "╰" : "├" : BulletMark.Text(style.MarkOf(level), _start + index, path);
        return RowKit.Of(RowKit.Clean(text), color);
    }
}
