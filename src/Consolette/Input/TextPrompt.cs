namespace Consolette;

/// <summary>
/// The base of every question that is answered by typing. All keys of a shell work: arrows, Home, End, jumps over words,
/// Ctrl+A/E/U/K/W/Y, Delete, and pasting. A text that is longer than the window scrolls.
/// </summary>
public abstract class TextPrompt<TSelf, TResult> : Prompt<TSelf, TResult> where TSelf : TextPrompt<TSelf, TResult>
{
    private string _placeholder = string.Empty, _start = string.Empty;

    private protected TextPrompt(StyledLine? label, IInputReader? reader) : base(label, reader)
    {
    }

    private protected LineEditor Editor { get; } = new();

    /// <summary>The texts of <see cref="StartWith"/> and <see cref="Placeholder"/>.</summary>
    private protected (string Start, string Example) Given => (_start, _placeholder);

    /// <summary>Makes a text of the program or of a pipe fit into the field.</summary>
    private protected virtual string Clean(string text) => text;

    /// <summary>What is typed now.</summary>
    public string Text => Editor.Text;

    /// <summary>The place of the cursor in <see cref="Text"/>.</summary>
    public int CursorPosition => Editor.Cursor;

    /// <summary>Shows a quiet example as long as nothing is typed.</summary>
    public TSelf Placeholder(string text)
    {
        _placeholder = Clean(text ?? string.Empty);
        return (TSelf)this;
    }

    /// <summary>Starts with a text that the user can change.</summary>
    public TSelf StartWith(string text)
    {
        _start = Clean(text ?? string.Empty);
        Editor.Set(_start);
        return (TSelf)this;
    }

    /// <summary>Sets the largest number of characters.</summary>
    public TSelf MaxLength(int characters)
    {
        Editor.MaxLength = Math.Max(1, characters);
        return (TSelf)this;
    }

    /// <summary>Shown instead of every character, or null.</summary>
    private protected virtual string? MaskText => null;

    /// <summary>The quiet rest of the best suggestion.</summary>
    private protected virtual string Ghost => string.Empty;

    /// <summary>Text that stands behind the field, for example a unit.</summary>
    private protected virtual string Behind => string.Empty;

    private protected override bool Use(ConsoleKeyInfo key) => Editor.Press(key);

    private protected override string? ReadLine(string line)
    {
        Editor.Set(Clean(line));
        return null;
    }

    private protected override void Clear() => Editor.Set(_start);

    private protected override PromptParts Inside(UiTheme theme, bool active) => With(theme, field: room => Field(theme, active, room), typed: true);

    private protected Row Field(UiTheme theme, bool active, int room)
    {
        string behind = Behind.Length > 0 && Behind.Length + 6 < room ? " " + Behind : string.Empty;
        string after = Editor.Text.Length == 0 ? _placeholder.Length == 0 && InForm && !UI.Plain ? Hint : _placeholder : active ? Ghost : string.Empty;
        Row row = Editor.Show(room - CharacterWidth.Width(behind), active, theme.TextStyle, theme.MutedStyle, theme.TextStyle.WithReverse(true), after, MaskText);
        return row.Put(behind, theme.MutedStyle);
    }
}

/// <summary>The base of the text questions that can help the user: suggestions, a history and fixed answers.</summary>
public abstract class WordPrompt<TSelf, TResult> : TextPrompt<TSelf, TResult> where TSelf : WordPrompt<TSelf, TResult>
{
    private Func<string, IEnumerable<string>>? _suggest;
    private List<TResult>? _only;
    private IList<string>? _history;
    private string _draft = string.Empty;
    private int _past = -1, _match;

    private protected WordPrompt(StyledLine? label, IInputReader? reader) : base(label, reader)
    {
    }

    /// <summary>Suggests how the text could go on. Tab or the right arrow takes the suggestion, up and down show other ones.</summary>
    public TSelf Suggest(params IEnumerable<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        List<string> all = [.. texts];
        return Suggest(_ => all);
    }

    /// <summary>Suggests texts that depend on what is typed, for example the files of a folder.</summary>
    public TSelf Suggest(Func<string, IEnumerable<string>> texts)
    {
        _suggest = texts ?? throw new ArgumentNullException(nameof(texts));
        return (TSelf)this;
    }

    /// <summary>Up and down bring back the older answers. The new answer is added to the end of the list.</summary>
    public TSelf History(IList<string> answers)
    {
        _history = answers ?? throw new ArgumentNullException(nameof(answers));
        return (TSelf)this;
    }

    /// <summary>Allows only these answers. They are shown behind the question and suggested while typing.</summary>
    public TSelf OneOf(params IEnumerable<TResult> answers)
    {
        ArgumentNullException.ThrowIfNull(answers);
        _only = [.. answers];
        _suggest ??= _ => _only.Select(TextOf);
        return (TSelf)this;
    }

    /// <summary>Reads an answer from a text that is not empty.</summary>
    private protected abstract bool TryParse(string text, out TResult answer, out string problem);

    private protected abstract string TextOf(TResult answer);

    /// <summary>The answer when nothing is typed and there is no default.</summary>
    private protected abstract bool TryEmpty(out TResult answer, out string problem);

    private protected override string Hint
    {
        get
        {
            if (_only is null) return HasDefault ? TextOf(DefaultValue) : string.Empty;
            // The default is the one with the brackets, as in many command line tools.
            string start = HasDefault ? TextOf(DefaultValue) : string.Empty;
            return string.Join(" / ", _only.Select(TextOf).Select(text => HasDefault && text == start ? $"[{text}]" : text));
        }
    }

    private protected override string Ghost => Match() is { } match ? match[Text.Length..] : string.Empty;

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
            problem = at < 0 ? $"Please type one of these: {string.Join(", ", _only.Select(TextOf))}" : string.Empty;
            return at >= 0;
        }

        return TryParse(Text, out answer, out problem);
    }

    private protected override Row Describe(TResult answer, UiTheme theme) =>
        TextOf(answer) is { Length: > 0 } text ? RowKit.Of(RowKit.Clean(text), theme.AccentStyle.WithBold(false)) : RowKit.Of("(empty)", theme.MutedStyle);

    private protected override void Finished(TResult answer)
    {
        string text = TextOf(answer);
        if (_history is not null && text.Length > 0 && _history.LastOrDefault() != text) _history.Add(text);
    }

    private protected override void Clear()
    {
        base.Clear();
        (_past, _match, _draft) = (-1, 0, string.Empty);
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if ((key.Key == ConsoleKey.Tab && key.Modifiers == 0) || (key.Key == ConsoleKey.RightArrow && Editor.AtEnd))
        {
            if (Match() is not { } match) return false;
            Editor.Set(match);
            _match = 0;
            return true;
        }

        if (key.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow) return Turn(key.Key == ConsoleKey.UpArrow ? -1 : 1);
        if (!Editor.Press(key)) return false;
        (_past, _match) = (-1, 0);
        return true;
    }

    /// <summary>The suggestions that go on from the typed text.</summary>
    private List<string> Matches() => Text.Length == 0 || !Editor.AtEnd || _suggest is null ? [] :
        [.. _suggest(Text).Where(text => text.Length > Text.Length && text.StartsWith(Text, StringComparison.OrdinalIgnoreCase)).Distinct().Take(200)];

    private string? Match() => Matches() is { Count: > 0 } all ? all[_match % all.Count] : null;

    private bool Turn(int direction)
    {
        if (_past < 0 && Matches().Count is > 1 and var count)
        {
            _match = (_match + direction + count) % count;
            return true;
        }

        if (_history is not { Count: > 0 } history) return false;
        if (_past < 0)
        {
            if (direction > 0) return false;
            (_draft, _past) = (Text, history.Count);
        }

        int next = _past + direction;
        if (next < 0) return true;
        _past = next >= history.Count ? -1 : next;
        Editor.Set(_past < 0 ? _draft : history[_past]);
        return true;
    }
}
