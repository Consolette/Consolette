namespace Consolette;

// A question as a part of a window that is shown the whole time: it gets the keys while it has the focus, and it never goes away.
public abstract partial class Prompt<TSelf, TResult> : IKeyTaker
{
    private Action<TResult>? _onAnswer;
    private string _answerName = string.Empty;

    /// <summary>
    /// Calls the program when the user presses Enter while the question is a part of a window:
    /// <c>UI.FullScreen(() => new Select&lt;Page>("Pages").Items(pages).OnAnswer(Open, "open"))</c>. The question stays there and can be answered again.
    /// With <paramref name="what"/> the last line of the window says "Enter open".
    /// </summary>
    public TSelf OnAnswer(Action<TResult> answered, StyledLine? what = null)
    {
        _onAnswer = answered ?? throw new ArgumentNullException(nameof(answered));
        _answerName = what.Or(string.Empty);
        return (TSelf)this;
    }

    /// <summary>
    /// True in a window of <see cref="UI.Plain"/>. The keys work there, so the question says what it shows now. Everywhere else it says how to answer with a
    /// line of text.
    /// </summary>
    private protected bool IsSpoken { get; private set; }

    /// <summary>The value in words, for a question that shows it as a drawing everywhere else.</summary>
    private protected virtual Row Told(UiTheme theme) => ((IQuestion)this).Summary(theme);

    /// <summary>
    /// Why the last key has done nothing, for a question that says it in front of the names of its keys. Where it does not name them it stands below.
    /// </summary>
    private protected virtual string Warning => string.Empty;

    PromptParts IQuestion.Inside(UiTheme theme, bool active)
    {
        IsSpoken = UI.Plain && UiScreen.IsSpoken;
        return Inside(theme, active);
    }

    List<Row> IQuestion.Inside(int width, int height, UiTheme theme) => height == int.MaxValue ? Layout(width, theme) : Layout(width, height, theme);

    /// <summary>True while a letter belongs to a text, so it is not a key of the program.</summary>
    private protected virtual bool IsTyping => false;

    /// <summary>
    /// The keys for the last line of a window. In a narrow one the last names are left out, so a question with many keys has Enter at its usual place here.
    /// </summary>
    private protected virtual IEnumerable<(string Key, string Text)> PartKeys => [];

    /// <summary>The key that gives the answer to the program, for a question that does not name it in <see cref="PartKeys"/>.</summary>
    private protected virtual (string Key, string Text) AnswerKey => ("Enter", EnterDoes ?? "choose");

    /// <summary>False while Enter does something of the question itself, such as to sort a table. Then <see cref="PartKeys"/> says what.</summary>
    private protected virtual bool EnterAnswers => true;

    /// <summary>True for a question that does something with Tab and gives it back when there is nothing more to do.</summary>
    private protected virtual bool TakesTab => false;

    /// <summary>Esc in a window takes away what was typed to find something, such as a filter. False when there is nothing.</summary>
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
            if (!value) Marking?.Unmark(); // nobody would see it any more
            _focused = value;
        }
    }

    bool IKeyTaker.IsTyping => IsTyping;

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys
    {
        get
        {
            if (Marking?.MarkKeys is { Length: > 0 } marked) return marked;
            (string Key, string Text) answer = AnswerKey;
            (string Key, string Text)[] keys = [.. PartKeys];
            // Nobody guesses which key moves a slider or turns a switch. A list has named it already.
            keys = [.. Array.FindAll(ChangesWith, change => !Array.Exists(keys, key => key.Key == change.Key)), .. keys];
            int at = Array.FindIndex(keys, key => key.Key == answer.Key);
            if (_onAnswer is null && EnterAnswers) return keys.Where((_, i) => i != at); // nobody wants the answer
            if (at < 0)
            {
                at = Array.FindIndex(keys, key => key.Key == "Esc"); // the way out is the last one
                if (at < 0) at = keys.Length;
                keys = [.. keys[..at], answer, .. keys[at..]];
            }

            if (_answerName.Length > 0 && EnterAnswers) keys[at].Text = _answerName;
            return keys;
        }
    }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key)
    {
        EndPaste();
        IQuestion question = this;
        bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        if (control && key.Key == ConsoleKey.C) return Marking?.Copies() == true;
        // What was typed to find something goes first, before a dialog presses its last button.
        if (key.Key == ConsoleKey.Escape || LeavesFilter(key)) return Marking?.Unmark() == true || ShowsAll() || (Escaped() && GiveAnswer());
        if (key.Key == ConsoleKey.Tab && !TakesTab) return false; // it goes to the next part of the window
        if (Ends(key)) return TakeEnter();

        bool used = question.Handle(key);
        DoWork();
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

    bool IKeyTaker.TakeClick(UiClick click)
    {
        bool used = ((IQuestion)this).Click(click, null);
        DoWork();
        return used;
    }

    private void DoWork()
    {
        if (TakeOutside() is { } outside)
        {
            using (UI.Pause()) outside(); // the window goes away for it
        }

        DoOwn();
    }

    /// <summary>Opens the menu that the last key or click wants, and does the work of the program for it.</summary>
    private void DoOwn()
    {
        TakeMenu()?.Invoke();
        TakeWork()?.Invoke();
    }

    private Func<bool>? _enter; // what Enter does while a click is used

    bool IQuestion.Click(UiClick click, Func<bool>? enter)
    {
        if (_stage != PromptStage.Open) return false;
        EndPaste();
        if (click.MenuAt is not null) return MenuClicked(click);
        (Func<bool>? before, bool refused, string problem) = (_enter, _refused, _problem);
        (_enter, _refused, _problem) = (enter, false, string.Empty);
        try
        {
            if (!Clicked(click))
            {
                (_refused, _problem) = (refused, problem);
                return false;
            }

            EndNote();
            if (AnswersNow)
            {
                AnswersNow = false;
                TakeEnter();
            }
            else if (refused && !_refused && _stage == PromptStage.Open && ChecksWhileTyping)
            {
                _problem = Check(out _) ?? string.Empty;
                _refused = _problem.Length > 0;
            }

            return true;
        }
        finally
        {
            _enter = before;
        }
    }

    bool IQuestion.Drag(MarkDrag drag)
    {
        if (_stage != PromptStage.Open || !Dragged(drag)) return false;
        EndNote();
        return true;
    }

    /// <summary>What was said about copied things goes with the next key, click or mark.</summary>
    private void EndNote()
    {
        if (Marking is { } marking) marking.Note = string.Empty;
    }

    void IQuestion.Hover(UiClick click) => Hovered(click);

    bool IQuestion.IsMenu => IsMenu;

    bool IQuestion.HasMenu => HasMenu;

    bool IQuestion.Offers(UiClick click) => _stage == PromptStage.Open && Offers(click);

    Action? IQuestion.TakeMenu() => TakeMenu();

    bool IQuestion.Holds(IKeyTaker part) => Holds(part);

    int IQuestion.WheelSteps => WheelSteps;

    /// <summary>Uses a click on something that the question has marked in its picture. False when it means nothing here.</summary>
    private protected virtual bool Clicked(UiClick click) => !click.IsBehind && ClickMap.KeyOf(click.Item) is { } key && Use(key);

    /// <summary>Uses a movement with the button down, for a question in which something can be marked. False when nothing has changed.</summary>
    private protected virtual bool Dragged(MarkDrag drag) => false;

    /// <summary>Uses a movement without a button, for a question that shows what is below the pointer.</summary>
    private protected virtual void Hovered(UiClick click)
    {
    }

    private protected virtual bool IsMenu => false;

    private protected virtual bool HasMenu => false;

    /// <summary>True when what was hit has a menu.</summary>
    private protected virtual bool Offers(UiClick click) => false;

    /// <summary>Goes to what was hit and lets <see cref="TakeMenu"/> open its menu. False when it has none.</summary>
    private protected virtual bool MenuClicked(UiClick click) => false;

    /// <summary>What opens the menu that the last key or click wants, given out once, or null.</summary>
    private protected virtual Action? TakeMenu() => null;

    /// <summary>True when this part is a question inside of this one.</summary>
    private protected virtual bool Holds(IKeyTaker part) => false;

    /// <summary>How many times one turn of the wheel presses an arrow. Where a list or a text scrolls it is 3.</summary>
    private protected virtual int WheelSteps => 1;

    /// <summary>Does what the key Enter does now, for a question that does not always answer with it.</summary>
    private protected bool PressEnter() => _enter is { } enter ? enter() : ((IKeyTaker)this).TakeKey(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));

    /// <summary>Enter goes to the next part of the question or answers. Returns false when nobody wants the answer.</summary>
    private protected bool TakeEnter()
    {
        if (_enter is { } enter) return enter();
        if (NextPart()) return true;
        Enter();
        return GiveAnswer();
    }

    /// <summary>Gives the answer to the program, as soon as there is one. Returns false when nobody wants it.</summary>
    private bool GiveAnswer()
    {
        if (_stage == PromptStage.Checking) ((IQuestion)this).EndCheck(CheckSlowly(_answer!, CancellationToken.None)?.GetAwaiter().GetResult());
        if (_stage != PromptStage.Done) return true; // a form goes to its next field, a wrong answer gets a message
        Reopen();
        _onAnswer?.Invoke(_answer!);
        return _onAnswer is not null;
    }

    /// <summary>True while the question is drawn into an area of a window that belongs to it alone.</summary>
    private protected bool HasArea { get; private set; }

    // In an area of a window a list scrolls.
    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        (_limit, HasArea) = (Math.Max(1, height), true);
        try
        {
            return Layout(width, theme);
        }
        finally
        {
            (_limit, HasArea) = (int.MaxValue, false);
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
    private Node[] _clickable = []; // the items of the last picture: a list can be loaded again between a picture and a click

    /// <summary>The item goes under the cursor. In a list with check marks it is switched, a branch opens or closes, and two quick clicks answer.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (_filter.Click(click)) return true;
        if (HitBy(click) is not { } node) return false;
        Node? before = _at;
        _at = node;
        _numberTyped = 0;
        Moved(before);
        if (Checks(node))
        {
            Take(node);
            return true;
        }

        if (EnterOpens) return Unfold(node, !node.IsUnfolded);
        return click.IsDouble || OneClickTakes ? TakeEnter() || node != before : node != before;
    }

    /// <summary>The item that was hit, as long as the cursor can go there.</summary>
    private protected Node? HitBy(UiClick click)
    {
        Build();
        return click.Item >= 0 && click.Item < _clickable.Length && _clickable[click.Item] is var node && _view.Contains(node) && CanStand(node) ? node : null;
    }

    /// <summary>True for an item that a click switches on and off.</summary>
    private protected virtual bool Checks(Node node) => IsMulti;

    /// <summary>True for a list that works like a menu.</summary>
    private protected virtual bool OneClickTakes => false;

    private protected override int WheelSteps => 3;

    /// <summary>The question that shows this list as a part of its own picture and gives it the clicks, or null.</summary>
    internal IKeyTaker? Owner { get; set; }

    /// <summary>True when the items of this picture can be clicked. The item of a mark is its place in the visible ones.</summary>
    private protected bool BeginClicks()
    {
        if (!UiScreen.TakesClicks(Owner ?? this)) return false;
        _clickable = [.. _view];
        return true;
    }

    /// <summary>Marks the rows of an item from this one on, when the window wants clicks.</summary>
    private void Clickable(List<Row> rows, int from, int item)
    {
        for (int i = from; i < rows.Count; i++) rows[i] = ClickMap.Mark(rows[i], Owner ?? this, item);
    }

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

    private protected override bool EnterAnswers => !EnterOpens;

    private protected override IEnumerable<(string Key, string Text)> PartKeys =>
        KeysFor("↑↓").Where(key => key.Key != "Esc").Append(("Esc", "show all")).Where(key => key.Item1 != "Esc" || _slash || _filter.Text.Length > 0);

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
    private protected override bool IsTyping => _whole is IKeyTaker text ? text.IsTyping : _filtering || Data.FilterText.Length > 0;

    private protected override bool EnterAnswers => _whole is null && !_inHead && (!_filtering || TakesWhileFiltering);

    private protected override (string Key, string Text) AnswerKey => _whole is null ? base.AnswerKey : ("Esc", "back"); // nothing is taken there

    private protected override IEnumerable<(string Key, string Text)> PartKeys => _whole is IKeyTaker text ? WholeKeys(text)
        : LineKeysIn(Seen).Where(key => key.Key is not ("q" or "?") && (key.Key != "Esc" || IsTyping || ClosesDetails)).Append(("Shift+↑↓", "mark"));

    private (string Key, string Text)[] WholeKeys(IKeyTaker text)
    {
        (string Key, string Text)[] keys = [.. text.Keys];
        return keys.Any(key => key.Key == "Esc") ? keys : [.. keys, ("Esc", "back"), .. OwnNames];
    }
}

public abstract partial class CustomPrompt<T>
{
    private protected override bool IsTyping => true;

    private protected override IEnumerable<(string Key, string Text)> PartKeys => Keys;
}

public abstract partial class WordPrompt<TSelf, TResult>
{
    private protected override bool TakesTab => true; // it takes a suggestion

    private protected override IEnumerable<(string Key, string Text)> PartKeys => SuggestionKeys;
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

    private protected override IEnumerable<(string Key, string Text)> PartKeys =>
        [("Tab", "next"), .. FocusedField is IKeyTaker here ? here.Keys.Where(key => key.Key == "Esc") : []];

    // Esc is for the field first: its filter goes away, and not the whole window with all answers.
    private protected override bool ShowsAll()
    {
        bool isUsed = FocusedField is IKeyTaker field && field.TakeKey(KeyCodes.Escape);
        _isOld |= isUsed;
        return isUsed;
    }

    private protected override bool EnterAnswers => Sends;

    private protected override (string Key, string Text) AnswerKey => ("Enter", WhatEnterDoes);
}

public abstract partial class DatePrompt<TSelf, TResult>
{
    // Everybody sees in a calendar what the arrows do. Who does not see it hears it.
    private protected override IEnumerable<(string Key, string Text)> PartKeys
    {
        get
        {
            (string, string)[] keys = IsSpoken ? [("←→", "day"), ("↑↓", "week"), ("PgUp/PgDn", "month"), ("0-9", "type")] : [];
            return IsTyping ? [.. keys, ("Esc", "back")] : keys;
        }
    }

    private protected override bool ShowsAll()
    {
        if (!IsTyping) return false;
        _typed.Set(string.Empty);
        Typed();
        return true;
    }
}

public sealed partial class ColorPicker
{
    private protected override IEnumerable<(string Key, string Text)> PartKeys => IsTyping ? [("Esc", "back")] : [];

    private protected override bool ShowsAll()
    {
        if (!IsTyping) return false;
        _typed.Set(string.Empty);
        return true;
    }
}

public sealed partial class Dialog
{
    private bool _wasLeft;

    /// <summary>The form while it has the cursor. It gets its keys through the dialog.</summary>
    private IKeyTaker? InnerPart => _inForm ? (IKeyTaker)_form!.Inner : null;

    private protected override bool IsTyping => InnerPart?.IsTyping == true;

    private protected override bool TakesTab => _form is not null;

    private protected override bool EnterAnswers => !_inForm;

    private protected override bool ShowsAll() => InnerPart?.TakeKey(KeyCodes.Escape) == true;

    private protected override IEnumerable<(string Key, string Text)> PartKeys
    {
        get
        {
            List<(string Key, string Text)> keys = InnerPart is { } form ? [.. form.Keys.Where(key => key.Key != "Enter")] : [];
            if (Way >= 0 && !keys.Exists(key => key.Key == "Esc")) keys.Add(("Esc", Buttons[Way].Text));
            return keys;
        }
    }

    private protected override void Entered()
    {
        if (_wasLeft) ToForm(last: false);
        _wasLeft = false;
    }
}

public sealed partial class TextArea
{
    private protected override IEnumerable<(string Key, string Text)> PartKeys => _enterSends ? [AnswerKey, NewLineKey] : [];

    private protected override (string Key, string Text) AnswerKey => _enterSends ? ("Enter", "send") : ("Ctrl+D", "done"); // there Enter is a new line
}
