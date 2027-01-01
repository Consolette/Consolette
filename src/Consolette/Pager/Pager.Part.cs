namespace Consolette;

// A pager as a part of a window with others.
public sealed partial class Pager : IKeyTaker
{
    private bool? _hasFocus; // null: nobody gives a focus, so it is active

    /// <summary>Its own last line names the keys only while they work, and only when the window does not do it.</summary>
    private bool NamesKeys => _keys && _hasFocus != false && !UiScreen.NamesKeys;

    bool IKeyTaker.HasFocus
    {
        get => _hasFocus == true;
        set
        {
            _hasFocus = value;
            if (!value) _outline = null; // the text is what the others want to see
        }
    }

    bool IKeyTaker.IsTyping => _typing || _outline is not null;

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys
    {
        get
        {
            if (_typing || _outline is not null) return [("Enter", "go there"), ("Esc", "back")];
            if (_word.Length > 0) return [("n", "next"), ("N", "previous"), ("Esc", "end search")];
            if (_follows && !_sticks) return [("End", "follow"), ("/", "search")];
            List<(string, string)> keys = [("/", "search")];
            if (Headings.Count > 1) keys.Add(("o", "headings"));
            if (UI.Plain && _text?.Rows.Count > _page) keys.Insert(0, PageKey); // nobody sees there that the text goes on
            return keys;
        }
    }

    // Enter goes one line down only in a pager of its own. Here the program may want it.
    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) =>
        (key.Key != ConsoleKey.Enter || _typing || _help || _outline is not null) && !(key.Key == ConsoleKey.C && key.Modifiers == ConsoleModifiers.Control) && Press(key) == true;

    bool IKeyTaker.TakeClick(UiClick click) => _outline is IKeyTaker list && list.TakeClick(click);

    // ------------------------------------------------------------------ inside of a component that hands on the keys itself

    /// <summary>The keys that end the reading, as the last line and the list of all keys name them.</summary>
    internal (string Key, string What)[] EndKeys { get; set; } = [("q", "close")];

    /// <summary>Shows this instead, at the same place: something that can change while it is read.</summary>
    internal void Replace(UiComponent content) => (_content, _rereads) = (content.ToRead, true);

    /// <summary>The rows for the picture of another component. The window does not hear of this pager, so Tab does not go to it.</summary>
    internal List<Row> Inside(int width, int height, UiTheme theme) => IsSaid ? SaidPage(width, theme) : Layout(width, height, theme);
}
