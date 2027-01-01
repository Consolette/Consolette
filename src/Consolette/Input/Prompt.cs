using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>What a question does with a pasted text.</summary>
internal enum PasteUse
{
    /// <summary>It is typed, letter by letter.</summary>
    Typed,

    /// <summary>It is read as one answer, like the line of a pipe.</summary>
    Line,

    /// <summary>Nothing: a letter answers here, and nobody has pressed it.</summary>
    Nothing,
}

/// <summary>
/// The base of every question: label, help, look, default, checks and asking. <c>Ask()</c> waits for the answer and
/// leaves one line on the screen. A question is a component too: <c>Print()</c> shows its picture, and it can stand
/// in a pane or beside a table.
/// </summary>
public abstract partial class Prompt<TSelf, TResult> : UiBlock<TSelf>, IFormInput, IQuestion where TSelf : Prompt<TSelf, TResult>
{
    private IInputReader? _reader;
    private readonly List<Func<TResult, string?>> _checks = [];
    private Func<TResult, CancellationToken, Task<string?>>? _slowCheck;
    private PromptStyle? _look;
    private StyledLine? _label, _help;
    private TimeSpan? _patience;
    private TResult? _default, _answer;
    private bool? _focused, _showKeys;
    private bool _refused, _leavesNothing, _hasDefault, _byLine;
    private string _problem = string.Empty, _busy = string.Empty, _pasted = string.Empty, _badPaste = string.Empty;
    private int _limit = int.MaxValue, _seconds = -1;
    private PromptStage _stage;

    /// <summary>Where the keys come from when it is not the terminal.</summary>
    private protected IInputReader? Reader => _reader;

    private protected Prompt(StyledLine? label, IInputReader? reader)
    {
        _reader = reader;
        if (label is not null) Label(label);
    }

    // ------------------------------------------------------------------ settings

    /// <summary>Sets the question: a text, or <c>UI.Markup("...")</c> for one with colors.</summary>
    public TSelf Label(StyledLine text)
    {
        _label = text ?? throw new ArgumentNullException(nameof(text));
        return Redrawn();
    }

    /// <summary>Sets the question. The same as <see cref="Label"/>.</summary>
    public new TSelf Title(StyledLine title) => Label(title);

    /// <summary>Adds a quiet explanation below the question.</summary>
    public TSelf Help(StyledLine text)
    {
        _help = text;
        return Redrawn();
    }

    /// <summary>Applies a preset from <see cref="PromptStyles"/>.</summary>
    public TSelf Style(PromptStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Sets the answer for a user who only presses Enter, and for a program that runs without a terminal.</summary>
    public TSelf Default(TResult value)
    {
        (_default, _hasDefault) = (value, true);
        DefaultChanged(value);
        return (TSelf)this;
    }

    /// <summary>Checks the answer: return a message when it is not good, or null when it is.</summary>
    [OverloadResolutionPriority(1)]
    public TSelf Validate(Func<TResult, StyledLine?> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return Validate((Func<TResult, string?>)(answer => check(answer)?.PlainText));
    }

    /// <summary>Checks the answer with a method that returns a message or null: <c>.Validate(CheckName)</c>.</summary>
    public TSelf Validate(Func<TResult, string?> check)
    {
        _checks.Add(check ?? throw new ArgumentNullException(nameof(check)));
        return (TSelf)this;
    }

    /// <summary>Checks the answer and shows <paramref name="message"/> when it is not good.</summary>
    public TSelf Validate(Func<TResult, bool> isGood, StyledLine message)
    {
        ArgumentNullException.ThrowIfNull(isGood);
        return Validate(answer => isGood(answer) ? null : message.Plain());
    }

    /// <summary>
    /// Checks the answer with something slow, for example a server: return a message or null. The question shows that
    /// it is checking, and Esc still works.
    /// </summary>
    public TSelf ValidateAsync(Func<TResult, CancellationToken, Task<string?>> check)
    {
        _slowCheck = check ?? throw new ArgumentNullException(nameof(check));
        return (TSelf)this;
    }

    /// <summary>Checks the answer with something slow, for example a server: return a message or null.</summary>
    public TSelf ValidateAsync(Func<TResult, Task<string?>> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return ValidateAsync((answer, _) => check(answer));
    }

    /// <summary>
    /// Takes the default when the user does nothing for so long. The seconds are shown, and every key starts them again.
    /// </summary>
    public TSelf Timeout(TimeSpan after)
    {
        _patience = after == System.Threading.Timeout.InfiniteTimeSpan ? null : after;
        return (TSelf)this;
    }

    /// <summary>Removes the question from the screen after the answer, instead of leaving one line.</summary>
    public TSelf LeaveNothing(bool nothing = true)
    {
        _leavesNothing = nothing;
        return (TSelf)this;
    }

    /// <summary>Shows or hides the line with the keys.</summary>
    public TSelf ShowKeys(bool show = true)
    {
        _showKeys = show;
        return Redrawn();
    }

    // ------------------------------------------------------------------ asking

    /// <summary>
    /// Asks and returns the answer. Throws <see cref="OperationCanceledException"/> when the user presses Esc or Ctrl+C;
    /// a program that does not catch it ends quietly with exit code 130. Throws <see cref="InvalidOperationException"/>
    /// when nobody can answer: the input is a pipe without more lines and the question has no default.
    /// </summary>
    public TResult Ask(CancellationToken cancellationToken = default)
    {
        string? empty = Emptiness();
        if (empty is not null && !IsAnswered) throw new InvalidOperationException(empty);
        return Run(empty, cancellationToken) ? _answer! : throw PromptLoop.Escaped(LabelText);
    }

    /// <summary>Asks and returns false when the user presses Esc, and when a list has no items.</summary>
    public bool TryAsk([MaybeNullWhen(false)] out TResult answer, CancellationToken cancellationToken = default)
    {
        bool answered = Run(Emptiness(), cancellationToken);
        answer = answered ? _answer : default;
        return answered;
    }

    /// <summary>Asks, or leaves only a line when nobody can be asked for the reason in <paramref name="empty"/>.</summary>
    private bool Run(string? empty, CancellationToken cancellationToken)
    {
        if (empty is null) return PromptLoop.Run(this, _reader, cancellationToken);
        PromptLoop.Leave(this, _reader, empty);
        return IsAnswered;
    }

    /// <summary>Asks without blocking the thread.</summary>
    public Task<TResult> AskAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => Ask(cancellationToken), cancellationToken);

    // ------------------------------------------------------------------ for your own screen, for pictures and tests

    /// <summary>Types a text, as a user would do it: good for tests and for pictures of a question.</summary>
    public TSelf Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (char c in text) StepNow(new ConsoleKeyInfo(c, KeyDecoder.KeyOf(c), false, false, false));
        return (TSelf)this;
    }

    /// <summary>One key without a loop that asks, so the code of the program for this key runs at once.</summary>
    private void StepNow(ConsoleKeyInfo key)
    {
        CatchUp();
        ((IQuestion)this).Step(key);
        DoOwn();
    }

    /// <summary>Presses a key, as a user would do it. Enter answers and Esc cancels.</summary>
    public TSelf Press(ConsoleKey key, ConsoleModifiers modifiers = ConsoleModifiers.None)
    {
        char c = key switch
        {
            ConsoleKey.Enter => '\r',
            ConsoleKey.Tab => '\t',
            ConsoleKey.Escape => '\x1b',
            ConsoleKey.Backspace => '\b',
            ConsoleKey.Spacebar => ' ',
            >= ConsoleKey.A and <= ConsoleKey.Z => (char)((int)key + ((modifiers & ConsoleModifiers.Control) != 0 ? 1 - (int)ConsoleKey.A : 32)),
            >= ConsoleKey.D0 and <= ConsoleKey.D9 => (char)key,
            _ => '\0',
        };
        return Press(new ConsoleKeyInfo(c, key, (modifiers & ConsoleModifiers.Shift) != 0,
            (modifiers & ConsoleModifiers.Alt) != 0, (modifiers & ConsoleModifiers.Control) != 0));
    }

    /// <summary>Gives a key of the user to a question on your own screen. Enter answers and Esc cancels; look at <see cref="IsAnswered"/> afterwards.</summary>
    public TSelf Press(ConsoleKeyInfo key)
    {
        return UiScreen.Give(key, () =>
        {
            StepNow(key);
            return (TSelf)this;
        });
    }

    /// <summary>True when the question was answered.</summary>
    public bool IsAnswered => _stage == PromptStage.Done;

    /// <summary>True when the user has left the question with Esc or Ctrl+C.</summary>
    public bool IsCancelled => _stage == PromptStage.Cancelled;

    /// <summary>The answer, when <see cref="IsAnswered"/> is true.</summary>
    public TResult? Answer => IsAnswered ? _answer : default;

    /// <summary>Forgets what was typed or chosen. The question can be used again.</summary>
    public TSelf Reset()
    {
        ((IQuestion)this).Reset();
        return (TSelf)this;
    }

    /// <summary>True while the keys of the user go to this question.</summary>
    public bool IsFocused => _focused == true;

    /// <summary>True when the answer that is typed or chosen now is good.</summary>
    public bool IsValid
    {
        get
        {
            CatchUp();
            return Check(out _) is null;
        }
    }

    /// <summary>Shows the cursor: the keys go to this question now.</summary>
    public void Focus() => _focused = true;

    /// <summary>Takes the cursor away.</summary>
    public void Blur()
    {
        _focused = false;
        Marking?.Unmark();
    }

    /// <summary>Gives one key only to the field: Enter and Esc do not end the question here. See also <see cref="Press(ConsoleKeyInfo)"/>.</summary>
    public void HandleKey(ConsoleKeyInfo key)
    {
        CatchUp();
        UiScreen.Give(key, () => ((IQuestion)this).Handle(key));
        DoOwn();
    }

    /// <summary>The rows the question needs in this width.</summary>
    public int Rows(int width) => RowsFor(width).Count;

    /// <summary>Draws the question at (x, y), at most <paramref name="width"/> columns wide. A list or a form scrolls when the buffer is too low for it.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        RenderComponent(buffer, x, y, Math.Min(width, buffer.Width - x), buffer.Height - y);
    }

    /// <summary>Draws the question into the rectangle and returns the rows used. A list or a form scrolls when it is too low.</summary>
    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return width < 1 || height < 1 ? 0 : TextLayout.Draw(buffer, x, y, Limited(width, height), height);
    }

    // ------------------------------------------------------------------ what every kind of question says about itself

    /// <summary>True when <see cref="Default"/> was called.</summary>
    private protected virtual bool HasDefault => _hasDefault;

    private protected TResult DefaultValue => _default!;

    /// <summary>Set by a key that answers at once, for example y.</summary>
    private protected bool AnswersNow { get; set; }

    private protected PromptStyle Look => UI.Plain ? PlainLooks.Prompt : _look ?? GuideOutput.Look(OwnLook);

    /// <summary>The look when the program did not choose one for this question.</summary>
    private protected virtual PromptStyle OwnLook => UI.Prompts.Style;

    /// <summary>Without a question it is only the field, for somebody's own screen.</summary>
    private protected bool IsBare => _label is null || _label.PlainText.Length == 0;

    private protected bool InForm { get; private set; }

    /// <summary>True after a wrong answer: the message below says why.</summary>
    private protected bool IsRefused => _refused;

    private protected string LabelText => _label?.PlainText ?? string.Empty;

    /// <summary>The program presses the next key itself, or looks at the answer. What it has changed before counts then, also when nobody has seen it.</summary>
    private protected virtual void CatchUp()
    {
    }

    /// <summary>Uses one key. Returns false when it means nothing here.</summary>
    private protected abstract bool Use(ConsoleKeyInfo key);

    /// <summary>Reads the answer from what is typed or chosen. An empty problem means: not good, but the parts say why.</summary>
    private protected abstract bool TryRead([MaybeNullWhen(false)] out TResult answer, out string problem);

    /// <summary>The answer as a short text in color.</summary>
    private protected abstract Row Describe(TResult answer, UiTheme theme);

    /// <summary>What a form shows for a field without an answer.</summary>
    private protected virtual Row Unanswered(UiTheme theme) => [];

    /// <summary>The field and what stands below it.</summary>
    private protected abstract PromptParts Inside(UiTheme theme, bool active);

    /// <summary>The line of a pipe becomes what is typed or chosen. Returns a problem or null.</summary>
    private protected abstract string? ReadLine(string line);

    /// <summary>Goes back to the start for a question that is asked again.</summary>
    private protected abstract void Clear();

    private protected virtual void DefaultChanged(TResult value)
    {
    }

    /// <summary>What stands in parentheses behind the question, for example the default.</summary>
    private protected virtual string Aside => HasDefault ? string.Concat(Describe(_default!, ThemeManager.Current).Select(s => s.Text)) : string.Empty;

    /// <summary>True for the key that answers.</summary>
    private protected virtual bool Ends(ConsoleKeyInfo key) => key.Key == ConsoleKey.Enter;

    /// <summary>What Enter does here when it does not answer, or null.</summary>
    private protected virtual string? EnterDoes => null;

    /// <summary>The keys that change the answer in a form and what they do, the most important one first. None where the answer is typed.</summary>
    private protected virtual (string Key, string What)[] ChangesWith => [];

    /// <summary>What a pasted text does here.</summary>
    private protected virtual PasteUse Paste => PasteUse.Typed;

    /// <summary>The work behind the last letter of a pasted text, for example a search. After every letter it would make a long text slow.</summary>
    private protected virtual void Pasted()
    {
    }

    /// <summary>True for a text with several lines.</summary>
    private protected virtual bool TakesLines => false;

    /// <summary>True when Shift+Enter is another key than Enter.</summary>
    private protected virtual bool TellsShiftEnter => false;

    /// <summary>Work that needs the terminal for itself, or null.</summary>
    private protected virtual Action? TakeOutside() => null;

    /// <summary>True when the key belongs to the program. Then <see cref="TakeWork"/> has what to do.</summary>
    private protected virtual bool UseOwn(ConsoleKeyInfo key) => false;

    /// <summary>The code of the program for the key that was pressed, given out once, or null.</summary>
    private protected virtual Action? TakeWork() => null;

    /// <summary>Goes on with work beside the keys, such as loading items. <paramref name="now"/>: without waiting for more keys. True while it is not finished.</summary>
    private protected virtual bool Proceed(bool now) => false;

    /// <summary>Nobody waits for this work any more.</summary>
    private protected virtual void StopWork()
    {
    }

    /// <summary>Why nobody can be asked, for example a list without items, or null.</summary>
    private protected virtual string? NothingToAsk() => null;

    /// <summary>The same, and an answer that is good without anybody is taken: nothing of nothing.</summary>
    private string? Emptiness()
    {
        if (NothingToAsk() is not { } why) return null;
        ((IQuestion)this).Restart();
        if (((IQuestion)this).Accept(finish: true)) _stage = PromptStage.Done;
        return why;
    }

    /// <summary>Enter answers. A form goes to its next field instead.</summary>
    private protected virtual void Enter() => ((IQuestion)this).Accept(finish: true);

    /// <summary>For questions with several parts: goes to the next one. False when this was the last one.</summary>
    private protected virtual bool NextPart() => false;
    /// <summary>Esc cancels. Returns true when it did something else, for example closed a filter or pressed the last button of a dialog.</summary>
    private protected virtual bool Escaped() => false;

    /// <summary>Ctrl+C ends the question. Returns true when it goes on.</summary>
    private protected virtual bool Interrupted() => false;

    /// <summary>What can be marked now, or null.</summary>
    private protected virtual IMarking? Marking => null;

    /// <summary>Ends the question without an answer.</summary>
    private protected void Cancel() => _stage = PromptStage.Cancelled;

    /// <summary>True for a question that needs the whole window. The window comes back when it is answered.</summary>
    private protected virtual bool UsesWindow => false;

    /// <summary>After a wrong answer the message goes away as soon as the answer is right.</summary>
    private protected virtual bool ChecksWhileTyping => true;

    private protected virtual IReadOnlyList<IQuestion> Questions => [];

    private protected virtual string? HeadingOf(IQuestion question) => null;

    private protected virtual bool IsSecret => false;

    private protected virtual bool IsCareful => false;

    private protected virtual string WaitsFor => IsSecret ? "auth" : "question";

    private protected virtual Task<string?>? CheckSlowly(TResult answer, CancellationToken cancellationToken) => _slowCheck?.Invoke(answer, cancellationToken);

    /// <summary>A form gives a message to the field it is about.</summary>
    private protected virtual bool TakeProblem(string problem) => false;

    /// <summary>The same for the message of a slow check.</summary>
    private protected virtual bool TakeSlowProblem(string problem) => false;

    private protected virtual bool HasSlowCheck => _slowCheck is not null;

    /// <summary>The answer for a form. Null for a number that may stay empty and is empty.</summary>
    private protected virtual object? Boxed(TResult? answer) => answer;

    /// <summary>Puts another object in the place of the answer, for example the one of the program that was filled.</summary>
    private protected void Becomes(TResult answer) => _answer = answer;

    /// <summary>Called once for every answered question. The place for a history.</summary>
    private protected virtual void Finished(TResult answer)
    {
    }

    /// <summary>How to answer with a line of text, for <see cref="UI.Plain"/>.</summary>
    private protected virtual string HowTo => string.Empty;

    /// <summary>True when the picture shows an answer that Enter takes, for example a marked item.</summary>
    private protected virtual bool ShowsAnswer => true;

    /// <summary>True for a question that shows its value as a drawing, such as stars or a line with a knob. <see cref="UI.Plain"/> leaves it out.</summary>
    private protected virtual bool IsDrawn => false;

    /// <summary>Set for a question that lies on the picture of a full screen.</summary>
    private protected virtual LayerPlace? OnTop => null;

    /// <summary>The rows of the question that waits for an answer, at most <paramref name="limit"/> of them.</summary>
    private protected virtual List<Row> Paint(UiTheme theme, bool active, int width, int limit) => PromptLook.Draw(Inside(theme, active), Look, width, limit, theme);

    private protected bool KeysShown => KeysWanted && !IsBare;

    /// <summary>True when the program did not switch the names of the keys off.</summary>
    private protected bool KeysWanted => (_showKeys ?? UI.Prompts.ShowKeys) && !UiScreen.NamesKeys;

    /// <summary>True when one line with the answer stays on the screen.</summary>
    private protected virtual bool LeavesLine => !_leavesNothing;

    /// <summary>The parts with everything that is the same for all questions.</summary>
    private protected PromptParts With(UiTheme theme, Func<int, Row>? field = null, bool typed = false, int fieldRoom = 14, string? gap = null,
        Func<int, int, List<Row>>? body = null, Func<int, Row>? keys = null, int openRows = 6, Func<int, int, List<Row>>? below = null)
    {
        Row question = IsBare ? [] : _label!.Row(theme, theme.TextStyle.Bold());
        bool words = UI.Plain && IsDrawn;
        string hint = !words ? Aside : HasDefault && !IsSpoken ? string.Concat(Describe(_default!, theme).Select(s => s.Text)) : string.Empty;
        if (question.Count > 0 && hint.Length > 0) question.Put($" ({hint})", theme.MutedStyle);
        if (question.Count > 0 && _seconds >= 0 && ShowsSeconds) question.Put($" {_seconds.ToString(CultureInfo.InvariantCulture)} s", theme.WarningStyle);
        if (Marking is { MarkKeys: { Length: > 0 } marked } marking && (keys is not null || marking.MayAddRow)) keys = room => PromptLook.Keys(room, string.Empty, theme, marked);
        return new PromptParts
        {
            Question = question,
            Field = !words ? field : IsSpoken ? room => Told(theme) : null,
            IsTyped = typed,
            FieldRoom = fieldRoom,
            Gap = gap,
            Body = words ? null : body,
            Below = below,
            OpenRows = openRows,
            Keys = IsSpoken ? keys is not null && KeysWanted && _focused != false ? _ => keys(1000) : null // only the ones that work now. A long text wraps
                : IsBare ? null
                : UI.Plain && !InForm && HowTo.Length > 0 ? _ => RowKit.Of(HowTo, theme.MutedStyle)
                : _byLine ? HowToAnswer(theme)
                : KeysShown && !UI.Plain ? keys : null,
            Help = _help?.Row(theme, theme.MutedStyle) ?? [],
            Problem = _problem.Length == 0 && (InForm || UI.Plain || !KeysShown) ? Warning : _problem,
            Refused = _refused,
            Busy = _busy.Length > 0 ? _busy : _stage == PromptStage.Checking ? "⠋ " + Said("checking") : string.Empty,
        };
    }

    /// <summary>How to answer with a line, when the picture is the one with colors and keys.</summary>
    private Func<int, Row>? HowToAnswer(UiTheme theme)
    {
        if (!KeysWanted || HowTo.Length == 0) return null;
        string text = ShowsAnswer && TryRead(out _, out _) ? HowTo + " " + Said("Enter takes what is shown.") : HowTo;
        return room => RowKit.Of(RowKit.Shorten(text, room), theme.MutedStyle);
    }

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => Look.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        Room = width;
        IsAmongOthers = UiScreen.ShowsFocus;
        return _stage switch
        {
            PromptStage.Done => [PromptLook.Done(PlainLabel(theme), Describe(_answer!, theme), Look, theme)],
            PromptStage.Cancelled => [PromptLook.Cancelled(PlainLabel(theme), Said("cancelled"), Look, theme)],
            _ when UI.Plain => PromptLook.Draw(((IQuestion)this).Inside(theme, _focused ?? true), Look, width, _limit, theme),
            _ => Paint(theme, _focused ?? true, width, _limit),
        };
    }

    /// <summary>The columns of the last picture, or 0. For answers that are shortened in the middle.</summary>
    private protected int Room { get; private set; }

    /// <summary>True while the question is asked in a window. False for a picture of it.</summary>
    private protected bool IsAsked { get; private set; }

    /// <summary>The seconds that are left, or -1 without <see cref="Timeout"/>.</summary>
    private protected int SecondsLeft => _seconds;

    /// <summary>What is wrong with the answer, or an empty text.</summary>
    private protected string Problem => _problem;

    private protected virtual bool ShowsSeconds => true;

    private Row PlainLabel(UiTheme theme) => IsBare ? [] : _label!.Row(theme, theme.TextStyle);

    private List<Row> Limited(int width, int rows)
    {
        _limit = Math.Max(1, rows);
        try
        {
            return RowsFor(width);
        }
        finally
        {
            _limit = int.MaxValue;
        }
    }

    /// <summary>Reads the answer and runs the checks. Returns null when it is good.</summary>
    private string? Check([MaybeNull] out TResult answer)
    {
        if (!TryRead(out answer, out string problem)) return problem;
        return _badPaste.Length > 0 ? _badPaste : Against(answer);
    }

    /// <summary>What the checks of the program say against this answer, or null.</summary>
    private string? Against(TResult answer)
    {
        foreach (Func<TResult, string?> check in _checks)
        {
            if (check(answer) is { Length: > 0 } message) return message;
        }

        return null;
    }

    private protected void Refuse(string problem) => (_refused, _problem, _stage) = (true, problem, PromptStage.Open);

    // ------------------------------------------------------------------ for the ask loop and for forms

    IQuestion IFormInput.Inner => this;

    string IQuestion.Name => LabelText;

    PromptStage IQuestion.Stage => _stage;

    bool IQuestion.UsesWindow => UsesWindow;

    TimeSpan? IQuestion.Patience => _patience;

    IReadOnlyList<IQuestion> IQuestion.Parts => Questions;

    string IQuestion.Problem => _problem;

    string? IQuestion.HeadingOf(IQuestion part) => HeadingOf(part);

    bool IQuestion.IsSecret => IsSecret;

    bool IQuestion.IsCareful => IsCareful;

    string IQuestion.WaitsFor => WaitsFor;

    object? IQuestion.Answer => Boxed(_answer);

    object? IQuestion.Now => TryRead(out TResult? answer, out _) ? Boxed(answer) : null;

    bool IQuestion.InForm { get => InForm; set => InForm = value; }

    bool IQuestion.IsGood => Check(out _) is null;

    bool IQuestion.ByLine { get => _byLine; set => _byLine = value; }

    Row IQuestion.Summary(UiTheme theme) => TryRead(out TResult? answer, out _) ? Describe(answer, theme) : Unanswered(theme);

    bool IQuestion.IsSlow => HasSlowCheck;

    LayerPlace? IQuestion.OnTop => OnTop;

    void IQuestion.Restart()
    {
        if (_stage != PromptStage.Open) Clear();
        (_badPaste, _inPaste) = (string.Empty, false);
        (_refused, _problem, AnswersNow) = (false, string.Empty, false);
        Reopen();
        _focused ??= true;
    }

    void IQuestion.Reset()
    {
        Clear();
        (_badPaste, _inPaste) = (string.Empty, false);
        (_stage, _refused, _problem, AnswersNow) = (PromptStage.Open, false, string.Empty, false);
    }

    bool IQuestion.Interrupted() => Interrupted();

    IMarking? IQuestion.Marking => Marking;

    bool IQuestion.Ends(ConsoleKeyInfo key) => Ends(key);

    string? IQuestion.EnterDoes => EnterDoes;

    (string Key, string What)[] IQuestion.ChangesWith => ChangesWith;

    bool IQuestion.TakesLines => TakesLines;

    bool IQuestion.TellsShiftEnter => TellsShiftEnter;

    Action? IQuestion.TakeOutside() => TakeOutside();

    Action? IQuestion.TakeWork() => TakeWork();

    bool IQuestion.Proceed(bool now) => Proceed(now);

    void IQuestion.StopWork() => StopWork();

    void IQuestion.Step(ConsoleKeyInfo key)
    {
        EndPaste();
        if (key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0))
        {
            bool goesOn = key.Key != ConsoleKey.Escape ? Marking?.Copies() == true : _stage == PromptStage.Open && (Marking?.Unmark() == true || Escaped());
            if (!goesOn) Cancel();
            return;
        }

        if (_stage != PromptStage.Open) return;
        if (Ends(key))
        {
            if (_badPaste.Length > 0 || !NextPart()) Enter();
            return;
        }

        ((IQuestion)this).Handle(key);
        if (!AnswersNow) return;
        AnswersNow = false;
        if (!KeyBurst.IsPasted) ((IQuestion)this).Accept(finish: true);
    }

    bool IQuestion.Handle(ConsoleKeyInfo key)
    {
        EndPaste();
        if ((KeyBurst.IsPasted || key == default) && Paste != PasteUse.Typed) return Paste == PasteUse.Line && TakePaste(key.KeyChar);
        _problem = _refused ? _problem : string.Empty;
        if (key != default) EndNote(); // a window gives no key after it has copied, and then the note has just come
        if ((KeyBurst.IsPasted || !UseOwn(key)) && !Use(key)) return false;
        _badPaste = string.Empty;
        if (KeyBurst.IsPasted) _inPaste = true;
        else CheckAgain();
        return true;
    }

    /// <summary>A wrong answer is checked again after every change.</summary>
    private void CheckAgain()
    {
        if (!_refused) return;
        _problem = ChecksWhileTyping ? Check(out _) ?? string.Empty : string.Empty;
        _refused = _problem.Length > 0;
    }

    private bool _inPaste; // letters of a pasted text came, and the work behind the last one still has to be done

    /// <summary>Whatever comes behind a pasted text ends it: normally the mark of the terminal, and without that the next key.</summary>
    private void EndPaste()
    {
        if (!_inPaste || KeyBurst.IsPasted) return;
        _inPaste = false;
        Pasted();
        CheckAgain();
    }

    /// <summary>Collects a pasted text. At its end it is read like the line of a pipe. When that is not possible, Enter does not take the old answer.</summary>
    private bool TakePaste(char c)
    {
        if (KeyBurst.IsPasted)
        {
            if (_pasted.Length < 1000) _pasted += c is '\n' or '\t' ? ' ' : c == '\0' ? string.Empty : c;
            return true;
        }

        string text = _pasted.Trim();
        _pasted = _badPaste = string.Empty;
        if (text.Length == 0) return false;
        if (ReadLine(text) is { } problem) Refuse(_badPaste = problem.StartsWith('"') ? problem : $"\"{RowKit.Shorten(text, 40)}\": {problem}");
        else if (_refused)
        {
            _problem = Check(out _) ?? string.Empty;
            _refused = _problem.Length > 0;
        }

        return true;
    }

    bool IQuestion.NextPart() => _badPaste.Length == 0 && NextPart();

    bool IQuestion.Accept(bool finish)
    {
        EndPaste();
        if (Check(out TResult? answer) is { } problem)
        {
            Refuse(TakeProblem(problem) ? string.Empty : problem);
            return false;
        }

        (_answer, _refused, _problem) = (answer, false, string.Empty);
        if (!finish) return true;
        Marking?.Unmark();
        _stage = HasSlowCheck ? PromptStage.Checking : PromptStage.Done;
        if (_stage == PromptStage.Done) Finished(answer!);
        return true;
    }

    void IQuestion.Finish()
    {
        if (_stage != PromptStage.Open) return; // a line of a pipe has answered it already
        Marking?.Unmark();
        _stage = PromptStage.Done;
        Finished(_answer!);
    }

    void IQuestion.Reopen() => Reopen();

    /// <summary>See <see cref="IQuestion.Reopen"/>. A form opens its fields too.</summary>
    private protected virtual void Reopen() => _stage = PromptStage.Open;

    Task<string?>? IQuestion.CheckSlowly(CancellationToken cancellationToken) => CheckSlowly(_answer!, cancellationToken);

    void IQuestion.EndCheck(string? problem)
    {
        if (_stage == PromptStage.Cancelled) return;
        if (!string.IsNullOrEmpty(problem))
        {
            Refuse(TakeSlowProblem(problem) ? string.Empty : problem);
            return;
        }

        _stage = PromptStage.Done;
        Finished(_answer!);
    }

    bool IQuestion.TakeDefault(bool orCurrent)
    {
        _problem = string.Empty;
        if (!HasDefault) return orCurrent && ((IQuestion)this).Accept(finish: true);
        if (Against(_default!) is { } problem)
        {
            Refuse(problem); // the program does not want it, also when nobody is there to type another one
            return false;
        }

        (_answer, _stage) = (_default, PromptStage.Done);
        return true;
    }

    string? IQuestion.TakeLine(string line)
    {
        if (ReadLine(line) is { } problem)
        {
            Refuse(problem); // the next picture of the question says why
            return problem;
        }

        return ((IQuestion)this).Accept(finish: true) ? null : _problem;
    }

    List<Row> IQuestion.Picture(int width, int rows, string busy, int secondsLeft)
    {
        (_busy, _seconds, IsAsked) = (busy, secondsLeft, rows < int.MaxValue);
        try
        {
            return Limited(width, rows);
        }
        finally
        {
            (_busy, _seconds, IsAsked) = (string.Empty, -1, false);
        }
    }

    Row? IQuestion.LastRow(string why)
    {
        if (!LeavesLine) return null;
        UiTheme theme = ThemeManager.Current;
        Row row = _stage == PromptStage.Done
            ? PromptLook.Done(PlainLabel(theme), Describe(_answer!, theme), Look, theme)
            : PromptLook.Cancelled(PlainLabel(theme), why, Look, theme);
        return IsAscii || theme.Glyphs == ThemeGlyphs.Ascii ? RowKit.ToAscii(row) : row;
    }

    Row IQuestion.Label(UiTheme theme) => _label?.Row(theme, theme.TextStyle) ?? [];

    Row IQuestion.ShowAnswer(UiTheme theme) => _answer is null ? [] : Describe(_answer, theme);
}
