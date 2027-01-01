namespace Consolette;

/// <summary>
/// Asks a yes/no question: <c>new Confirm("Deploy now?").Default(true).Ask()</c>. The keys y and n answer at once,
/// the arrows move and Enter takes the marked answer. The short way is <c>UI.Confirm("Deploy now?")</c>.
/// </summary>
public sealed partial class Confirm : Prompt<Confirm, bool>
{
    private ConfirmStyle? _look;
    private string? _ownYes, _ownNo;
    private bool? _moved; // null: nobody has moved the mark yet

    /// <summary>Creates the question.</summary>
    public Confirm(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public Confirm(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The answer after y, n or Enter, or null.</summary>
    public bool? Result { get; private set; }

    /// <summary>Sets the text of the first answer. Its first letter is its key.</summary>
    public Confirm Yes(StyledLine text)
    {
        _ownYes = text.Or(string.Empty) is { Length: > 0 } own ? own : null;
        return this;
    }

    /// <summary>Sets the text of the second answer. Its first letter is its key.</summary>
    public Confirm No(StyledLine text)
    {
        _ownNo = text.Or(string.Empty) is { Length: > 0 } own ? own : null;
        return this;
    }

    /// <summary>Applies a preset from <see cref="ConfirmStyles"/>.</summary>
    public Confirm Style(ConfirmStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private string YesText => _ownYes ?? Said("Yes");

    private string NoText => _ownNo ?? Said("No");

    /// <summary>The marked answer.</summary>
    private bool Value => _moved ?? (HasDefault && DefaultValue);

    // In a look for danger "yes" is never the answer of a user who only presses Enter.
    private protected override bool HasDefault => base.HasDefault && _word is null && !(DefaultValue && Shape.Careful);

    private protected override bool IsCareful => Shape.Careful;

    private protected override string WaitsFor => Shape.Careful ? "permission" : base.WaitsFor;

    private ConfirmStyle Shape => _look ?? (_word is not null ? WordLook : null) ?? (InForm && UI.Prompts.ConfirmStyle.Shape == ConfirmShape.Letters && !UI.Prompts.ConfirmStyle.Ascii ? ConfirmStyles.Toggle : UI.Prompts.ConfirmStyle);

    private protected override PromptStyle OwnLook => Shape.Question ?? base.OwnLook;

    private protected override bool IsAscii => Shape.Ascii || base.IsAscii;

    private protected override void DefaultChanged(bool value) => _moved = null;

    private protected override void Clear()
    {
        (_moved, Result) = (null, null);
        _typed?.Set(string.Empty);
    }

    private protected override bool TryRead(out bool answer, out string problem)
    {
        if (_typed is not null) return TryReadWord(out answer, out problem);
        (answer, problem) = (Value, string.Empty);
        return true;
    }

    private protected override void Finished(bool answer) => Result = answer;

    private protected override Row Describe(bool answer, UiTheme theme) => RowKit.Of(answer ? YesText : NoText, (answer ? theme.SuccessStyle : theme.TextStyle).Bold(false));

    private protected override PasteUse Paste => _typed is null ? PasteUse.Nothing : PasteUse.Typed;

    private protected override (string Key, string What)[] ChangesWith => _typed is null ? [("←→", "move")] : [];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (_typed is not null) return _typed.Press(key);
        if (key.Key == ConsoleKey.Enter)
        {
            Result = Value;
            return true;
        }

        if (key.Key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.Spacebar || (!InForm && key.Key is ConsoleKey.Tab or ConsoleKey.UpArrow or ConsoleKey.DownArrow))
        {
            _moved = !Value;
            return true;
        }

        if (Letter(key.KeyChar) is not { } yes) return false;
        (_moved, Result, AnswersNow) = (yes, yes, true);
        return true;
    }

    /// <summary>A click on an answer gives it.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (_typed is not null || click.Item is not (0 or 1)) return false;
        _moved = click.Item == 1;
        if (!InForm) TakeEnter();
        return true;
    }

    private protected override int WheelSteps => 0;

    /// <summary>The text of an answer as a place to click, when the window wants clicks.</summary>
    private Row Clickable(Row answer, bool yes) => UiScreen.TakesClicks(this) ? ClickMap.Mark(answer, this, yes ? 1 : 0) : answer;

    private bool? Letter(char typed)
    {
        typed = char.ToUpperInvariant(typed);
        if (typed == char.ToUpperInvariant(YesText[0])) return true;
        if (typed == char.ToUpperInvariant(NoText[0])) return false;
        return typed switch { 'Y' => true, 'N' => false, _ => null };
    }

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (_typed is not null) return ReadWord(line);
        if (line.Length == 0 && HasDefault) return null;
        bool? yes = Answers.YesOrNo(line) ?? (string.Equals(line, YesText, StringComparison.OrdinalIgnoreCase) ? true
            : string.Equals(line, NoText, StringComparison.OrdinalIgnoreCase) ? false
            : line.Length == 1 ? Letter(line[0]) : null);
        _moved = yes ?? _moved;
        return yes is null ? Said("Please answer yes or no.") : null;
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        if (_typed is not null) return WordParts(theme, active);
        if (IsSpoken) return With(theme, field: _ => Told(theme), gap: " ", keys: Keys(theme, "←→"));
        if (UI.Plain)
        {
            Row choice = RowKit.Of(HasDefault ? Said($"({YesText} or {NoText}, Enter is {(Value ? YesText : NoText)})") : Said($"({YesText} or {NoText})"), theme.MutedStyle);
            return With(theme, field: _ => choice, fieldRoom: choice.Columns(), gap: " ");
        }

        ConfirmShape shape = Shape.Shape;
        if (shape == ConfirmShape.Rows && !InForm) return With(theme, body: (_, _) => [Clickable(Line(true, theme, active), true), Clickable(Line(false, theme, active), false)], keys: Keys(theme, "↑↓"));
        Row answers = shape switch
        {
            ConfirmShape.Letters => Letters(theme),
            ConfirmShape.Buttons => Clickable(PromptLook.Button(YesText, Value, theme, Shape.YesTone), true).Put("  ", default).Put(Clickable(PromptLook.Button(NoText, !Value, theme, Shape.NoTone), false)),
            ConfirmShape.Toggle => Toggle(theme),
            _ => Clickable(Radio(true, theme), true).Put("   ", default).Put(Clickable(Radio(false, theme), false)),
        };
        return With(theme, field: room => answers.Columns() <= room ? [.. answers] : Letters(theme), fieldRoom: answers.Columns(), gap: shape == ConfirmShape.Letters ? " " : null,
            keys: shape == ConfirmShape.Letters ? null : Keys(theme, "←→"));
    }

    private Func<int, Row> Keys(UiTheme theme, string arrows) =>
        room => PromptLook.Keys(room, string.Empty, theme, (arrows, "move"), ("Enter", "take"), ($"{char.ToLowerInvariant(YesText[0])}/{char.ToLowerInvariant(NoText[0])}", "answer"));

    private UiStyle Color(bool yes, UiTheme theme) => (yes ? Shape.YesTone : Shape.NoTone).Style(theme).Bold(false);

    /// <summary>[Y/n]: the big letter is the answer for Enter.</summary>
    private Row Letters(UiTheme theme)
    {
        char yes = char.ToLowerInvariant(YesText[0]), no = char.ToLowerInvariant(NoText[0]);
        return RowKit.Of("[", theme.MutedStyle)
            .Put(Value ? char.ToUpperInvariant(yes).ToString() : yes.ToString(), Value ? Color(true, theme).Bold() : theme.MutedStyle)
            .Put("/", theme.MutedStyle)
            .Put(Value ? no.ToString() : char.ToUpperInvariant(no).ToString(), Value ? theme.MutedStyle : Color(false, theme).Bold())
            .Put("]", theme.MutedStyle);
    }

    private Row Toggle(UiTheme theme) => Clickable(RowKit.Of(NoText, Value ? theme.MutedStyle : theme.TextStyle.Bold()), false)
        .Put(" ", default)
        .Put(Value ? ToggleStyles.Line.On : ToggleStyles.Line.Off, Value ? Color(true, theme) : theme.MutedStyle)
        .Put(" ", default)
        .Put(Clickable(RowKit.Of(YesText, Value ? Color(true, theme).Bold() : theme.MutedStyle), true));

    private Row Radio(bool yes, UiTheme theme)
    {
        bool on = yes == Value;
        return RowKit.Of(on ? "◉ " : "○ ", on ? Color(yes, theme) : theme.MutedStyle).Put(yes ? YesText : NoText, on ? Color(yes, theme).Bold() : theme.TextStyle);
    }

    private Row Line(bool yes, UiTheme theme, bool active)
    {
        bool on = yes == Value;
        return RowKit.Of(on ? "❯ " : "  ", active ? Color(yes, theme).Bold() : theme.MutedStyle).Put(yes ? YesText : NoText, on ? Color(yes, theme).Bold() : theme.TextStyle);
    }
}
