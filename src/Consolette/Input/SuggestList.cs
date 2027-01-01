using System.Globalization;

namespace Consolette;

/// <summary>A text that can be typed next, with a quiet text about it.</summary>
internal sealed class Suggestion(string text, string help = "")
{
    private string? _folded;

    public string Text { get; } = RowKit.OneRow(text);

    public string Help { get; } = RowKit.OneRow(help);

    /// <summary>The text without upper case and accents. It is kept, because a list is searched after every key.</summary>
    public string Folded => _folded ??= Fuzzy.Fold(Text);
}

/// <summary>
/// The suggestions for a line and the list below it. It finds what fits to the whole line or to the word before the cursor, and says what
/// the line is when the user goes to one of them. It does not know the field, so the shell of a program uses it too.
/// </summary>
internal sealed class SuggestList
{
    private const int MostItems = 200, MostRows = 6;

    /// <summary>What fits, the best first, with the points it got.</summary>
    private readonly List<(int Points, Suggestion Item)> _found = [];
    private string _before = string.Empty, _after = string.Empty; // the line around the place where the user types
    private int _start, _at = -1, _top; // where the replaced part begins, the item the user is on, the first visible one

    /// <summary>The part of the line that an item takes the place of.</summary>
    private string Typed => _before[_start..];

    /// <summary>True while the user goes through the list. The line shows the item then.</summary>
    public bool IsWalking => _at >= 0;

    public bool IsEmpty => _found.Count == 0;

    /// <summary>The rest of the best item, for the quiet text behind the cursor.</summary>
    public string Ghost => !IsWalking && !IsEmpty && _after.Length == 0 && GoesOn(_found[0].Item, Typed) ? _found[0].Item.Text[Typed.Length..] : string.Empty;

    /// <summary>A list is needed when there is a choice, or when the quiet rest behind the cursor cannot say everything.</summary>
    public bool IsOpen => _found.Count > 1 || (_found.Count == 1 && (Ghost.Length == 0 || _found[0].Item.Help.Length > 0));

    public void Close()
    {
        _found.Clear();
        (_at, _top) = (-1, 0);
    }

    /// <summary>Looks for the whole line first and then for the word at the cursor. Letters may be left out, as in every list.</summary>
    /// <param name="line">The line.</param>
    /// <param name="cursor">The place where the user types.</param>
    /// <param name="items">What can be typed.</param>
    /// <param name="all">Also shows everything when nothing is typed.</param>
    /// <param name="words">Looks for the word at the cursor too.</param>
    public void Find(string line, int cursor, IEnumerable<Suggestion> items, bool all, bool words = true)
    {
        Begin(line, cursor, 0);
        List<Suggestion> known = items as List<Suggestion> ?? [.. items];
        if (words && !EndsWord(line, cursor)) return;
        if (_before.Length > 0 || all) Look(known);
        if (!words || _found.Count > 0) return;
        int word = cursor;
        while (word > 0 && !IsBetweenWords(line[word - 1])) word--;
        if (word == 0 || (word == cursor && !all)) return;
        _start = word;
        Look(known);
    }

    /// <summary>Shows items that somebody else has found for the part of the line from <paramref name="start"/> to the cursor.</summary>
    public void Take(string line, int cursor, int start, IEnumerable<Suggestion> items)
    {
        Begin(line, cursor, start);
        foreach (Suggestion item in items.Take(MostItems)) _found.Add((0, item));
    }

    private void Begin(string line, int cursor, int start)
    {
        Close();
        (_before, _after, _start) = (line[..cursor], line[cursor..], start);
    }

    /// <summary>In the middle of a word nothing is suggested, because its other half would stand behind the item.</summary>
    private static bool EndsWord(string line, int cursor) => cursor == line.Length || IsBetweenWords(line[cursor]);

    private static bool IsBetweenWords(char c) => char.IsWhiteSpace(c) || c is ',' or ';' or '(' or ')' or '=';

    private void Look(List<Suggestion> items)
    {
        string typed = Typed, folded = Fuzzy.Fold(typed.Trim());
        string[] words = folded.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // One letter fits nearly everywhere, so it has to begin a word. Letters with others between them need three.
        int worst = folded.Length switch { 0 => int.MaxValue, 1 => 20, 2 => 99, _ => 149 };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Suggestion item in items)
        {
            if (item.Text.Length == 0 || item.Text.Equals(typed, StringComparison.OrdinalIgnoreCase)) continue;
            int points = GoesOn(item, typed) ? 0 : Fuzzy.Match(item.Folded, words, null) is >= 0 and var some ? some + 1 : -1;
            if (points < 0 || points > worst || !seen.Add(item.Text)) continue;
            // Behind all with the same points, so the order of the program stays.
            int place = _found.Count;
            while (place > 0 && _found[place - 1].Points > points) place--;
            if (place < MostItems) _found.Insert(place, (points, item));
            if (_found.Count > MostItems) _found.RemoveAt(MostItems);
        }

        // When something begins with the typed text, a match in the middle of a word is only in the way.
        if (typed.Length > 0 && _found.Count > 0 && _found[0].Points == 0) _found.RemoveAll(one => one.Points > 20);
    }

    private static bool GoesOn(Suggestion item, string typed) => item.Text.Length > typed.Length && item.Text.StartsWith(typed, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Goes to the next item or the one before it, and gives back the line with this item. Between the last and the first item is the
    /// line as it was typed; <paramref name="around"/> leaves it out.
    /// </summary>
    public (string Line, int Cursor) Move(int by, bool around = false)
    {
        int places = _found.Count + 1; // -1 is the typed text
        _at = (_at + 1 + by + places) % places - 1;
        if (_at < 0 && around) _at = by > 0 ? 0 : _found.Count - 1;
        return Line();
    }

    /// <summary>Goes to the item of a click. Null when it is not there any more.</summary>
    public (string Line, int Cursor)? GoTo(int item)
    {
        if (item < 0 || item >= _found.Count) return null;
        _at = item;
        return Line();
    }

    /// <summary>Goes back to the line as it was typed.</summary>
    public (string Line, int Cursor) Leave()
    {
        _at = -1;
        return Line();
    }

    private (string Line, int Cursor) Line()
    {
        string line = IsWalking ? _before[.._start] + _found[_at].Item.Text : _before;
        return (line + _after, line.Length);
    }

    /// <summary>The rows below the line, at most <paramref name="most"/> of them.</summary>
    /// <param name="theme">The colors.</param>
    /// <param name="room">The columns.</param>
    /// <param name="most">The rows.</param>
    /// <param name="owner">The question that gets a click on an item.</param>
    public List<Row> Rows(UiTheme theme, int room, int most, IKeyTaker owner)
    {
        int count = Math.Min(Math.Min(most, MostRows), _found.Count);
        if (count < 1) return [];
        if (_at >= 0) _top = Math.Clamp(_top, _at - count + 1, _at);
        _top = Math.Clamp(_top, 0, _found.Count - count);

        SelectStyle look = UI.Prompts.ListStyle;
        int pointer = Math.Max(CharacterWidth.Width(look.Pointer), CharacterWidth.Width(look.Rest));
        if (room < pointer + 6) pointer = 0;
        bool scrolls = _found.Count > count && room > 8;
        int wide = room - pointer - (scrolls ? 2 : 0), names = 0;
        // The names keep their column while the list scrolls.
        foreach ((_, Suggestion item) in _found) names = Math.Max(names, CharacterWidth.Width(item.Text));
        names = Math.Min(names, wide);
        bool helps = wide - names >= 12;

        string[] words = Fuzzy.Fold(Typed.Trim()).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        UiStyle hit = RowMarks.Hit(theme), here = look.Tone.Style(theme);
        var rows = new List<Row>(count);
        var places = new List<int>();
        bool clicks = UiScreen.TakesClicks(owner);
        for (int i = _top; i < _top + count; i++)
        {
            Suggestion item = _found[i].Item;
            bool current = i == _at;
            places.Clear();
            if (words.Length > 0) _ = Fuzzy.Match(item.Folded, words, places);
            Row name = RowKit.Of(item.Text, current ? here.Bold() : theme.TextStyle);
            if (places.Count > 0) name = RowMarks.Paint(name, at => places.Contains(at) ? hit : null);
            Row row = pointer == 0 ? [] : RowKit.Of(current ? look.Pointer : look.Rest, current ? here : theme.BorderStyle).Pad(pointer);
            row.Put(name.Cut(names));
            if (helps && item.Help.Length > 0) row.Pad(pointer + names + 2).Put(RowKit.Shorten(item.Help, wide - names - 2), theme.MutedStyle);
            rows.Add(clicks ? ClickMap.Mark(row, owner, i) : row);
        }

        if (scrolls) RowMarks.Bar(rows, Math.Min(room - 1, RowKit.Widest(rows) + 1), _top, count, _found.Count, theme);
        return rows;
    }

    /// <summary>The same for a window of <see cref="UI.Plain"/>, with a mark for the one that the arrows have reached.</summary>
    public List<Row> Say(UiTheme theme, int room)
    {
        int count = Math.Min(MostRows, _found.Count);
        _top = Math.Clamp(_at < 0 ? _top : Math.Clamp(_top, _at - count + 1, _at), 0, _found.Count - count);
        var rows = new List<Row>();
        if (_top > 0) rows.Add(PlainRows.MoreAbove(_top, theme));
        for (int i = _top; i < _top + count; i++)
        {
            Row row = RowKit.Of(_found[i].Item.Text, theme.TextStyle);
            if (_found[i].Item.Help.Length > 0) row.Put(", " + _found[i].Item.Help, theme.MutedStyle);
            PlainRows.Add(rows, TextLayout.Wrap(row, PlainRows.RoomFor(room)), i == _at, theme);
        }

        if (_top + count < _found.Count) rows.Add(PlainRows.MoreBelow(_found.Count - _top - count, theme));
        return rows;
    }

    /// <summary>What can be typed, as a sentence for people who hear the screen.</summary>
    public static string InWords(IReadOnlyList<Suggestion> items)
    {
        const int most = 8;
        if (items.Count == 0) return string.Empty;
        string names = string.Join(", ", items.Take(most).Select(item => item.Text));
        return items.Count <= most ? Said($"For example {names}.") : Said($"For example {names} and {items.Count - most} more.");
    }
}
