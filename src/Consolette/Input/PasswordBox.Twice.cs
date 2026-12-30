namespace Consolette;

// A new password: it is typed two times, and the user can look at it.
public sealed partial class PasswordBox
{
    private static string OnceMore => Said("Please type it once more");

    private string? _different, _first; // what was typed the first time; null: that is not finished yet
    private bool _peeks, _isShown, _isFirst;

    /// <summary>
    /// Asks for the password two times and compares them, for a new one: <c>new PasswordBox("New password").Twice().Ask()</c>. Shift+Tab goes back
    /// to the first one. A pipe gives it only once.
    /// </summary>
    public PasswordBox Twice(StyledLine? message = null)
    {
        _different = message.Or(Said("The two are not the same. Type both again."));
        return this;
    }

    /// <summary>Lets the user see what was typed: Ctrl+T shows it and hides it again. The answer that stays on the screen is always hidden.</summary>
    public PasswordBox Peek()
    {
        _peeks = true;
        return this;
    }

    /// <summary>What is wrong when both have to be the same, or an empty text.</summary>
    private string NotTwice()
    {
        if (_different is null || _isFirst || (Text.Length == 0 && _first is null)) return string.Empty;
        return _first is null || Text.Length == 0 ? OnceMore : Text == _first ? string.Empty : Said(_different);
    }

    private protected override bool NextPart()
    {
        if (_different is null || (_first is null && Text.Length == 0)) return false;
        if (_first is null)
        {
            // The checks of the program say at once what is wrong, not after the second time.
            _isFirst = true;
            bool good = ((IQuestion)this).Accept(finish: false);
            _isFirst = false;
            if (good) Begin(Text);
            return true;
        }

        if (Text.Length == 0 || Text == _first) return false;
        Begin(null);
        Refuse(Said(_different));
        return true;
    }

    private void Begin(string? first)
    {
        _first = first;
        Editor.Set(string.Empty);
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (_peeks && key is { Key: ConsoleKey.T, Modifiers: ConsoleModifiers.Control })
        {
            _isShown = !_isShown;
            return true;
        }

        if (key.Key == ConsoleKey.Tab && key.Modifiers == 0 && _different is not null && _first is null && Text.Length > 0) return NextPart();
        if (_first is { } first && (key is { Key: ConsoleKey.Tab, Modifiers: ConsoleModifiers.Shift } || (key.Key == ConsoleKey.Backspace && Text.Length == 0)))
        {
            Begin(null);
            Editor.Set(first);
            return true;
        }

        return base.Use(key);
    }

    private protected override string? ReadLine(string line)
    {
        bool person = Rendering.TerminalDetection.IsInputInteractive();
        base.ReadLine(line);
        if (_different is null || Text.Length == 0) return null;
        if (!person) _first = Text;
        if (!NextPart()) return null;
        return Problem; // empty: the next picture says that it is the second time
    }

    private protected override void Clear()
    {
        base.Clear();
        (_first, _isShown) = (null, false);
    }

    private protected override PromptParts Inside(UiTheme theme, bool active) =>
        With(theme, typed: true, field: room => TwoFields(theme, active, room), keys: KeysOf(theme), below: (room, rows) => Noted(theme, active, room, rows));

    private Func<int, Row>? KeysOf(UiTheme theme) => _peeks
        ? room => PromptLook.Keys(room, string.Empty, theme, ("Enter", _different is not null && _first is null ? "once more" : "take"), ("Ctrl+T", _isShown ? "hide it" : "show it"))
        : null;

    /// <summary>"••••••••  again ••••": the first one stands before the second one as long as there is room.</summary>
    private Row TwoFields(UiTheme theme, bool active, int room)
    {
        const int Dots = 8;
        // In a form there is no row for the keys of one field, so the key stands behind it.
        string key = InForm && active && _peeks ? "  " + (_isShown ? Said("Ctrl+T hides it") : Said("Ctrl+T shows it")) : string.Empty;
        if (key.Length > 0 && key.Length + 16 > room) key = string.Empty;
        room -= key.Length;
        var row = new Row();
        if (_first is { } first)
        {
            string before = _isShown ? RowKit.Shorten(first, Math.Max(1, room / 3)) : _mask.Length == 0 ? string.Empty : string.Concat(Enumerable.Repeat(_mask, Dots));
            if (UI.Plain) return row.Put(Said("once more") + " ", default).Put(Field(theme, active, room));
            if (before.Length > 0 && RowKit.Of(before, default).Columns() + 14 <= room) row.Put(before, theme.MutedStyle).Put("  ", default);
            if (room >= 14) row.Put(Said("again") + " ", theme.AccentStyle.Bold(false));
        }

        return row.Put(Field(theme, active, room - row.Columns())).Put(key, theme.MutedStyle);
    }
}
