using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

// The picture of a list: the items, the text beside or below them, the marks of the user and the bar at the side.
public abstract partial class ListPrompt<TSelf, T, TResult>
{
    /// <summary>The names of the keys for the line below the list, without the ones for filtering.</summary>
    private protected abstract (string Key, string What)[] KeyNames { get; }

    /// <summary>What stands before the names of the keys, for example "3 of 12 chosen".</summary>
    private protected virtual string Count => string.Empty;

    /// <summary>False while letters do nothing, for example when an item is on its way to another place.</summary>
    private protected virtual bool TakesText => true;

    /// <summary>True while the items for the typed text are on their way.</summary>
    private protected virtual bool IsLoading => false;

    /// <summary>Why the items could not be loaded, or an empty text.</summary>
    private protected virtual string LoadProblem => string.Empty;

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        if (!ReferenceEquals(theme, _theme) || _hadBranches != OpensBranches) Restructured(); // the names are in the colors of the theme
        Build();
        _own.Check(TypingFilters);
        MeasureNames();
        bool field = ShowsField || _filter.Text.Length > 0;
        return With(theme,
            field: field ? room => LoadingRow(theme, active, room) : null,
            body: (room, rows) => Body(theme, active, room, rows),
            keys: room => PromptLook.Keys(room, Count, theme, KeysFor(IsInline && Inline(theme, ListLook, active, room) is not null ? "←→" : "↑↓")));
    }

    /// <summary>The keys for the last line. What does not fit there is left out, so the ones that nobody can guess come first.</summary>
    private (string Key, string What)[] KeysFor(string arrows)
    {
        (string Key, string What)[] keys = KeyNames;
        if (EnterOpens && !IsSpoken) keys = [.. keys.Select(key => key.Key == "Enter" ? ("Enter", _at!.IsUnfolded ? "close" : "open") : key)];
        List<(string, string)> all = [.. keys];
        all.InsertRange(IsMulti ? 2 : Math.Min(1, all.Count), [.. FoldKeys, .. _own.Names, .. _menu is null ? [] : ItemMenu<T>.Names]);
        all.Insert(IsMulti ? 2 : 0, (arrows, "move"));
        if (HasKeys) all.Add(("letter", "choose at once"));
        else if (_canFilter && !ShowsField && TakesText) all.Add((UiScreen.LettersAreTaken ? "/" : "type", "to filter"));
        return [.. all];
    }

    /// <summary>The field, and a small sign behind it while the items are on their way.</summary>
    private Row LoadingRow(UiTheme theme, bool active, int room)
    {
        if (!IsLoading || room < 6) return FilterRow(theme, active, room);
        return FilterRow(theme, active, room - 2).Put(" " + Spinning, theme.AccentStyle.Bold(false));
    }

    private string Spinning => "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"[IsAsked ? (int)(Environment.TickCount64 / 80 % 10) : 0].ToString();

    /// <summary>The field with what the user typed to find an item.</summary>
    private protected Row FilterRow(UiTheme theme, bool active, int room)
    {
        _filter.Owner = Owner ?? this;
        return _filter.Show(room, active, theme.TextStyle, theme.MutedStyle, Caret.Style(theme), _filter.Text.Length == 0 ? FieldHint : string.Empty);
    }

    /// <summary>The first visible item when only this number of rows is there. The current one is always among them.</summary>
    private protected int FirstOf(int count)
    {
        Scroll(_at is null ? 0 : _view.IndexOf(_at), count);
        return _top;
    }

    private int SignWidth(Node node)
    {
        SelectStyle look = ListLook;
        int width = 0;
        if (_folds) width += 2;
        if (SwitchWidth > 0) width += SwitchWidth + 3;
        if (IsMulti && SwitchWidth == 0) width += CharacterWidth.Width(look.Checks.On) + 1;
        else if (look.Radio is { } radio && !node.IsGroup) width += CharacterWidth.Width(radio.On) + 1;
        if (look.Numbers && !node.IsGroup) width += Digits() + 2;
        if (HasKeys && !node.IsGroup) width += 3;
        return width;
    }

    private int Digits() => _items.ToString(CultureInfo.InvariantCulture).Length;

    private List<Row> Body(UiTheme theme, bool active, int room, int left)
    {
        if (UI.Plain) return IsSpoken ? SaidList(theme, active, room) : PlainList(theme, room);
        if (_preview is null || _at is not { HasValue: true }) return List(theme, active, room, left);
        int page = Math.Min(left, _pageSize ?? (HasArea ? left : RowsOfAPicture));
        UiComponent? preview = _preview(_at.Value);
        int first = ListLook.Pointer.Length + _nameWidth + 2 + (_describedWidth > 0 ? Math.Min(_describedWidth, 24) + 2 : 0);
        int beside = room - first - 3;
        if (preview is not null && beside < Math.Min(20, RowKit.Widest(preview.RowsFor(200))))
        {
            // Too narrow for two columns: the preview stands below, when there are rows for it.
            List<Row> list = List(theme, active, room, left > 12 || left == int.MaxValue ? page : left);
            int rest = left == int.MaxValue ? RowsOfAPicture : left - list.Count - 1;
            return rest < 3 ? list : [.. list, [], .. preview.RowsFor(room).Take(rest)];
        }

        List<Row> rows = List(theme, active, preview is null ? room : first, left);
        if (preview is null) return rows;
        List<Row> picture = preview.RowsFor(beside);
        int height = Math.Min(left, Math.Max(rows.Count, Math.Min(picture.Count, Math.Max(page, rows.Count))));
        while (rows.Count < height) rows.Add([]);
        for (int i = 0; i < height; i++)
        {
            rows[i] = rows[i].Cut(first).Pad(first).Put(" │ ", theme.BorderStyle).Put(i < picture.Count ? picture[i] : []);
        }

        return rows;
    }

    /// <summary>What stands in the place of the items when there are none.</summary>
    private List<Row> EmptyRows(UiTheme theme, int room)
    {
        if (LoadProblem.Length > 0)
        {
            List<Row> problem = RowKit.Wrap(LoadProblem.ReplaceLineEndings(" "), theme.ErrorStyle.Bold(false), Math.Max(1, room - 4));
            return [.. problem.Take(3).Select((row, i) => RowKit.Of(i == 0 ? "  ✗ " : "    ", theme.ErrorStyle).Put(row)), RowKit.Of("    " + Said("Enter tries again"), theme.MutedStyle)];
        }

        string text = IsLoading ? $"{Spinning} {Said("loading")}" : _filter.Text.Length > 0 ? Said($"Nothing matches \"{_filter.Text}\"") : Nothing;
        return [.. RowKit.Wrap(text, theme.MutedStyle, Math.Max(1, room - 2)).Select(row => RowKit.Of("  ", default).Put(row))];
    }

    private List<Row> List(UiTheme theme, bool active, int room, int left)
    {
        if (_view.Count == 0) return EmptyRows(theme, room);
        SelectStyle look = ListLook;
        bool clicks = BeginClicks();
        if (IsInline && Inline(theme, look, active, room) is { } line && line.Count <= Math.Min(left, 3)) return line;
        int pointer = Math.Max(CharacterWidth.Width(look.Pointer), CharacterWidth.Width(look.Rest));
        if (look.Filled) pointer = 1;
        // The window height decides, but a list of a hundred items does not fill a big window completely. An area of its own it does.
        bool two = HasTwoRows;
        int each = two ? 2 : 1, gap = Math.Max(0, look.Gap), most = RowsOfAPicture + (each + gap - 1) * 4;
        int page = Math.Min(left, _pageSize ?? (left == int.MaxValue ? most : HasArea ? left : Math.Max(most, left / 2)));
        if (page < 3 * (each + gap) && _view.Count * (each + gap) - gap - (two ? _shortItems : 0) > page) gap = 0; // in a low window the items are more important than the space between them
        int all = _view.Count * (each + gap) - gap - (two ? _shortItems : 0);

        // The second text stands beside the names when there is room for it, else below the current item. There it takes
        // rows from the list, and then a list that seemed to fit may need the bar at the side after all.
        int bar = all > page ? 2 : 0;
        int inner, names, second, count;
        bool beside;
        List<Row> name, below;
        while (true)
        {
            inner = Math.Max(1, room - pointer - (look.Filled ? 1 : 0) - bar);
            (names, second) = Share(inner, _nameWidth, _describedWidth);
            beside = !two && second > 0 && inner - names - 2 >= Math.Min(second, 16);
            (name, below) = CurrentRows(theme, active, inner, names, second > 0 && !beside, page - Math.Min(2, _view.Count) * each);
            int more = name.Count - 1 + (two ? Math.Max(0, below.Count - 1) : below.Count);
            count = all + more <= page ? _view.Count : Math.Clamp((page - more + gap) / (each + gap), 1, _view.Count);
            if (bar > 0 || count == _view.Count) break;
            bar = 2;
        }

        _pageOfArea = HasArea ? count : 0;
        Scroll(_at is null ? 0 : _view.IndexOf(_at), count);
        int first = _top;
        if (two && count < _view.Count) (first, count) = Fuller(first, count, page, gap, name.Count + below.Count);
        int width = pointer + names + (beside ? 2 + Math.Min(second, inner - names - 2) : 0) + (look.Filled ? 1 : 0);
        if (two) width = Math.Min(inner + pointer + (look.Filled ? 1 : 0), Math.Max(width, pointer + _belowWidth + (look.Filled ? 1 : 0)));
        var rows = new List<Row>();
        for (int i = first; i < Math.Min(_view.Count, first + count); i++)
        {
            Node node = _view[i];
            if (i > first) for (int blank = 0; blank < gap; blank++) rows.Add([]);
            int above = rows.Count;
            if (node == _at) rows.AddRange(CurrentItem(theme, look, node, active, name, below, pointer, names, beside, width, room - bar, two));
            else
            {
                rows.Add(ItemRow(theme, look, node, pointer, names, beside, width));
                if (two && Beside(node) is { Length: > 0 } text) rows.Add(Edge(look, theme, pointer).Put(RowKit.Of(RowKit.Space(IndentOf(node)), default)
                    .Put(RowKit.Shorten(text, Math.Max(1, inner - IndentOf(node))), theme.MutedStyle)));
            }

            if (clicks) Clickable(rows, above, i);
        }

        if (bar > 0)
        {
            while (two && rows.Count < page) rows.Add([]); // the rows below the list stay where they are
            RowMarks.Bar(rows, Math.Min(width + 1, room - 1), first, count, _view.Count, theme);
        }

        return rows;
    }

    /// <summary>Names of groups and items without a second text need only one row, so more of them may fit than was counted.</summary>
    private (int First, int Count) Fuller(int first, int count, int page, int gap, int current)
    {
        int Height(int i) => gap + (_view[i] == _at ? current : Beside(_view[i]).Length > 0 ? 2 : 1);
        int used = -gap;
        for (int i = first; i < first + count; i++) used += Height(i);
        while (first + count < _view.Count && used + Height(first + count) <= page) used += Height(first + count++);
        while (first > 0 && used + Height(first - 1) <= page) (first, count, used) = (first - 1, count + 1, used + Height(first - 1));
        return (first, count);
    }

    // ------------------------------------------------------------------ sizes

    private int _nameWidth, _describedWidth, _belowWidth, _shortItems;

    /// <summary>The columns that the names and the second texts need in this look.</summary>
    private void MeasureNames()
    {
        SelectStyle look = ListLook;
        if (ReferenceEquals(_measured, look)) return;
        _measured = look;
        _nameWidth = _describedWidth = _belowWidth = _shortItems = 0;
        foreach (Node node in _view)
        {
            int indent = IndentOf(node), second = CharacterWidth.Width(Second(node));
            _nameWidth = Math.Max(_nameWidth, indent + node.Name!.Columns() + (_folds ? SizeOf(node).Length : 0));
            _describedWidth = Math.Max(_describedWidth, second);
            if (!look.TextBelow) continue;
            _belowWidth = Math.Max(_belowWidth, indent + second);
            if (second == 0) _shortItems++;
        }
    }

    /// <summary>True when every item has its second text in a row of its own.</summary>
    private bool HasTwoRows => ListLook.TextBelow && _describedWidth > 0;

    private int _pageOfArea; // the items that the last picture in an area has shown

    private int ItemsOfAPage
    {
        get
        {
            if (IsSpoken) return PlainRows.Page;
            if (_pageOfArea > 0) return _pageOfArea;
            MeasureNames();
            int each = (HasTwoRows ? 2 : 1) + Math.Max(0, ListLook.Gap);
            return Math.Max(1, (_pageSize ?? RowsOfAPicture + (each - 1) * 4) / each);
        }
    }

    /// <summary>The columns before the name of an item, without the pointer.</summary>
    private int IndentOf(Node node) => node.Depth * 2 + SignWidth(node);

    // ------------------------------------------------------------------ the current item

    /// <summary>The name of the current item in up to three rows, and its second text when that stands below it. A low window has room for less.</summary>
    private (List<Row> Name, List<Row> Below) CurrentRows(UiTheme theme, bool active, int inner, int names, bool isBelow, int free)
    {
        if (_at is not { } node) return ([[]], []);
        UiStyle color = active ? ListLook.Tone.Style(theme).Bold(false) : theme.TextStyle;
        Row all = Highlighted(theme, node, true, !node.IsGroup && !node.IsNew && !node.IsOpen, color);
        List<Row> name = [all], below = [];
        int room = names - IndentOf(node);
        if (SwitchWidth == 0 && room >= 8 && free > 0 && all.Columns() > room)
        {
            name = TextLayout.Wrap(all, room);
            int most = Math.Min(3, free + 1);
            if (name.Count > most)
            {
                Row last = new Row(name[most - 1]).Put(" ", default).Put(name[most]).Cut(room);
                if (last is [.., { Text: " " }, { Text: "…" }]) last.RemoveAt(last.Count - 2);
                name = [.. name.Take(most - 1), last];
            }
        }

        if (isBelow && (inner > 4 || HasTwoRows) && Beside(node) is { Length: > 0 } about)
        {
            int indent = Math.Min(inner / 2, IndentOf(node) - (SwitchWidth > 0 ? SwitchWidth + 3 : 0));
            below = [.. RowKit.Wrap(about, theme.MutedStyle, Math.Max(1, inner - indent)).Take(2).Select(row => RowKit.Of(RowKit.Space(indent), default).Put(row))];
            // The items are more important: at least two of them stay visible.
            if (HasTwoRows ? below.Count > 1 && free < name.Count : free < name.Count - 1 + below.Count) below = HasTwoRows ? [below[0]] : [];
        }

        return (name, below);
    }

    private List<Row> CurrentItem(UiTheme theme, SelectStyle look, Node node, bool active, List<Row> name, List<Row> below, int pointer, int names, bool beside, int width, int room, bool two)
    {
        UiStyle color = active ? look.Tone.Style(theme).Bold(false) : theme.TextStyle;
        var rows = new List<Row>(name.Count + below.Count);
        for (int i = 0; i < name.Count + below.Count; i++)
        {
            Row text;
            if (i == 0) text = Text(theme, look, node, true, active, name[0], names, beside, width - pointer - (look.Filled ? 1 : 0), color);
            else if (i < name.Count) text = RowKit.Of(RowKit.Space(IndentOf(node)), default).Put(name[i]);
            else text = below[i - name.Count];

            bool marked = i < name.Count || two;
            if (look.Filled && marked)
            {
                rows.Add(RowKit.Of("▐", color).Put(text.Pad(width - 2).OnStyle(RowKit.Filled(color.Foreground))).Put("▌", color));
                continue;
            }

            // A line at the side goes on beside all rows of the item, an arrow stands only in the first one.
            string sign = look.Filled ? " " : i == 0 || (marked && IsLine(look.Pointer)) ? look.Pointer : string.Empty;
            Row row = RowKit.Of(sign, color.Bold()).Pad(pointer).Put(text);
            rows.Add(look.Soft && marked ? row.Pad(Math.Min(width + 1, room)).OnSelection(theme) : row);
        }

        return rows;
    }

    private static bool IsLine(string sign) => sign.Length > 0 && "│┃║▌▐▎▍▏|".Contains(sign[0]);

    /// <summary>What stands before the further rows of an item that is not the current one.</summary>
    private static Row Edge(SelectStyle look, UiTheme theme, int pointer) => RowKit.Of(IsLine(look.Rest) ? look.Rest : string.Empty, theme.BorderStyle).Pad(pointer);

    /// <summary>The items beside each other, or null when one of them is too wide.</summary>
    private List<Row>? Inline(UiTheme theme, SelectStyle look, bool active, int room)
    {
        var rows = new List<Row> { new() };
        bool clicks = UiScreen.TakesClicks(this);
        for (int i = 0; i < _view.Count; i++)
        {
            Node node = _view[i];
            Row item = Signs(theme, look, node, node == _at, active).Put(node == _at ? node.Name! : Highlighted(theme, node, false, !node.IsOpen, default));
            UiStyle color = active ? look.Tone.Style(theme).Bold(false) : theme.MutedStyle;
            Row cell = node == _at
                ? RowKit.Of("▐", color).Put(item.OnStyle(RowKit.Filled(color.Foreground).Bold())).Put("▌", color)
                : RowKit.Of(" ", default).Put(item).Put(" ", default);
            if (cell.Columns() > room) return null;
            if (clicks) cell = ClickMap.Mark(cell, this, i);
            if (rows[^1].Count > 0 && rows[^1].Columns() + 1 + cell.Columns() > room) rows.Add([]);
            rows[^1].Put(rows[^1].Count > 0 ? " " : string.Empty, default).Put(cell);
        }

        return rows;
    }

    /// <summary>Moves the visible part only as much as needed, and shows the name of the group above its first item.</summary>
    private void Scroll(int at, int count)
    {
        if (at < _top) _top = at;
        if (at >= _top + count) _top = at - count + 1;
        while (_top > 0 && _top == at && count > 1 && _view[_top - 1].IsGroup && at - _top < count - 1) _top--;
        _top = Math.Clamp(_top, 0, Math.Max(0, _view.Count - count));
    }

    private Row ItemRow(UiTheme theme, SelectStyle look, Node node, int pointer, int names, bool beside, int width)
    {
        bool closed = !node.IsGroup && !node.IsNew && !node.IsOpen;
        Row row = look.Filled ? RowKit.Of(" ", default) : RowKit.Of(look.Rest, theme.BorderStyle).Pad(pointer);
        return row.Put(Text(theme, look, node, false, false, Highlighted(theme, node, false, closed, theme.MutedStyle), names, beside, width - pointer - (look.Filled ? 1 : 0), theme.MutedStyle));
    }

    /// <summary>The first row of an item without the pointer: the signs, the name, and the text or the switch beside it.</summary>
    private Row Text(UiTheme theme, SelectStyle look, Node node, bool current, bool active, Row name, int names, bool beside, int width, UiStyle color)
    {
        Row text = RowKit.Of(RowKit.Space(node.Depth * 2), default).Put(FoldSign(node, current ? color : theme.MutedStyle)).Put(Signs(theme, look, node, current, active)).Put(name);
        if (_folds) text.Put(SizeOf(node), theme.MutedStyle);
        int side = SwitchWidth;
        if (side > 0 && names > side + 2) text = text.Cut(names - side - 1).Pad(names - side).Put(Switch(node, theme));
        text = text.Cut(names);
        return beside && Beside(node) is { Length: > 0 } second ? text.Pad(names + 2).Put(RowKit.Shorten(second, Math.Max(1, width - names - 2)), theme.MutedStyle) : text;
    }

    /// <summary>Everything that stands before the name: a check mark, a round sign, a number, a key.</summary>
    private Row Signs(UiTheme theme, SelectStyle look, Node node, bool current, bool active)
    {
        UiStyle color = active ? look.Tone.Style(theme).Bold(false) : theme.TextStyle;
        var row = new Row();
        if (IsMulti && SwitchWidth == 0)
        {
            var (on, off, some) = look.Checks;
            int state = State(node);
            if (node.IsNew || !CanCheck(node)) row.Put(RowKit.Space(CharacterWidth.Width(on) + 1), default);
            else row.Put((state == 2 ? on : state == 1 ? some : off) + " ", state > 0 && (node.IsGroup || node.IsOpen) ? theme.SuccessStyle.Bold(false) : theme.MutedStyle);
        }
        else if (look.Radio is { } radio && !node.IsGroup && !node.IsNew)
        {
            row.Put((current ? radio.On : radio.Off) + " ", current ? color : theme.MutedStyle);
        }

        if (look.Numbers && !node.IsGroup) row.Put(node.IsNew ? RowKit.Space(Digits() + 2) : node.Number.ToString(CultureInfo.InvariantCulture).PadLeft(Digits()) + ". ", current ? color : theme.MutedStyle);
        if (HasKeys && !node.IsGroup) row.Put(node.Key == '\0' ? "   " : node.Key + "  ", current ? color.Bold() : theme.WarningStyle.Bold(false));
        return row;
    }

    /// <summary>The name with the letters that match the filter in another color.</summary>
    private protected Row Highlighted(UiTheme theme, Node node, bool current, bool closed, UiStyle color)
    {
        Row name = closed ? node.Name!.OnStyle(theme.MutedStyle)
            : current ? [.. node.Name!.Select(s => new TextSegment(s.Text, s.Style == theme.TextStyle ? color.Bold() : s.Style.Bold()))]
            : node.Name!;
        if (_filter.Text.Length == 0 || node.IsGroup || node.IsNew || _searchBy is not null || _fits is not null) return name;
        if (node.Hits is null)
        {
            node.Hits = [];
            _ = Fuzzy.Match(node.Folded, Fuzzy.Fold(_filter.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries), node.Hits);
        }

        if (node.Hits.Count == 0) return name;
        var hits = new HashSet<int>(node.Hits);
        UiStyle hit = RowMarks.Hit(theme);
        return RowMarks.Paint(name, i => hits.Contains(i) ? hit : null);
    }

    /// <summary>2: chosen, 1: a group with some chosen items, 0: not chosen.</summary>
    private protected static int State(Node node)
    {
        if (!node.IsGroup) return node.IsChosen ? 2 : 0;
        int open = 0, chosen = 0;
        foreach (Node child in Below(node))
        {
            if (child.IsGroup) continue;
            if (child.IsChosen) chosen++;
            if (child.IsOpen || child.IsChosen) open++;
        }

        return chosen == 0 ? 0 : chosen == open ? 2 : 1;
    }
}
