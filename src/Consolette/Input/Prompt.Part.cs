namespace Consolette;

// A question as a part of a window that is shown the whole time: it gets the keys while it has the focus, and it never goes away.
public abstract partial class Prompt<TSelf, TResult> : IKeyTaker
{
    private Action<TResult>? _onAnswer;

    /// <summary>
    /// Calls the program when the user presses Enter while the question is a part of a window:
    /// <c>UI.FullScreen(() => new Select&lt;Page>("Pages").Items(pages).OnAnswer(Open))</c>. The question stays there and can be answered again.
    /// </summary>
    public TSelf OnAnswer(Action<TResult> answered)
    {
        _onAnswer = answered ?? throw new ArgumentNullException(nameof(answered));
        return (TSelf)this;
    }

    /// <summary>True while a letter belongs to a text, so it is not a key of the program.</summary>
    private protected virtual bool IsTyping => false;

    /// <summary>The keys for the last line of a window, without Enter.</summary>
    private protected virtual IEnumerable<(string Key, string Text)> PartKeys => [];

    /// <summary>The key that gives the answer to the program. It has a name only when somebody wants the answer.</summary>
    private protected virtual (string Key, string Text) AnswerKey => ("Enter", EnterDoes ?? "choose");

    /// <summary>True for a question that does something with Tab and gives it back when there is nothing more to do.</summary>
    private protected virtual bool TakesTab => false;

    /// <summary>Esc in a window takes the filter away. False when there is none.</summary>
    private protected virtual bool ShowsAll() => false;

    /// <summary>The user comes to this question with Tab.</summary>
    private protected virtual void Entered()
    {
    }

    /// <summary>True in a window with other parts.</summary>
    private protected bool IsAmongOthers { get; private set; }

    bool IKeyTaker.HasFocus
    {
        get => IsFocused;
        set
        {
            if (value && _focused == false) Entered();
            _focused = value;
        }
    }

    bool IKeyTaker.IsTyping => IsTyping;

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => _onAnswer is null ? PartKeys : [.. PartKeys, AnswerKey];

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key)
    {
        IQuestion question = this;
        bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        if (control && key.Key == ConsoleKey.C) return false;
        if (key.Key == ConsoleKey.Escape) return Escaped() || ShowsAll();
        if (key.Key == ConsoleKey.Tab && !TakesTab) return false; // it goes to the next part of the window
        if (Ends(key)) return TakeEnter();

        bool used = question.Handle(key);
        TakeOutside()?.Invoke();
        TakeWork()?.Invoke();
        if (_stage == PromptStage.Cancelled) // a table closes with q, but here it is a part of the window
        {
            _stage = PromptStage.Open;
            return false;
        }

        if (!AnswersNow) return used;
        AnswersNow = false;
        TakeEnter();
        return true;
    }

    /// <summary>Enter goes to the next part of the question or answers. Returns false when nobody wants the answer.</summary>
    private bool TakeEnter()
    {
        if (NextPart()) return true;
        Enter();
        if (_stage == PromptStage.Checking) ((IQuestion)this).EndCheck(CheckSlowly(_answer!, CancellationToken.None)?.GetAwaiter().GetResult());
        if (_stage != PromptStage.Done) return true; // a form goes to its next field, a wrong answer gets a message
        _stage = PromptStage.Open;
        _onAnswer?.Invoke(_answer!);
        return _onAnswer is not null;
    }

    // In an area of a window a list scrolls.
    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        _limit = Math.Max(1, height);
        try
        {
            return Layout(width, theme);
        }
        finally
        {
            _limit = int.MaxValue;
        }
    }
}

public abstract partial class ListPrompt<TSelf, T, TResult>
{
    private protected override bool IsTyping => ShowsField || _filter.Text.Length > 0;

    private protected override bool ShowsAll()
    {
        if (_filter.Text.Length == 0) return false;
        _filter.Set(string.Empty);
        FilterChanged();
        return true;
    }

    private protected override IEnumerable<(string Key, string Text)> PartKeys =>
        KeysFor("↑↓").Where(key => key.Key is not ("Enter" or "Esc")).Append(("Esc", "show all")).Where(key => key.Item1 != "Esc" || _filter.Text.Length > 0);
}

public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private protected override bool IsTyping => _filtering || Data.FilterText.Length > 0;

    private protected override IEnumerable<(string Key, string Text)> PartKeys =>
        LineKeys.Where(key => key.Key is not ("q" or "Enter" or "?") && (key.Key != "Esc" || IsTyping));
}

public abstract partial class CustomPrompt<T>
{
    private protected override bool IsTyping => true;

    private protected override IEnumerable<(string Key, string Text)> PartKeys => Keys;
}

public abstract partial class WordPrompt<TSelf, TResult>
{
    private protected override bool TakesTab => true; // it takes a suggestion
}

public abstract partial class FormPrompt<TSelf, TResult>
{
    private bool _wasLeft;

    private protected override bool TakesTab => true;

    private protected override void Entered()
    {
        if (_wasLeft) ((IInnerForm)this).GoToEnd(last: false);
        _wasLeft = false;
    }

    private protected override bool IsTyping => FocusedField is IKeyTaker { IsTyping: true };

    private protected override IEnumerable<(string Key, string Text)> PartKeys => [("Tab", "next field")];

    private protected override (string Key, string Text) AnswerKey => ("Enter", OnButton ? "send" : FocusedField?.Inner.EnterDoes ?? "next");
}

public sealed partial class TextArea
{
    private protected override (string Key, string Text) AnswerKey => ("Ctrl+D", "done"); // Enter is a new line
}
