using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A row of tabs, with or without content below it. When the window is too narrow, the tabs around the open
/// one are shown.
/// <code>
/// new TabBar()
///     .Add("Servers", serverTable)
///     .Add("Load", loadChart)
///     .Select(1)
///     .Print();
/// </code>
/// </summary>
public sealed partial class TabBar : UiBlock<TabBar>, IKeyTaker
{
    private readonly List<(string Name, UiComponent? Content)> _tabs = [];
    private int _selected;
    private TabBarStyle _style = TabBarStyles.Line;
    private UiStyle? _tabStyle, _selectedStyle, _lineStyle;

    /// <summary>Tabs with these names.</summary>
    public TabBar(params string[] names) => Tabs(names);

    /// <summary>The position of the open tab, from 0.</summary>
    public int SelectedIndex => _selected;

    /// <summary>The name of the open tab.</summary>
    public string SelectedTab => _tabs.Count > 0 ? _tabs[_selected].Name : string.Empty;

    /// <summary>Adds tabs without content.</summary>
    public TabBar Tabs(params IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        foreach (string name in names) _tabs.Add((name ?? string.Empty, null));
        return this;
    }

    /// <summary>Adds a tab. Its content is shown below the bar while the tab is open.</summary>
    public TabBar Add(string name, UiComponent content)
    {
        _tabs.Add((name ?? string.Empty, content));
        return this;
    }

    /// <summary>Opens the tab at this position, from 0.</summary>
    public TabBar Select(int index)
    {
        _selected = Math.Clamp(index, 0, Math.Max(0, _tabs.Count - 1));
        return this;
    }

    /// <summary>Opens the tab with this name.</summary>
    public TabBar Select(string name) => Select(Math.Max(0, _tabs.FindIndex(tab => tab.Name == name)));

    /// <summary>Applies a look from <see cref="TabBarStyles"/>.</summary>
    public TabBar Style(TabBarStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the style of the tabs that are not open.</summary>
    public TabBar TabStyle(UiStyle style)
    {
        _tabStyle = style;
        return this;
    }

    /// <summary>Sets the style of the open tab.</summary>
    public TabBar SelectedStyle(UiStyle style)
    {
        _selectedStyle = style;
        return this;
    }

    /// <summary>Sets the style of the line.</summary>
    public TabBar LineStyle(UiStyle style)
    {
        _lineStyle = style;
        return this;
    }

    /// <summary>Arrow keys, Home, End and the number keys open a tab. Returns false for a key that means nothing here.</summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        int? to = key.Key switch
        {
            ConsoleKey.LeftArrow => _selected - 1,
            ConsoleKey.RightArrow => _selected + 1,
            ConsoleKey.Home => 0,
            ConsoleKey.End => _tabs.Count - 1,
            _ when key.KeyChar is >= '1' and <= '9' && key.KeyChar - '1' < _tabs.Count => key.KeyChar - '1',
            _ => null,
        };
        if (to is null) return false;
        Select(to.Value);
        return true;
    }

    private protected override bool IsAscii => _style.Ascii;

    // The content of the open tab gets the height of the window or the area.
    internal override bool WantsHeight => _tabs.Count > 0 && _tabs[_selected].Content is { WantsHeight: true };

    private protected override List<Row> Layout(int width, UiTheme theme) => Picture(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => Picture(width, height, theme);

    private bool _hasFocus;

    bool IKeyTaker.HasFocus
    {
        get => _hasFocus;
        set => _hasFocus = value;
    }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => key.Modifiers == 0 && _tabs.Count > 1 && HandleKey(key);

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => _tabs.Count > 1 ? [("←→", "tab")] : [];

    private List<Row> Picture(int width, int height, UiTheme theme)
    {
        if (_tabs.Count == 0) return [];
        bool folder = _style.Shape == TabShape.Folder;
        // Among other parts of a window it is quiet until the keys go to it.
        UiColor color = UiScreen.ShowsFocus && !_hasFocus ? theme.MutedStyle.Foreground : _style.Tone.Color(theme);
        UiStyle line = _lineStyle ?? (_style.LineTone == Tone.Muted ? theme.BorderStyle : _style.LineTone.Style(theme));
        UiStyle normal = _tabStyle ?? theme.MutedStyle;
        UiStyle open = _selectedStyle ?? (_style.Shape == TabShape.Filled ? RowKit.Filled(color).Bold() : UiStyle.Plain.Color(color).Bold());

        // Every tab as text; then as many neighbours of the open tab as fit.
        string[] names = [.. _tabs.Select((tab, i) => i == _selected ? _style.Before + tab.Name + _style.After : _style.OtherBefore + tab.Name + _style.OtherAfter)];
        int gap = CharacterWidth.Width(_style.Separator);
        int Size(int i) => CharacterWidth.Width(names[i]) + 2;
        int first = _selected, last = _selected, used = Size(_selected);
        int free = width - (_tabs.Count > 1 ? 4 : 0);
        while (true)
        {
            int margin = first == 0 && last == _tabs.Count - 2 || last == _tabs.Count - 1 && first == 1 ? width : free;
            if (last + 1 < _tabs.Count && used + gap + Size(last + 1) <= margin) used += gap + Size(++last);
            else if (first > 0 && used + gap + Size(first - 1) <= margin) used += gap + Size(--first);
            else break;
        }

        var bar = new Row();
        if (first > 0) bar.Put("‹ ", theme.MutedStyle);
        int start = 0, end = 0;
        for (int i = first; i <= last; i++)
        {
            if (i > first) bar.Put(_style.Separator, line);
            string name = " " + RowKit.Shorten(names[i], Math.Max(1, width - 2)) + " ";
            if (i == _selected) start = bar.Columns();
            if (i == _selected && _style.Gradient && _selectedStyle is null) bar.Put(RowKit.Paint(name, theme.Gradient, open));
            else bar.Put(name, i == _selected ? open : normal);
            if (i == _selected) end = bar.Columns();
        }

        if (last < _tabs.Count - 1) bar.Put(" ›", theme.MutedStyle);

        List<Row> rows = [bar];
        UiComponent? content = _tabs[_selected].Content;
        int rule = _style.Full || content is not null ? width : Math.Min(width, bar.Columns());
        if (folder)
        {
            // The open tab is a card that stands on the line.
            Row middle = new Row().Put(bar.Take(0, start)).Put("│", line).Put(bar.Take(start, end)).Put("│", line).Put(bar.Take(end, int.MaxValue));
            rule = Math.Min(width, Math.Max(rule, middle.Columns()));
            rows =
            [
                new Row().Put(RowKit.Space(start) + "╭" + RowKit.Repeat('─', end - start) + "╮", line), middle,
                new Row().Put(RowKit.Repeat('─', start) + "╯" + RowKit.Space(end - start) + "╰" + RowKit.Repeat('─', rule - end - 2), line),
            ];
        }
        else if (_style.Under != '\0')
        {
            var under = new Row().Put(RowKit.Repeat(_style.Under, start), line);
            string mark = RowKit.Repeat(_style.UnderSelected == '\0' ? _style.Under : _style.UnderSelected, end - start);
            if (_style.UnderSelected == '\0') under.Put(mark, line);
            else if (_style.Gradient) under.Put(RowKit.Paint(mark, theme.Gradient));
            else under.Put(mark, UiStyle.Plain.Color((_selectedStyle ?? open).Foreground is { Kind: not ColorKind.None } c && _style.Shape != TabShape.Filled ? c : color));
            rows.Add(under.Put(RowKit.Repeat(_style.Under, rule - end), line));
        }

        if (content is not null)
        {
            if (!folder && _style.Under == '\0') rows.Add([]);
            rows.AddRange(height > 0 ? content.Fill(width, Math.Max(1, height - rows.Count)) : content.RowsFor(width));
        }

        return rows;
    }

    /// <summary>Draws the tabs into the buffer at (x, y) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, buffer.Height - y);
}

/// <summary>The form of the open tab.</summary>
public enum TabShape
{
    /// <summary>Colored text.</summary>
    Text,

    /// <summary>Text on a filled background.</summary>
    Filled,

    /// <summary>A card that stands on the line, like in a folder.</summary>
    Folder,
}

/// <summary>The look of a <see cref="TabBar"/>.</summary>
public sealed record TabBarStyle
{
    /// <summary>The form of the open tab.</summary>
    public TabShape Shape { get; init; }

    /// <summary>What stands between two tabs.</summary>
    public string Separator { get; init; } = " ";

    /// <summary>What stands in front of the name of the open tab.</summary>
    public string Before { get; init; } = string.Empty;

    /// <summary>What stands behind the name of the open tab.</summary>
    public string After { get; init; } = string.Empty;

    /// <summary>What stands in front of the other names.</summary>
    public string OtherBefore { get; init; } = string.Empty;

    /// <summary>What stands behind the other names.</summary>
    public string OtherAfter { get; init; } = string.Empty;

    /// <summary>The line below the tabs, or '\0' for none.</summary>
    public char Under { get; init; } = '─';

    /// <summary>The line below the open tab, or '\0' for the same as everywhere.</summary>
    public char UnderSelected { get; init; }

    /// <summary>The line goes over the whole width.</summary>
    public bool Full { get; init; } = true;

    /// <summary>The color of the open tab.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The color of the line. Muted means the line color of the theme.</summary>
    public Tone LineTone { get; init; } = Tone.Muted;

    /// <summary>The open tab has the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Built-in looks for a <see cref="TabBar"/>.</summary>
public static class TabBarStyles
{
    /// <summary>The default: a thick line below the open tab, a thin one below the others.</summary>
    public static TabBarStyle Line { get; } = new() { UnderSelected = '━' };

    /// <summary>The open tab and its line have the gradient of the theme.</summary>
    public static TabBarStyle Gradient { get; } = new() { UnderSelected = '▔', Under = '▔', Gradient = true };

    /// <summary>The open tab is a card that stands on the line.</summary>
    public static TabBarStyle Folder { get; } = new() { Shape = TabShape.Folder };

    /// <summary>The open tab is filled, without a line.</summary>
    public static TabBarStyle Pills { get; } = new() { Shape = TabShape.Filled, Under = '\0' };

    /// <summary>A filled open tab that stands on a line of its color.</summary>
    public static TabBarStyle Block { get; } = new() { Shape = TabShape.Filled, Under = '▀', Separator = "", LineTone = Tone.Accent };

    /// <summary>Tabs with thin lines between them.</summary>
    public static TabBarStyle Divided { get; } = new() { Separator = "│", Shape = TabShape.Filled };

    /// <summary>A full circle for the open tab, empty ones for the others.</summary>
    public static TabBarStyle Dots { get; } = new() { Before = "● ", OtherBefore = "○ ", Under = '\0' };

    /// <summary>Angle marks around the open tab.</summary>
    public static TabBarStyle Marked { get; } = new() { Before = "< ", After = " >" };

    /// <summary>An arrow in front of the open tab.</summary>
    public static TabBarStyle Arrow { get; } = new() { Before = "► ", Separator = " · " };

    /// <summary>Brackets around the open tab, no line.</summary>
    public static TabBarStyle Brackets { get; } = new() { Before = "[ ", After = " ]", Under = '\0' };

    /// <summary>A double line, green for the open tab.</summary>
    public static TabBarStyle Double { get; } = new() { Under = '─', UnderSelected = '═', Tone = Tone.Success };

    /// <summary>ASCII characters only.</summary>
    public static TabBarStyle Ascii { get; } = new() { Before = "[", After = "]", Separator = "|", Under = '-', UnderSelected = '=', Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<TabBarStyle> All { get; } =
    [
        Line, Gradient, Folder, Pills, Block, Divided, Dots, Marked, Arrow, Brackets, Double, Ascii,
    ];
}
