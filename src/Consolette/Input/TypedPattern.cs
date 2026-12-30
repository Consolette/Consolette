using System.Text;

namespace Consolette;

/// <summary>
/// The form of a text such as "+353 ## ### ####". The user types only the letters for the free places, and the field shows the rest. The
/// <see cref="LineEditor"/> has only what is typed, so all of its keys work without knowing about the pattern.
/// </summary>
internal sealed class TypedPattern
{
    private readonly record struct Place(char Sign, bool IsFree);

    private readonly List<Place> _places = [];
    private readonly LineEditor _shown = new();
    private int _along; // so many fixed signs before the next free place were typed by the user too

    /// <summary>The number of free places.</summary>
    public int Free { get; }

    public TypedPattern(string pattern)
    {
        ArgumentException.ThrowIfNullOrEmpty(pattern);
        for (int i = 0; i < pattern.Length; i++)
        {
            bool isFixed = pattern[i] == '\\' && i + 1 < pattern.Length;
            if (isFixed) i++;
            var place = new Place(pattern[i], !isFixed && pattern[i] is '#' or '?' or '*');
            _places.Add(place);
            if (place.IsFree) Free++;
        }

        if (Free == 0) throw new ArgumentException("A pattern needs at least one free place: # for a digit, ? for a letter, * for both.", nameof(pattern));
    }

    /// <summary>A text that has this form, for messages: "+353 12 345 6789".</summary>
    public string Example
    {
        get
        {
            int free = 0;
            return string.Concat(_places.Select(place => !place.IsFree ? place.Sign : free++ is var n && place.Sign == '?' ? (char)('A' + (n % 26)) : (char)('1' + (n % 9))));
        }
    }

    private static bool Fits(char sign, char typed) => sign switch
    {
        '#' => char.IsAsciiDigit(typed),
        '?' => char.IsLetter(typed),
        _ => char.IsLetterOrDigit(typed),
    };

    /// <summary>The place in the pattern of a free place, or the end of the pattern.</summary>
    private int PlaceOf(int free)
    {
        for (int i = 0; i < _places.Count; i++)
        {
            if (_places[i].IsFree && free-- == 0) return i;
        }

        return _places.Count;
    }

    /// <summary>The typed letters with everything between them.</summary>
    public string Full(string typed) => typed.Length == 0 ? string.Empty : Filled(typed, PlaceOf(typed.Length));

    private string Filled(string typed, int end)
    {
        var text = new StringBuilder(end);
        for (int i = 0, free = 0; i < end; i++) text.Append(_places[i].IsFree ? typed[free++] : _places[i].Sign);
        return text.ToString();
    }

    /// <summary>The place of the cursor in <see cref="Full"/>.</summary>
    public int Cursor(string typed, int cursor) => typed.Length == 0 ? 0 : PlaceOf(cursor);

    /// <summary>Takes a whole text apart. A text of another form gives the letters that fit.</summary>
    public string Typed(string text)
    {
        string? exact = Match(text, withFixed: true) ?? Match(text, withFixed: false);
        if (exact is not null) return exact;
        var typed = new StringBuilder();
        int at = PlaceOf(0);
        foreach (char c in text)
        {
            if (at == _places.Count) break;
            if (!Fits(_places[at].Sign, c)) continue;
            typed.Append(c);
            at = PlaceOf(typed.Length);
        }

        return typed.ToString();
    }

    private string? Match(string text, bool withFixed)
    {
        var typed = new StringBuilder();
        int at = 0;
        foreach (Place place in _places)
        {
            if (!place.IsFree && !withFixed) continue;
            if (at == text.Length) break;
            char c = text[at++];
            if (place.IsFree ? !Fits(place.Sign, c) : c != place.Sign) return null;
            if (place.IsFree) typed.Append(c);
        }

        return at == text.Length ? typed.ToString() : null;
    }

    /// <summary>True when every free place has a letter that fits.</summary>
    public bool IsWhole(string typed) => typed.Length == Free && Match(typed, withFixed: false) is not null;

    /// <summary>The rule for the editor: no letter may be typed or pushed into a place where it does not fit.</summary>
    public bool Allows(char c, LineEditor editor)
    {
        (string typed, int cursor) = (editor.Text, editor.Cursor);
        // Somebody who types or pastes the whole number also types the fixed signs. They are there already.
        int next = PlaceOf(cursor), first = next;
        while (first > 0 && !_places[first - 1].IsFree) first--;
        bool isNext = first + _along < next && _places[first + _along].Sign == c;
        if (isNext && (_along > 0 || next == _places.Count || !Fits(_places[next].Sign, c)))
        {
            _along++;
            return false;
        }

        _along = 0;
        return typed.Length < Free && Match(typed.Insert(cursor, c.ToString()), withFixed: false) is not null;
    }

    /// <summary>The row with the typed letters, and quiet places for the ones that are missing.</summary>
    public bool Click(LineEditor editor, UiClick click)
    {
        if (ClickMap.IndexOf(click.Item) is not { } place) return false;
        int at = editor.Text.Length;
        while (at > 0 && !click.IsBehind && PlaceOf(at) > place) at--;
        editor.MoveTo(at);
        return true;
    }

    /// <summary>The typed text in its form.</summary>
    public Row Show(LineEditor editor, int room, bool active, UiTheme theme, UiStyle cursor)
    {
        string typed = editor.Text;
        int end = PlaceOf(typed.Length);
        _shown.Owner = editor.Owner;
        _shown.Set(Filled(typed, end));
        _shown.MoveTo(PlaceOf(editor.Cursor));
        string rest = string.Concat(_places.Skip(end).Select(place => !place.IsFree ? place.Sign : UI.Plain ? ' ' : '_')).TrimEnd();
        return _shown.Show(room, active, theme.TextStyle, theme.MutedStyle, cursor, rest);
    }
}
