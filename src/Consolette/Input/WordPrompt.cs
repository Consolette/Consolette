namespace Consolette;

/// <summary>The base of the text questions that can help the user: suggestions, a history, a preview and fixed answers.</summary>
public abstract partial class WordPrompt<TSelf, TResult> : TextPrompt<TSelf, TResult> where TSelf : WordPrompt<TSelf, TResult>
{
    private readonly SuggestList _list = new();
    private Func<string, IEnumerable<Suggestion>>? _suggest;
    private List<Suggestion>? _fixed; // the suggestions that do not depend on the typed text
    private List<TResult>? _only;
    private Func<string, UiComponent?>? _preview;

    private protected WordPrompt(StyledLine? label, IInputReader? reader) : base(label, reader)
    {
    }

    /// <summary>
    /// Suggests how the text could go on, for the whole line or for the word at the cursor. The best one is shown behind the cursor and the right
    /// arrow takes it. When more than one fits, a list appears: Tab and the arrows go through it.
    /// </summary>
    public TSelf Suggest(params IEnumerable<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Suggest([.. texts.Select(text => new Suggestion(text))]);
    }

    /// <summary>Suggests texts with a quiet text beside each one: <c>.Suggest(("add", "Adds an item"), ("list", "Shows all items"))</c>.</summary>
    public TSelf Suggest(params IEnumerable<(string Text, string Help)> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Suggest([.. texts.Select(one => new Suggestion(one.Text, one.Help))]);
    }

    /// <summary>Suggests your own objects: <c>.Suggest(servers, s => s.Name, s => s.Region)</c>. The second text stands quietly beside the first one.</summary>
    public TSelf Suggest<TItem>(IEnumerable<TItem> items, Func<TItem, string> text, Func<TItem, StyledLine?>? help = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        return Suggest([.. items.Select(item => new Suggestion(text(item), help?.Invoke(item).Plain() ?? string.Empty))]);
    }

    /// <summary>Suggests texts that depend on what stands before the cursor, for example the files of a folder.</summary>
    public TSelf Suggest(Func<string, IEnumerable<string>> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        (_suggest, _fixed) = (typed => texts(typed).Select(text => new Suggestion(text)), null);
        return (TSelf)this;
    }

    /// <summary>Suggests texts that depend on what stands before the cursor, with a quiet text beside each one.</summary>
    public TSelf Suggest(Func<string, IEnumerable<(string Text, string Help)>> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        (_suggest, _fixed) = (typed => texts(typed).Select(one => new Suggestion(one.Text, one.Help)), null);
        return (TSelf)this;
    }

    private TSelf Suggest(List<Suggestion> all)
    {
        (_suggest, _fixed) = (_ => all, all);
        return (TSelf)this;
    }

    /// <summary>Shows a component below the field after every key: <c>.Preview(text => new Markdown(text))</c>. Null shows nothing.</summary>
    public TSelf Preview(Func<string, UiComponent?> preview)
    {
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        return (TSelf)this;
    }

    /// <summary>Shows a quiet text below the field after every key: <c>.Preview(text => DateOnly.TryParse(text, out var day) ? $"{day:dddd}" : null)</c>. Null shows nothing.</summary>
    public TSelf Preview(Func<string, StyledLine?> preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return Preview(typed => (UiComponent?)(preview(typed) is { IsEmpty: false } text ? text : null));
    }

    /// <summary>Allows only these answers. They are shown behind the question and suggested while typing.</summary>
    public TSelf OneOf(params IEnumerable<TResult> answers)
    {
        ArgumentNullException.ThrowIfNull(answers);
        _only = [.. answers];
        if (_suggest is null) Suggest(_only.Select(TextOf));
        return (TSelf)this;
    }

    // ------------------------------------------------------------------ the answer

    /// <summary>Reads an answer from a text that is not empty.</summary>
    private protected abstract bool TryParse(string text, out TResult answer, out string problem);

    private protected abstract string TextOf(TResult answer);

    /// <summary>The answer when nothing is typed and there is no default.</summary>
    private protected abstract bool TryEmpty(out TResult answer, out string problem);

    private protected override string Aside
    {
        get
        {
            if (_only is null) return HasDefault ? TextOf(DefaultValue) : string.Empty;
            // The default is the one with the brackets, as in many command line tools.
            string start = HasDefault ? TextOf(DefaultValue) : string.Empty;
            return string.Join(" / ", _only.Select(TextOf).Select(text => HasDefault && text == start ? $"[{text}]" : text));
        }
    }

    private protected override bool TryRead(out TResult answer, out string problem)
    {
        if (string.IsNullOrWhiteSpace(Text) && HasDefault)
        {
            (answer, problem) = (DefaultValue, string.Empty);
            return true;
        }

        if (Text.Length == 0) return TryEmpty(out answer, out problem);
        if (_only is not null)
        {
            string typed = Text.Trim();
            int at = _only.FindIndex(only => string.Equals(TextOf(only), typed, StringComparison.OrdinalIgnoreCase));
            answer = at < 0 ? default! : _only[at];
            problem = at < 0 ? Said($"Please type one of these: {string.Join(", ", _only.Select(TextOf))}") : string.Empty;
            return at >= 0;
        }

        return TryParse(Text, out answer, out problem);
    }

    private protected override Row Describe(TResult answer, UiTheme theme) =>
        TextOf(answer) is { Length: > 0 } text ? RowKit.Of(RowKit.Clean(text), theme.AccentStyle.Bold(false)) : RowKit.Of(Said("(empty)"), theme.MutedStyle);

    private protected override void Clear()
    {
        base.Clear();
        _list.Close();
        ForgetHistory();
    }

    // ------------------------------------------------------------------ keys

    private protected override bool Use(ConsoleKeyInfo key)
    {
        bool plain = key.Modifiers == 0;
        switch (key.Key)
        {
            case ConsoleKey.Tab when plain || key.Modifiers == ConsoleModifiers.Shift: return Tab(plain ? 1 : -1);
            case ConsoleKey.RightArrow when plain && Editor.AtEnd && !Editor.IsMarked && _list.Ghost.Length > 0: return TakeBest();
            case ConsoleKey.UpArrow or ConsoleKey.DownArrow: return Turn(key.Key == ConsoleKey.UpArrow ? -1 : 1);
            case ConsoleKey.R when key.Modifiers == ConsoleModifiers.Control: return Search();
        }

        int before = Editor.Changes;
        if (!Editor.Press(key)) return false;
        _history?.Leave();
        // After a move of the cursor nobody waits for suggestions, and in a pasted text only for the ones behind its last letter.
        if (KeyBurst.IsPasted || (Editor.Changes == before && !IsSearching)) _list.Close();
        else FindSuggestions(all: false);
        return true;
    }

    private protected override void Pasted() => FindSuggestions(all: false);

    private void FindSuggestions(bool all)
    {
        if (IsSearching) _list.Find(Text, Text.Length, _old!, all: true, words: false);
        else if (!HasSuggestions || (Text.Length == 0 && !all)) _list.Close();
        else LookUp(_list, all);
    }

    /// <summary>Fills the list for the text and the place of the cursor. <paramref name="all"/>: also when nothing is typed at this place.</summary>
    private protected virtual void LookUp(SuggestList list, bool all) => list.Find(Text, CursorPosition, _suggest!(Text[..CursorPosition]), all);

    /// <summary>True when the shell of a program or the user of the library gave suggestions.</summary>
    private protected virtual bool HasSuggestions => _suggest is not null;

    /// <summary>
    /// Tab takes the only suggestion. With more of them it goes to the first one and then to the next ones, and the line shows it. When
    /// nothing is typed yet, it shows what is possible.
    /// </summary>
    private bool Tab(int by)
    {
        // In a form and beside other parts Tab goes to the next one, so there it takes the best one and does not go through the list.
        if (InForm || IsAmongOthers) return by > 0 && !_list.IsWalking && _list.Ghost.Length > 0 && TakeBest();
        if (_list.IsEmpty)
        {
            if (!HasSuggestions && !IsSearching) return false;
            FindSuggestions(all: true);
            if (_list.IsEmpty) return false;
            if (_list.IsOpen) return true;
        }

        bool only = !_list.IsOpen;
        Walk(_list.Move(by, around: true));
        if (only) _list.Close();
        return true;
    }

    private bool TakeBest()
    {
        Walk(_list.Move(1));
        _list.Close();
        return true;
    }

    /// <summary>A click takes a suggestion into the line.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (click.Item < 0) return base.Clicked(click);
        if (_list.GoTo(click.Item) is not { } line) return false;
        Walk(line);
        if (IsSearching) return EndSearch(takes: true);
        _list.Close();
        return true;
    }

    private void Walk((string Line, int Cursor) to)
    {
        string line = Clean(to.Line);
        Editor.Replace(line, line == to.Line ? to.Cursor : line.Length, joins: true);
        _history?.Leave();
    }

    /// <summary>The list is below the line and the older answers are above it.</summary>
    private bool Turn(int by)
    {
        if (!_list.IsWalking && by < 0 && !IsSearching && TurnHistory(by)) return true;
        if (_history?.IsOpen != true && (_list.IsOpen || (IsSearching && !_list.IsEmpty)))
        {
            Walk(_list.Move(by));
            return true;
        }

        return TurnHistory(by);
    }

    /// <summary>Esc leaves the list first and brings the typed text back.</summary>
    private protected override bool Escaped()
    {
        if (_list.IsWalking && !IsSearching)
        {
            Walk(_list.Leave());
            _list.Close();
            return true;
        }

        return EndSearch(takes: false);
    }

    /// <summary>While the user looks for an old answer, Enter takes it into the line and does not answer yet.</summary>
    private protected override bool NextPart() => EndSearch(takes: true);

    // ------------------------------------------------------------------ the picture

    /// <summary>The key that goes through the suggestions, for a window where nobody sees them come.</summary>
    private protected (string Key, string Text)[] SuggestionKeys => IsSpoken && HasSuggestions ? [("↑↓", "choose")] : [];

    private protected override string Ghost => IsSearching || UI.Plain ? string.Empty : _list.Ghost;

    private protected override string HowTo => _fixed is null || _only is not null ? string.Empty : SuggestList.InWords(_fixed);

    private protected override List<Row> Below(UiTheme theme, bool active, int room, int left)
    {
        var rows = new List<Row>();
        if (_preview is not null && Text.Length > 0 && _preview(Text) is { } shown)
        {
            if (shown is not StyledLine line) rows.AddRange(shown.RowsFor(room));
            else if (line.PlainText.Length > 0) rows.AddRange(TextLayout.Wrap(line.Row(theme, theme.MutedStyle), room));
        }

        if (!active || (UI.Plain && !IsSpoken)) return rows;
        if (IsSearching && _list.IsEmpty) rows.Add(RowKit.Of(RowKit.Shorten(Said($"No older answer has \"{Text}\""), room), theme.MutedStyle));
        else if (_list.IsOpen || IsSearching) rows.AddRange(UI.Plain ? _list.Say(theme, room) : _list.Rows(theme, room, left - rows.Count, this));
        if (IsSearching && KeysShown) rows.Add(PromptLook.Keys(room, string.Empty, theme, ("Enter", "take"), ("Ctrl+R", "older"), ("Esc", "back")));
        return rows;
    }
}
