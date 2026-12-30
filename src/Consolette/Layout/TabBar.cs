using System.Runtime.CompilerServices;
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
    [OverloadResolutionPriority(1)]
    public TabBar(params StyledLine[] names) => Tabs(names);

    /// <summary>Tabs with the names of a list.</summary>
    public TabBar(IEnumerable<string> names) => Tabs(names);

    /// <summary>The position of the open tab, from 0.</summary>
    public int SelectedIndex => _selected;

    /// <summary>The name of the open tab.</summary>
    public string SelectedTab => _tabs.Count > 0 ? _tabs[_selected].Name : string.Empty;

    /// <summary>Adds tabs without content.</summary>
    [OverloadResolutionPriority(1)]
    public TabBar Tabs(params StyledLine[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        foreach (StyledLine name in names) _tabs.Add((NameOf(name), null));
        return this;
    }

    // The program finds its own name again, also one with the codes of another program in it.
    private static string NameOf(StyledLine? name) => name is { IsPlain: true } ? name.Source : name.Plain();

    /// <summary>Adds a tab without content for every name of a list.</summary>
    public TabBar Tabs(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return Tabs([.. names]);
    }

    /// <summary>Adds a tab. Its content is shown below the bar while the tab is open.</summary>
    public TabBar Add(StyledLine name, UiComponent content)
    {
        _tabs.Add((NameOf(name), content));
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
            _ when key.KeyChar is >= '1' and <= '9' && key.KeyChar - '1' < _tabs.Count && !UiScreen.IsPasted(key) => key.KeyChar - '1',
            _ => null,
        };
        if (to is null) return false;
        Select(to.Value);
        return true;
    }

    private protected override bool IsAscii => _style.Ascii;

    // The content of the open tab gets the height of the window or the area.
    internal override IEnumerable<UiComponent> Nested => _tabs.Select(tab => tab.Content).OfType<UiComponent>();

    internal override bool WantsHeight => _tabs.Count > 0 && _tabs[_selected].Content is { WantsHeight: true };

    internal override bool CanGrow => _tabs.Count > 0 && _tabs[_selected].Content is { CanGrow: true };

    private protected override List<Row> Layout(int width, UiTheme theme) => Picture(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => Picture(width, height, theme);

    private bool _hasFocus;

    bool IKeyTaker.HasFocus
    {
        get => _hasFocus;
        set => _hasFocus = value;
    }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => key.Modifiers == 0 && _tabs.Count > 1 && HandleKey(key);

    bool IKeyTaker.TakeClick(UiClick click)
    {
        if (click.Item < 0 || click.Item >= _tabs.Count || click.Item == _selected) return false;
        Select(click.Item);
        return true;
    }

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
        string[] names = [.. _tabs.Select((tab, i) => i == _selected ? _style.Before + RowKit.OneRow(tab.Name) + _style.After : _style.OtherBefore + RowKit.OneRow(tab.Name) + _style.OtherAfter)];
        int gap = CharacterWidth.Width(_style.Separator);
        int sides = folder ? 2 : 0; // the open tab of a folder has a line on each side
        int Size(int i) => CharacterWidth.Width(names[i]) + 2 + (i == _selected ? sides : 0);
        int first = _selected, last = _selected, used = Size(_selected);
        int free = width - (_tabs.Count > 1 ? 4 : 0);
        while (true)
        {
            int margin = first == 0 && last == _tabs.Count - 2 || last == _tabs.Count - 1 && first == 1 ? width : free;
            if (last + 1 < _tabs.Count && used + gap + Size(last + 1) <= margin) used += gap + Size(++last);
            else if (first > 0 && used + gap + Size(first - 1) <= margin) used += gap + Size(--first);
            else break;
        }

        // A name that is too long alone for the width leaves room for the signs beside it.
        int longest = Math.Max(1, width - 2 - sides - (first > 0 ? 2 : 0) - (last < _tabs.Count - 1 ? 2 : 0));
        var bar = new Row();
        bool clicks = UiScreen.TakesClicks(this);
        if (first > 0) bar.Put("‹ ", theme.MutedStyle);
        int start = 0, end = 0;
        for (int i = first; i <= last; i++)
        {
            if (i > first) bar.Put(_style.Separator, line);
            string name = " " + RowKit.Shorten(names[i], longest) + " ";
            if (i == _selected) start = bar.Columns();
            Row tab = i == _selected && _style.Gradient && _selectedStyle is null ? RowKit.Paint(name, theme.Gradient, open) : RowKit.Of(name, i == _selected ? open : normal);
            bar.Put(clicks ? ClickMap.Mark(tab, this, i) : tab);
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
