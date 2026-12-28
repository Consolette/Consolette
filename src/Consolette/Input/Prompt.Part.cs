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

    /// <summary>The question without its mark, for a pipe.</summary>
    private protected List<Row> LabelRows(int width, UiTheme theme) => IsBare ? [] : TextLayout.Wrap(PlainLabel(theme), width);

    /// <summary>True for Backspace in a filter without a text: it ends the filter like Esc.</summary>
    private protected virtual bool LeavesFilter(ConsoleKeyInfo key) => false;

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
        if (key.Key == ConsoleKey.Escape || LeavesFilter(key)) return Escaped() || ShowsAll();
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

/// <summary>A list that typing filters. Where letters are keys of the program, "/" begins the filter.</summary>
internal interface IFilteredByTyping
{
    /// <summary>From now on letters are typed, until Esc. False when this list has no filter, or shows its field already.</summary>
    bool BeginFilter();
}

public abstract partial class ListPrompt<TSelf, T, TResult> : IFilteredByTyping
{
    private bool _slash; // the user has begun the filter with "/"

    bool IFilteredByTyping.BeginFilter()
    {
        if (ShowsField || !TypingFilters || !TakesText) return false;
        return _slash = true;
    }

    private protected override bool IsTyping => ShowsField || _filter.Text.Length > 0;

    private protected override bool LeavesFilter(ConsoleKeyInfo key) => _slash && key.Key == ConsoleKey.Backspace && _filter.Text.Length == 0;

    private protected override bool ShowsAll()
    {
        if (!_slash && _filter.Text.Length == 0) return false;
        _slash = false;
        _filter.Set(string.Empty);
        FilterChanged();
        return true;
    }

    private protected override IEnumerable<(string Key, string Text)> PartKeys =>
        KeysFor("↑↓").Where(key => key.Key is not ("Enter" or "Esc")).Append(("Esc", "show all")).Where(key => key.Item1 != "Esc" || _slash || _filter.Text.Length > 0);

    private protected override List<Row> Layout(int width, UiTheme theme) => UiScreen.IsForPipe && !UI.Plain ? Printed(width, theme) : base.Layout(width, theme);

    /// <summary>The question and all items for a pipe. Nobody moves there, so there is no pointer and no bar.</summary>
    private List<Row> Printed(int width, UiTheme theme)
    {
        Build();
        MeasureNames();
        SelectStyle look = ListLook with { Filled = false, Rest = string.Empty };
        int inner = Math.Max(1, width - 2);
        (int names, int second) = Share(inner, _nameWidth, _describedWidth);
        bool beside = second > 0 && inner - names - 2 >= Math.Min(second, 16);
        List<Row> rows = LabelRows(width, theme);
        rows.AddRange(_view.Count == 0 ? EmptyRows(theme, width) : _view.Select(node => ItemRow(theme, look, node, 2, names, beside, width)));
        return rows;
    }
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
