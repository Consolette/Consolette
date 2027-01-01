namespace Consolette;

/// <summary>What a dialog needs from the form that stands in it.</summary>
internal interface IInnerForm : IFormInput
{
    /// <summary>The form stands in a dialog, whose buttons end it: it has no button of its own, and Tab leaves it at both ends.</summary>
    bool IsInDialog { get; set; }

    /// <summary>Goes to the first or to the last field, for a dialog that comes back.</summary>
    void GoToEnd(bool last);

    /// <summary>Enter in a dialog: goes to the next field or page. False when this was the last one.</summary>
    bool Next();

    /// <summary>Checks every field. The first one with a problem gets the cursor.</summary>
    bool CheckAll();
}

/// <summary>
/// The base of <see cref="Form"/> and <see cref="Form{T}"/>: several questions on one screen or on several pages. Tab and the arrows go
/// from field to field, Enter goes on, and the button at the end checks everything.
/// </summary>
public abstract partial class FormPrompt<TSelf, TResult> : Prompt<TSelf, TResult>, IInnerForm where TSelf : FormPrompt<TSelf, TResult>
{
    /// <summary>A question with its name, or a component that is only shown.</summary>
    private sealed class Field(string name, IFormInput? input, UiComponent? shown)
    {
        public string Name => name;

        public IFormInput? Input => input;

        public UiComponent? Shown => shown;

        public IQuestion Question => input!.Inner;

        public Func<FormAnswers, bool>? When { get; set; }

        /// <summary>Gives a list its items for these answers. True when they are new.</summary>
        public Func<FormAnswers, bool>? Refill { get; init; }

        public bool IsHidden { get; set; }

        public bool WasUsed { get; set; }

        /// <summary>A question that the user sees, on its page.</summary>
        public bool IsAsked => input is not null && !IsHidden;
    }

    private readonly List<FormPage> _pages = [new FormPage(null)];
    private Field? _slow;
    private string? _submit; // empty: "Submit" in the language of the library

    private protected FormPrompt(StyledLine? title, IInputReader? reader) : base(title, reader) => _submit = title is null ? null : string.Empty;

    // ------------------------------------------------------------------ fields

    /// <summary>Shows a component between the fields, for example a line of text or a picture.</summary>
    public TSelf Show(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return Put(new Field(string.Empty, null, component));
    }

    /// <summary>Sets the text of the button.</summary>
    public TSelf Submit(StyledLine text)
    {
        _submit = text.Or(string.Empty);
        return (TSelf)this;
    }

    /// <summary>Adds a question. <paramref name="refill"/> gives a list its items for the answers so far.</summary>
    private protected TSelf Put(string name, IFormInput question, Func<FormAnswers, bool>? refill = null)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (HasField(name)) throw new ArgumentException($"The form already has a field \"{name}\".", nameof(name));
        question.Inner.InForm = true;
        question.Inner.Reopen(); // it can have been asked before
        question.Blur();
        _depends |= refill is not null;
        return Put(new Field(name, question, null) { Refill = refill });
    }

    private TSelf Put(Field field)
    {
        _pages[^1].Fields.Add(field);
        _isOld = true;
        return (TSelf)this;
    }

    private protected static TList Filled<TList, T, TOne>(ListPrompt<TList, T, TOne> list, Func<T, StyledLine>? show) where TList : ListPrompt<TList, T, TOne> =>
        show is null ? (TList)list : list.Show(show);

    /// <summary>Gives a list its items again when the answers that they depend on have changed.</summary>
    private protected static Func<FormAnswers, bool> Items<TList, T, TOne>(ListPrompt<TList, T, TOne> list, Func<FormAnswers, IEnumerable<T>> items)
        where TList : ListPrompt<TList, T, TOne>
    {
        ArgumentNullException.ThrowIfNull(items);
        var now = new FromAnswers<List<T>>(answers => [.. items(answers) ?? []]);
        return answers =>
        {
            bool isNew = now.Renew(answers);
            if (isNew) list.Exchange(now.Value);
            return isNew;
        };
    }

    private protected bool HasField(string name) =>
        _pages.Exists(page => page.Fields.Exists(field => field.Input is not null && string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase)));

    private protected bool HasFields => _pages.Exists(page => page.Fields.Count > 0);

    private protected IEnumerable<string> AnsweredNames => Asked().Select(one => one.Name);

    /// <summary>All questions, also the hidden ones.</summary>
    private IEnumerable<Field> All => _pages.SelectMany(page => page.Fields).Where(one => one.Input is not null);

    /// <summary>The questions that need an answer, on all pages.</summary>
    private List<Field> Asked()
    {
        Renew();
        return [.. All.Where(field => !field.IsHidden)];
    }

    // ------------------------------------------------------------------ state

    /// <summary>The questions that the user sees now. With <see cref="Page"/> these are the ones of one page.</summary>
    public IReadOnlyList<IFormInput> Fields => [.. Stops.Select(one => one.Input!)];

    /// <summary>The number of the field with the cursor. It is the number of fields when the button has the cursor.</summary>
    public int FocusedFieldIndex
    {
        get
        {
            Renew();
            return _at;
        }
    }

    /// <summary>The field with the cursor, or null when the button has it.</summary>
    public IFormInput? FocusedField => Here?.Input;

    private protected override (string Key, string What)[] ChangesWith => Here?.Question.ChangesWith ?? [];

    /// <summary>Puts the cursor into the field with this name, also on another page.</summary>
    public TSelf FocusOn(string name)
    {
        if (Asked().Find(field => string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase)) is { } field) GoTo(field);
        return (TSelf)this;
    }

    bool IInnerForm.IsInDialog { get => _isInDialog; set => _isInDialog = value; }

    private bool _isInDialog;

    private bool HasButton => (_submit is not null || _pages.Count > 1) && !_isInDialog;

    private bool OnButton => HasButton && _at == Stops.Count;

    /// <summary>The fields of this page and the button.</summary>
    private int Places => Stops.Count + (HasButton ? 1 : 0);

    // ------------------------------------------------------------------ keys

    private protected override bool Ends(ConsoleKeyInfo key) => Here is { } field ? field.Question.Ends(key) : base.Ends(key);

    private protected override bool TakesLines => All.Any(one => one.Question.TakesLines);

    private protected override IMarking? Marking => Here?.Question.Marking;

    private protected override Action? TakeOutside() => Changed(Here?.Question.TakeOutside());

    private protected override Action? TakeMenu() => Changed(Here?.Question.TakeMenu());

    private protected override Action? TakeWork() => Changed(Here?.Question.TakeWork());

    private Action? Changed(Action? work)
    {
        if (work is not null) _isOld = true;
        return work;
    }

    private protected override bool Proceed(bool now)
    {
        bool works = false;
        foreach (Field field in All) works |= field.Question.Proceed(now);
        return works;
    }

    private protected override void StopWork()
    {
        foreach (Field field in All) field.Question.StopWork();
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (Places == 0) return false;
        Field? field = Here;
        bool back = key.Key == ConsoleKey.Tab && (key.Modifiers & ConsoleModifiers.Shift) != 0;
        if (field is not null && !back && field.Question.Handle(key))
        {
            (field.WasUsed, _isOld) = (true, true);
            return true;
        }

        int step = key.Key switch
        {
            ConsoleKey.Tab => back ? -1 : 1,
            ConsoleKey.DownArrow => 1,
            ConsoleKey.UpArrow => -1,
            _ => 0,
        };
        if (step == 0) return false;
        // A field that was changed says at once when something is wrong, but it does not hold the user back.
        if (field is { WasUsed: true }) field.Question.Accept(finish: false);
        int next = _at + step;
        if (back && next < 0 && PageBeside(-1) is { } before)
        {
            TurnTo(before, last: true);
            return true;
        }

        // Beside other parts of a dialog or a window, Tab leaves the form at its ends.
        if ((_isInDialog || IsAmongOthers) && (next < 0 || next >= Places))
        {
            if (key.Key == ConsoleKey.Tab && next > 0 && GoOn()) return true;
            _wasLeft = true;
            return false;
        }

        Go(key.Key != ConsoleKey.Tab ? Math.Clamp(next, 0, Places - 1) : (next + Places) % Places);
        return true;
    }

    private protected override bool Holds(IKeyTaker part) => _pages.Exists(page => page.Fields.Exists(field => field.Input is not null && (ReferenceEquals(field.Question, part) || field.Question.Holds(part))));

    /// <summary>A click goes to a field and works in it at once. One on the button presses it.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (click.Inner is null)
        {
            if (click.Item != 0 || !HasButton) return false;
            Go(Stops.Count);
            return TakeEnter();
        }

        if (HitBy(click) is not { } field) return false;
        Field? before = Here;
        if (field != before) MoveTo(field);
        if (!field.Question.Click(Within(field, click), TakeEnter)) return field != before;
        (field.WasUsed, _isOld) = (true, true);
        return true;
    }

    /// <summary>The field that was hit.</summary>
    private Field? HitBy(UiClick click) => click.Inner is { } inner ? Stops.Find(one => ReferenceEquals(one.Question, inner) || one.Question.Holds(inner)) : null;

    /// <summary>The click for the question of this field.</summary>
    private static UiClick Within(Field field, UiClick click) => ReferenceEquals(field.Question, click.Inner) ? click with { Inner = null } : click;

    /// <summary>The user goes to another field with the mouse.</summary>
    private void MoveTo(Field field)
    {
        if (Here is { WasUsed: true } before) before.Question.Accept(finish: false);
        GoTo(field);
    }

    private protected override bool HasMenu => All.Any(one => one.Question.HasMenu);

    private protected override bool Offers(UiClick click) => HitBy(click) is { } field && field.Question.Offers(Within(field, click));

    private protected override bool MenuClicked(UiClick click)
    {
        if (!Offers(click) || HitBy(click) is not { } field) return false;
        if (field != Here) MoveTo(field);
        return field.Question.Click(Within(field, click), null);
    }

    private protected override void Enter()
    {
        if (!OnButton && Here is { } field)
        {
            if (field.Question.NextPart() || !field.Question.Accept(finish: false)) return;
            // The last field of a page goes to the next page at once, because Shift+Tab comes back. Only the end has a button to press.
            if (_at + 1 < Stops.Count || (PageBeside(1) is null && _at + 1 < Places))
            {
                Go(_at + 1);
                return;
            }
        }

        if (GoOn()) return;
        CheckAll();
        base.Enter();
    }

    /// <summary>Checks this page and goes to the next one. False when this is the last page.</summary>
    private bool GoOn()
    {
        if (PageBeside(1) is not { } next) return false;
        if (Check(Stops)) TurnTo(next, last: false);
        return true;
    }

    void IInnerForm.GoToEnd(bool last)
    {
        if (last && VisiblePages() is [.., var end] && end != _page) TurnTo(end, last: true);
        else if (Places > 0) Go(last ? Places - 1 : 0);
    }

    bool IInnerForm.Next()
    {
        if (Here is { } field && !field.Question.Accept(finish: false)) return true;
        if (_at + 1 >= Places) return GoOn();
        Go(_at + 1);
        return true;
    }

    bool IInnerForm.CheckAll() => CheckAll();

    private bool CheckAll() => Check(Asked());

    /// <summary>Checks these fields. The first one with a problem gets the cursor.</summary>
    private bool Check(List<Field> fields)
    {
        Field? bad = null;
        for (int i = fields.Count - 1; i >= 0; i--)
        {
            if (!fields[i].Question.Accept(finish: false)) bad = fields[i];
        }

        if (bad is not null) GoTo(bad);
        return bad is null;
    }

    // ------------------------------------------------------------------ the answer

    private protected override bool ChecksWhileTyping => false;

    private protected override IReadOnlyList<IQuestion> Questions
    {
        get
        {
            _isOld = true; // a line of a pipe goes straight to its question
            return Asked().ConvertAll(one => one.Question);
        }
    }

    /// <summary>Makes the answer of the form from the answers of its fields. A problem means that it is not possible.</summary>
    private protected abstract bool TryMake(FormAnswers answers, out TResult answer, out string problem);

    private protected override bool TryRead(out TResult answer, out string problem)
    {
        (answer, problem) = (default!, string.Empty);
        List<Field> fields = Asked();
        if (!fields.TrueForAll(field => field.Question.IsGood)) return false;
        foreach (Field field in fields) field.Question.Accept(finish: false);
        var answers = fields.ConvertAll(field => KeyValuePair.Create(field.Name, field.Question.Answer));
        return TryMake(new FormAnswers(answers, [.. All.Where(field => field.IsHidden).Select(field => field.Name)]), out answer, out problem);
    }

    // The fields are answered together with their form. So they keep their older answers, and the program can ask each of them.
    private protected override void Finished(TResult answer)
    {
        foreach (Field field in Asked()) field.Question.Finish();
    }

    private protected override void Reopen()
    {
        base.Reopen();
        foreach (Field field in All) field.Question.Reopen();
    }

    private protected override bool HasSlowCheck => base.HasSlowCheck || Asked().Exists(one => one.Question.IsSlow);

    private protected override async Task<string?> CheckSlowly(TResult answer, CancellationToken cancellationToken)
    {
        _slow = null;
        foreach (Field field in Asked())
        {
            if (field.Question.CheckSlowly(cancellationToken) is not { } check) continue;
            if (await check.ConfigureAwait(false) is not { Length: > 0 } problem) continue;
            _slow = field;
            return problem;
        }

        return base.CheckSlowly(answer, cancellationToken) is { } own ? await own.ConfigureAwait(false) : null;
    }

    /// <summary>The field that the last problem of <see cref="TryMake"/> is about, or null when it is about all of them.</summary>
    private protected virtual string? WrongField => null;

    private protected override bool TakeProblem(string problem)
    {
        if (problem.Length == 0 || WrongField is not { } name || Asked().Find(one => one.Name == name) is not { } field) return false;
        GoTo(field);
        field.Question.EndCheck(problem);
        return true;
    }

    private protected override bool TakeSlowProblem(string problem)
    {
        if (_slow is not { } field) return false;
        GoTo(field);
        field.Question.EndCheck(problem);
        return true;
    }

    private protected override string? ReadLine(string line) => null;

    private protected override void Clear()
    {
        foreach (Field field in All)
        {
            field.Question.Reset();
            field.WasUsed = false;
        }

        (_top, _wide) = (0, 0);
        TurnTo(_pages[0], last: false);
    }

    private protected override string Aside => string.Empty;

    private protected override Row Describe(TResult answer, UiTheme theme)
    {
        var row = new Row();
        foreach (Field field in Asked())
        {
            Row one = field.Question.ShowAnswer(theme);
            if (one.Count > 0) row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(one);
        }

        return row;
    }
}
