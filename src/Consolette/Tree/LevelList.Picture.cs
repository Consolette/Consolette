using Consolette.Rendering;

namespace Consolette;

// The picture: only the lines that are in the window are drawn.
internal abstract partial class LevelList
{
    /// <summary>What nobody would like to hear at once in UI.Plain, and how many lines come instead.</summary>
    private const int MostSpoken = 40, SomeSpoken = 20;

    /// <summary>The first line in the window, and how many of its rows are above the window. <c>Line</c> and <c>Moves</c>: where the user was then.</summary>
    private record struct Place(int Top, int Hidden, int Line = 0, int Moves = 0);

    private readonly Dictionary<int, LineRows> _drawn = [];
    private Place _place, _free; // a container that only asks how high the content is must not move what the user sees
    private int _page = 10, _below, _alsoShow, _width; // _alsoShow: so many lines below the one of the user come into the window too
    private bool _follows = true, _comesFromBelow, _isFree;
    private (int Width, int Height)? _barFor;

    /// <summary>The rows of one line, and the column where its own text begins, behind the lines of the levels.</summary>
    protected readonly record struct LineRows(List<Row> Rows, int Start);

    /// <summary>Draws one line at this width.</summary>
    protected abstract LineRows DrawLine(int line, int width, UiTheme theme);

    /// <summary>The line in words, for <see cref="UI.Plain"/>. The signs of the levels are not there.</summary>
    protected abstract List<Row> SayLine(int line, int width, UiTheme theme);

    /// <summary>Gets ready for a picture. A tree can have got new branches since the last one.</summary>
    protected virtual void Prepare(int width, UiTheme theme) => _stale = true;

    /// <summary>The signs in front of what is open and what is closed.</summary>
    protected const string Opened = "▾ ", Closed = "▸ ";

    /// <summary>How much is hidden: "… 12".</summary>
    protected static string Hidden(int count, string dots) => $"{dots} {count.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    // ------------------------------------------------------------------ the window

    /// <summary>The rows for an area. A height of 0 means as high as it needs, but never higher than the window.</summary>
    public List<Row> Draw(int width, int height, UiTheme theme)
    {
        int room = height > 0 ? height : Math.Max(1, UiScreen.Drawing?.Height ?? 24);
        Prepare(width, theme);
        _clicks = Owner is { } owner && UiScreen.TakesClicks(owner);
        (bool follows, bool fromBelow) = (_follows, _comesFromBelow);
        _isFree = height == 0;
        List<Row> rows = InWindow(width, room, theme);
        if (_isFree) (_follows, _comesFromBelow) = (follows, fromBelow);
        _drawn.Clear();
        _clickable = _clicks ? [.. _lines] : [];
        return rows;
    }

    /// <summary>The place in the picture that is drawn, and later in the one that the user sees.</summary>
    private ref Place Here => ref _isFree ? ref _free : ref _place;

    private List<Row> InWindow(int width, int room, UiTheme theme)
    {
        if (_barFor != (width, room) || _stale)
        {
            Arrange(width);
            if (_lines.Count <= room && Everything(width, room, theme) is { } all) return all;
        }

        int inner = width < 4 ? width : width - 2;
        Arrange(inner);
        _barFor = (width, room);
        ref Place place = ref Here;
        // It stays at its place in the window when something above it has changed.
        if (place.Moves == _moves) place.Top = Math.Max(0, place.Top + _line - place.Line);
        Follow(ref place, inner, room, theme);
        (place.Line, place.Moves) = (_line, _moves);
        var rows = new List<Row>(room);
        int line = place.Top, skip = place.Hidden;
        for (; line < _lines.Count && rows.Count < room; line++, skip = 0)
        {
            List<Row> own = Look(line, inner, theme);
            int count = Math.Min(own.Count - skip, room - rows.Count);
            if (line == _line) _below = own.Count - skip - count;
            for (int i = 0; i < count; i++) rows.Add(own[skip + i].Cut(inner));
        }

        _page = Math.Max(1, line - place.Top - 1);
        if (inner == width) return rows;
        while (rows.Count < room) rows.Add([]);
        RowMarks.Bar(rows, width - 1, Math.Min(place.Top, _lines.Count - 1), Math.Max(1, line - place.Top), Math.Max(_lines.Count, line - place.Top + 1), theme);
        return rows;
    }

    /// <summary>All rows, or null when there are too many.</summary>
    private List<Row>? Everything(int width, int room, UiTheme theme)
    {
        var rows = new List<Row>(_lines.Count);
        int widest = 0;
        for (int line = 0; line < _lines.Count; line++)
        {
            foreach (Row row in Look(line, width, theme)) rows.Add(row);
            if (rows.Count > room) return null;
            widest = Math.Max(widest, RowKit.Widest(_drawn[line].Rows));
        }

        // What stands beside it must not move when the user goes to the widest line, which has a blank more then.
        if (_isFree) rows = rows.ConvertAll(row => row.Take(0, widest));
        // Measured with more room than there will be: the user goes on inside of a line that is higher than the window there.
        if (!(_isFree && _free.Hidden > 0 && _free.Moves == _moves)) Here = new Place(0, 0, _line, _moves);
        (_below, _page) = (0, Math.Max(1, room - 1));
        return rows;
    }

    private void Arrange(int width)
    {
        if (width != _width)
        {
            _width = width;
            _drawn.Clear();
            if (DependsOnWidth) _stale = true;
        }

        Refresh();
    }

    /// <summary>The width that the lines are made for.</summary>
    protected int Width => _width;

    // ------------------------------------------------------------------ scrolling

    /// <summary>One row up or down inside of a line that is higher than the window.</summary>
    private bool Inside(int step)
    {
        ref Place place = ref Here;
        if (place.Top != _line || (step < 0 ? place.Hidden == 0 : _below <= 0)) return false;
        place.Hidden += step;
        _below -= step;
        _follows = false;
        return true;
    }

    private void Follow(ref Place place, int width, int room, UiTheme theme)
    {
        if (place.Top >= _lines.Count) place = new Place(Math.Max(0, _lines.Count - 1), 0);
        if (_line >= 0)
        {
            // Behind the last one that the user can go to are only the ends of the groups.
            int last = Math.Min(_line + (_follows ? _alsoShow : 0), _lines.Count - 1);
            if (_follows && EndsBehind(last)) last = _lines.Count - 1;
            // The window can be lower than before, so the line of the user is brought back also without a key. In a very high line they scroll themselves.
            if (_follows || place.Top != _line)
            {
                Place low = PlaceFor(last, width, room, theme), high = new(_line, 0);
                if (IsBefore(place, low)) place = low;
                if (IsBefore(high, place)) place = high;
            }

            int rows = _follows && _comesFromBelow ? Look(_line, width, theme).Count : 0;
            if (rows > room) place = new Place(_line, rows - room);
            (_follows, _comesFromBelow) = (false, false);
        }

        Place end = PlaceFor(_lines.Count - 1, width, room, theme);
        if (IsBefore(end, place)) place = end; // no empty rows at the end
    }

    private bool EndsBehind(int line)
    {
        for (int i = line + 1; i < _lines.Count; i++)
        {
            if (_lines[i].Kind is LevelKind.Node or LevelKind.More) return false;
        }

        return true;
    }

    private static bool IsBefore(Place a, Place b) => a.Top < b.Top || (a.Top == b.Top && a.Hidden < b.Hidden);

    /// <summary>The place where this line is the last one in the window.</summary>
    private Place PlaceFor(int last, int width, int room, UiTheme theme)
    {
        int line = last, used = 0;
        for (; line >= 0; line--)
        {
            used += Look(line, width, theme).Count;
            if (used >= room) return new Place(line, used - room);
        }

        return default;
    }

    // ------------------------------------------------------------------ one line

    /// <summary>The rows of a line. The one that the user is on has another background as long as the keys come here.</summary>
    private List<Row> Look(int line, int width, UiTheme theme)
    {
        if (!_drawn.TryGetValue(line, out LineRows known)) _drawn[line] = known = DrawLine(line, width, theme);
        List<Row> rows = line == _line && HasFocus ? known.Rows.ConvertAll(row => Selected(row, known.Start, width, theme)) : known.Rows;
        return _clicks ? rows.ConvertAll(row => ClickMap.Mark(row, Owner!, line)) : rows;
    }

    private static Row Selected(Row row, int start, int width, UiTheme theme)
    {
        Row own = row.Take(start, int.MaxValue);
        if (Math.Max(row.Columns(), start) < width) own.Put(" ", default);
        // Without colors a background cannot be seen.
        own = UiScreen.HasColors && theme.Selection.Kind != ColorKind.None ? own.OnSelection(theme) : own.ConvertAll(part => part with { Style = part.Style.Reverse() });
        return row.Take(0, start).Pad(start).Put(own);
    }

    // ------------------------------------------------------------------ in words

    /// <summary>The lines for UI.Plain: a mark for the one that the user is on, and only a part of very many.</summary>
    public List<Row> Say(int width, UiTheme theme)
    {
        Prepare(width, theme);
        Arrange(width);
        int first = 0, end = _lines.Count;
        if (end > MostSpoken)
        {
            first = Math.Clamp(_line - SomeSpoken / 2, 0, end - SomeSpoken);
            end = first + SomeSpoken;
        }

        var rows = new List<Row>(end - first + 2);
        if (first > 0) rows.Add(Others("↑", first));
        for (int i = first; i < end; i++)
        {
            if (_lines[i].Kind == LevelKind.End) continue;
            Row lead = RowKit.Of(HasFocus && i == _line ? "> " : string.Empty, theme.AccentStyle).Put(RowKit.Space(width < 12 ? 0 : 2 * IndentOf(_lines[i])), default);
            foreach (Row row in SayLine(i, Math.Max(1, width - lead.Columns()), theme))
            {
                rows.AddRange(TextLayout.Wrap(new Row(lead).Put(row), width));
                lead = RowKit.Of(RowKit.Space(lead.Columns()), default);
            }
        }

        if (end < _lines.Count) rows.Add(Others("↓", _lines.Count - end));
        _page = SomeSpoken / 2;
        return rows;

        Row Others(string arrow, int count) => RowKit.Of(count == 1 ? Said($"{arrow} 1 more row") : Said($"{arrow} {count} more rows"), theme.MutedStyle);
    }

    /// <summary>The level as the reader sees it.</summary>
    protected virtual int IndentOf(in LevelLine line) => line.Level;
}
