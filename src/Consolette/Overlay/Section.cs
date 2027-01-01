namespace Consolette;

/// <summary>
/// A title that opens and closes its content: <c>new Section("Details", table).Open()</c>. A still picture shows it as it is; in a
/// full screen the user opens it with Enter. Several of them that belong together are an <see cref="Accordion"/>.
/// </summary>
public sealed partial class Section : UiBlock<Section>, IKeyTaker
{
    private readonly UiComponent[] _content;
    private readonly StyledLine _name;
    private readonly Folds _folds;
    private StyledLine? _note;
    private Action<bool>? _changed;

    /// <summary>Creates a closed section. Content that is shown below each other can be given in one go.</summary>
    public Section(StyledLine title, params IEnumerable<UiComponent> content)
    {
        _name = title?.InOneRow() ?? throw new ArgumentNullException(nameof(title));
        ArgumentNullException.ThrowIfNull(content);
        _content = [.. content];
        _folds = new Folds([this]);
    }

    /// <summary>True when the content is shown.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Shows the content, or hides it with <c>Open(false)</c>.</summary>
    public Section Open(bool open = true)
    {
        if (IsOpen == open) return this;
        IsOpen = open;
        _changed?.Invoke(open);
        return this;
    }

    /// <summary>Opens a closed section and closes an open one.</summary>
    public Section Toggle() => Open(!IsOpen);

    /// <summary>Adds a quiet text behind the title, for example what is inside: "12 rows".</summary>
    public Section Note(StyledLine text)
    {
        _note = text;
        return this;
    }

    /// <summary>Calls the program when the section opens (true) or closes (false).</summary>
    public Section OnToggle(Action<bool> changed)
    {
        _changed = changed;
        return this;
    }

    /// <summary>Applies a preset from <see cref="SectionStyles"/>.</summary>
    public Section Style(SectionStyle style)
    {
        _folds.Style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>
    /// Gives a key of your own main loop to the section: Enter and the space bar open and close, the arrows left and right too. Returns false
    /// when the key means nothing here. <c>UI.FullScreen(() => section)</c> does it by itself.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key) => _folds.Take(key);

    bool IKeyTaker.HasFocus { get => _folds.HasFocus; set => _folds.HasFocus = value; }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => _folds.Take(key);

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => _folds.Keys;

    bool IKeyTaker.TakeClick(UiClick click) => _folds.Click(click.Item);

    private protected override bool IsAscii => _folds.Style.Ascii;

    internal override IEnumerable<UiComponent> Nested => _content;

    internal override bool WantsHeight => _folds.HasFocus;

    private protected override List<Row> Layout(int width, UiTheme theme) => _folds.Draw(width, 0, theme, this);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => _folds.Draw(width, height, theme, this);

    internal Row NameRow(UiTheme theme, UiStyle style) => _name.Row(theme, style);

    internal Row NoteRow(UiTheme theme) => _note?.Row(theme, theme.MutedStyle) ?? [];

    internal List<Row> ContentRows(int width) => [.. _content.SelectMany(part => part.RowsFor(width))];
}

/// <summary>
/// Sections that belong together: <c>new Accordion().Add("Network", table).Add("Disk", chart).OnlyOne()</c>. In a full screen the arrows go
/// from title to title and Enter opens and closes.
/// </summary>
public sealed partial class Accordion : UiBlock<Accordion>, IKeyTaker
{
    private readonly List<Section> _sections = [];
    private readonly Folds _folds;

    /// <summary>Creates the group.</summary>
    public Accordion(params IEnumerable<Section> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        _sections.AddRange(sections);
        _folds = new Folds(_sections);
    }

    /// <summary>The sections, for example to open one: <c>accordion.Sections[0].Open()</c>.</summary>
    public IReadOnlyList<Section> Sections => _sections;

    /// <summary>Adds a section.</summary>
    public Accordion Add(StyledLine title, UiComponent content, bool open = false) => Add(new Section(title, content).Open(open));

    /// <summary>Adds a section with its own settings.</summary>
    public Accordion Add(Section section)
    {
        _sections.Add(section ?? throw new ArgumentNullException(nameof(section)));
        return this;
    }

    /// <summary>When the user opens a section, the others close.</summary>
    public Accordion OnlyOne(bool one = true)
    {
        _folds.OnlyOne = one;
        return this;
    }

    /// <summary>Opens all sections, or closes them with <c>OpenAll(false)</c>.</summary>
    public Accordion OpenAll(bool open = true)
    {
        foreach (Section section in _sections) section.Open(open);
        return this;
    }

    /// <summary>Applies a preset from <see cref="SectionStyles"/>.</summary>
    public Accordion Style(SectionStyle style)
    {
        _folds.Style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The number of the section that the user is on.</summary>
    public int Current => _folds.At;

    /// <summary>
    /// Gives a key of your own main loop to the sections: the arrows move, Enter opens and closes. Returns false when the key means nothing
    /// here. <c>UI.FullScreen(() => accordion)</c> does it by itself.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key) => _folds.Take(key);

    bool IKeyTaker.HasFocus { get => _folds.HasFocus; set => _folds.HasFocus = value; }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => _folds.Take(key);

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => _folds.Keys;

    bool IKeyTaker.TakeClick(UiClick click) => _folds.Click(click.Item);

    private protected override bool IsAscii => _folds.Style.Ascii;

    internal override IEnumerable<UiComponent> Nested => _sections;

    internal override bool WantsHeight => _folds.HasFocus;

    private protected override List<Row> Layout(int width, UiTheme theme) => _folds.Draw(width, 0, theme, this);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => _folds.Draw(width, height, theme, this);
}

/// <summary>Draws one or more sections and moves through them. The keys and the scrolling are here only once.</summary>
internal sealed partial class Folds(IReadOnlyList<Section> sections)
{
    private int _at, _top, _hidden, _page = 10;
    private bool _follow = true;

    public SectionStyle Style { get; set; } = SectionStyles.Arrow;

    public bool HasFocus { get; set; }

    public bool OnlyOne { get; set; }

    public int At => Math.Clamp(_at, 0, Math.Max(0, sections.Count - 1));

    // ------------------------------------------------------------------ keys

    public bool Take(ConsoleKeyInfo key)
    {
        if (sections.Count == 0) return false;
        Section here = sections[At];
        switch (key.Key)
        {
            case ConsoleKey.Enter or ConsoleKey.Spacebar: return Set(!here.IsOpen);
            case ConsoleKey.RightArrow: return !here.IsOpen && Set(true);
            case ConsoleKey.LeftArrow: return here.IsOpen && Set(false);
            case ConsoleKey.UpArrow: return Go(At - 1) || Scroll(-1);
            case ConsoleKey.DownArrow: return Go(At + 1) || Scroll(1);
            case ConsoleKey.Home: return Go(0) || Scroll(-_hidden);
            case ConsoleKey.End: return Go(sections.Count - 1) || Scroll(_hidden);
            case ConsoleKey.PageUp: return Scroll(-_page);
            case ConsoleKey.PageDown: return Scroll(_page);
            default: return false;
        }
    }

    /// <summary>A click on a title opens or closes its section.</summary>
    public bool Click(int item)
    {
        if (item < 0 || item >= sections.Count) return false;
        _at = item;
        return Set(!sections[item].IsOpen);
    }

    private bool Set(bool open)
    {
        if (open && OnlyOne)
        {
            foreach (Section other in sections) other.Open(other == sections[At]);
        }

        sections[At].Open(open);
        _follow = true;
        return true;
    }

    private bool Go(int to)
    {
        to = Math.Clamp(to, 0, sections.Count - 1);
        if (to == At) return false;
        (_at, _follow) = (to, true);
        return true;
    }

    private bool Scroll(int rows)
    {
        int before = _top;
        _top = Math.Clamp(_top + rows, 0, _hidden);
        _follow = false;
        return _top != before;
    }

    // ------------------------------------------------------------------ the picture

    public List<Row> Draw(int width, int height, UiTheme theme, IKeyTaker owner)
    {
        bool clicks = UiScreen.TakesClicks(owner);
        var rows = new List<Row>();
        var titles = new List<int>(); // the row of every title
        SectionShape shape = Style.Shape;
        if (width < 12 && shape is SectionShape.Card or SectionShape.Band or SectionShape.Line) shape = SectionShape.Plain;
        for (int i = 0; i < sections.Count; i++)
        {
            Add(rows, titles, i, shape, width, theme);
            if (clicks) rows[titles[i]] = ClickMap.Mark(rows[titles[i]], owner, i);
        }

        if (shape == SectionShape.Card && sections.Count > 0) rows.Add(Edge('╰', '╯', width, theme));
        return Fit(rows, titles, height, theme);
    }

    private void Add(List<Row> rows, List<int> titles, int number, SectionShape shape, int width, UiTheme theme)
    {
        Section section = sections[number];
        bool here = HasFocus && number == At, open = section.IsOpen;
        UiStyle main = Style.Tone.Style(theme).Bold(false);
        string sign = open ? Style.Opened : Style.Closed;
        int indent = width < 6 ? 0 : CharacterWidth.Width(sign) + 1;
        Row name = section.NameRow(theme, here ? main.Bold() : theme.TextStyle.Bold()), note = section.NoteRow(theme);
        if (shape == SectionShape.Card) rows.Add(number == 0 ? Edge('╭', '╮', width, theme) : Edge('├', '┤', width, theme));
        titles.Add(rows.Count);

        Row title = RowKit.Of(indent > 0 ? sign + " " : string.Empty, main.Bold()).Put(name);
        if (note.Count > 0) title.Put("  ", default).Put(note);
        switch (shape)
        {
            case SectionShape.Band:
                Row band = RowKit.Of(" ", default).Put(name);
                if (note.Count > 0) band.Put("  ", default).Put(note);
                band = band.Cut(width - indent - 1).Pad(width - indent - 1).Put(" " + sign + " ", main.Bold());
                rows.Add(here ? band.Cut(width).OnSelection(theme) : band.Cut(width).On(theme.Surface));
                break;
            case SectionShape.Card:
                rows.Add(Inside(here ? title.Cut(width - 4).Pad(width - 4).OnSelection(theme) : title, width, theme));
                break;
            default:
                title = title.Cut(width);
                if (here) title = title.Columns() < width ? title.Put(" ", default).OnSelection(theme) : title.OnSelection(theme);
                if (shape == SectionShape.Line && title.Columns() + 3 <= width)
                {
                    if (!here) title.Put(" ", default);
                    title.Put(RowKit.Repeat('─', width - title.Columns()), here ? main : theme.BorderStyle);
                }

                rows.Add(title);
                break;
        }

        if (!open) return;
        int around = shape == SectionShape.Card ? 4 + indent : shape == SectionShape.Band && indent > 0 ? 2 : indent;
        List<Row> content = section.ContentRows(Math.Max(1, width - around));
        if (shape == SectionShape.Rail && indent > 0)
        {
            string line = "│" + RowKit.Space(indent - 1);
            rows.AddRange(content.Select(row => RowKit.Of(line, here ? main : theme.BorderStyle).Put(row)));
        }
        else
        {
            string space = RowKit.Space(shape == SectionShape.Card ? indent : shape == SectionShape.Band && indent > 0 ? 1 : indent);
            rows.AddRange(content.Select(row => shape == SectionShape.Card ? Inside(RowKit.Of(space, default).Put(row), width, theme) : RowKit.Of(space, default).Put(row)));
        }

        if (shape != SectionShape.Card && number < sections.Count - 1) rows.Add([]); // the next title belongs to something else
    }

    private static Row Edge(char left, char right, int width, UiTheme theme) => RowKit.Of(left + RowKit.Repeat('─', width - 2) + right, theme.BorderStyle);

    private static Row Inside(Row row, int width, UiTheme theme) =>
        RowKit.Of("│ ", theme.BorderStyle).Put(row.Cut(width - 4).Pad(width - 4)).Put(" │", theme.BorderStyle);

    /// <summary>
    /// In a window that is too low the title that the user is on is always there, with as much of its content as possible. The first and the
    /// last row say how much is hidden, so nothing jumps while the user scrolls.
    /// </summary>
    private List<Row> Fit(List<Row> rows, List<int> titles, int height, UiTheme theme)
    {
        (_hidden, _page) = (0, Math.Max(1, height - 2));
        if (height <= 0 || rows.Count <= height || !HasFocus) return rows;
        _hidden = rows.Count - height;
        bool marks = height >= 4;
        if (_follow)
        {
            int title = titles[At], end = At + 1 < titles.Count ? titles[At + 1] : rows.Count;
            _top = Math.Max(_top, end - height + (marks && end < rows.Count ? 1 : 0));
            _top = Math.Min(_top, Math.Max(0, title - 1));
            if (!marks) _top = Math.Max(_top, title - height + 1);
        }

        _top = Math.Clamp(_top, 0, _hidden);
        List<Row> shown = rows.GetRange(_top, height);
        if (marks && _top > 0) shown[0] = More("↑", _top + 1, theme);
        if (marks && _top < _hidden) shown[^1] = More("↓", _hidden - _top + 1, theme);
        return shown;
    }

    private static Row More(string arrow, int rows, UiTheme theme) =>
        RowKit.Of("  " + (rows == 1 ? Said($"{arrow} 1 more row") : Said($"{arrow} {rows} more rows")), theme.MutedStyle);
}
