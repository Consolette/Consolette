namespace Consolette;

/// <summary>How the two answers of a yes/no question are shown.</summary>
public enum ConfirmShape
{
    /// <summary>The letters behind the question: [Y/n].</summary>
    Letters,

    /// <summary>Two buttons.</summary>
    Buttons,

    /// <summary>A switch between the two answers.</summary>
    Toggle,

    /// <summary>Two round signs.</summary>
    Radio,

    /// <summary>Two rows below the question.</summary>
    Rows,
}

/// <summary>The look of a yes/no question. Presets are in <see cref="ConfirmStyles"/>.</summary>
public sealed record ConfirmStyle
{
    /// <summary>How the two answers are shown.</summary>
    public ConfirmShape Shape { get; init; }

    /// <summary>The color of the answer yes.</summary>
    public Tone YesTone { get; init; } = Tone.Accent;

    /// <summary>The color of the answer no.</summary>
    public Tone NoTone { get; init; } = Tone.Accent;

    /// <summary>
    /// For something that cannot be undone: yes is never marked at the start, also not with <c>Default(true)</c>, and keys that were pressed
    /// before the question was there do not count.
    /// </summary>
    public bool Careful { get; init; }

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for yes/no questions.</summary>
public static class ConfirmStyles
{
    /// <summary>The letters behind the question. The default.</summary>
    public static ConfirmStyle Simple { get; } = new();

    /// <summary>Two buttons.</summary>
    public static ConfirmStyle Buttons { get; } = new() { Shape = ConfirmShape.Buttons };

    /// <summary>A switch.</summary>
    public static ConfirmStyle Toggle { get; } = new() { Shape = ConfirmShape.Toggle, YesTone = Tone.Success };

    /// <summary>Two round signs.</summary>
    public static ConfirmStyle Radio { get; } = new() { Shape = ConfirmShape.Radio };

    /// <summary>Two rows, for long answers.</summary>
    public static ConfirmStyle Rows { get; } = new() { Shape = ConfirmShape.Rows };

    /// <summary>Two buttons in a frame.</summary>
    public static ConfirmStyle Boxed { get; } = new() { Shape = ConfirmShape.Buttons, Question = PromptStyles.Boxed };

    /// <summary>For something that cannot be undone: a frame, a red yes, and no is marked at the start.</summary>
    public static ConfirmStyle Danger { get; } = new()
    {
        Shape = ConfirmShape.Buttons,
        YesTone = Tone.Error,
        NoTone = Tone.Default,
        Careful = true,
        Question = PromptStyles.Boxed with { Tone = Tone.Error, Frame = PaneStyles.Heavy },
    };

    /// <summary>ASCII characters only.</summary>
    public static ConfirmStyle Ascii { get; } = new() { Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ConfirmStyle> All { get; } = [Simple, Buttons, Toggle, Radio, Rows, Boxed, Danger, Ascii];
}

/// <summary>
/// Asks a yes/no question: <c>new Confirm("Deploy now?").Default(true).Ask()</c>. The keys y and n answer at once,
/// the arrows move and Enter takes the marked answer. The short way is <c>UI.Confirm("Deploy now?")</c>.
/// </summary>
public sealed partial class Confirm : Prompt<Confirm, bool>
{
    private ConfirmStyle? _look;
    private string _yes = "Yes", _no = "No";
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
    public Confirm Yes(string text)
    {
        _yes = string.IsNullOrWhiteSpace(text) ? "Yes" : text;
        return this;
    }

    /// <summary>Sets the text of the second answer. Its first letter is its key.</summary>
    public Confirm No(string text)
    {
        _no = string.IsNullOrWhiteSpace(text) ? "No" : text;
        return this;
    }

    /// <summary>Applies a preset from <see cref="ConfirmStyles"/>.</summary>
    public Confirm Style(ConfirmStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The marked answer.</summary>
    private bool Value => _moved ?? (HasDefault && DefaultValue);

    // In a look for danger "yes" is never the answer of a user who only presses Enter.
    private protected override bool HasDefault => base.HasDefault && _word is null && !(DefaultValue && Shape.Careful);

    private protected override bool IsCareful => Shape.Careful;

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

    private protected override Row Describe(bool answer, UiTheme theme) => RowKit.Of(answer ? _yes : _no, (answer ? theme.SuccessStyle : theme.TextStyle).WithBold(false));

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

    private bool? Letter(char typed)
    {
        typed = char.ToUpperInvariant(typed);
        if (typed == char.ToUpperInvariant(_yes[0])) return true;
        if (typed == char.ToUpperInvariant(_no[0])) return false;
        return typed switch { 'Y' => true, 'N' => false, _ => null };
    }

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (_typed is not null) return ReadWord(line);
        if (line.Length == 0 && HasDefault) return null;
        bool? yes = Answers.YesOrNo(line) ?? (string.Equals(line, _yes, StringComparison.OrdinalIgnoreCase) ? true
            : string.Equals(line, _no, StringComparison.OrdinalIgnoreCase) ? false
            : line.Length == 1 ? Letter(line[0]) : null);
        _moved = yes ?? _moved;
        return yes is null ? "Please answer yes or no." : null;
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        if (_typed is not null) return WordParts(theme, active);
        if (UI.Plain)
        {
            Row choice = RowKit.Of(HasDefault ? $"({_yes} or {_no}, Enter is {(Value ? _yes : _no)})" : $"({_yes} or {_no})", theme.MutedStyle);
            return With(theme, field: _ => choice, fieldRoom: choice.Columns(), gap: " ");
        }

        ConfirmShape shape = Shape.Shape;
        if (shape == ConfirmShape.Rows && !InForm) return With(theme, body: (_, _) => [Line(true, theme, active), Line(false, theme, active)], keys: Keys(theme, "↑↓"));
        Row answers = shape switch
        {
            ConfirmShape.Letters => Letters(theme),
            ConfirmShape.Buttons => PromptLook.Button(_yes, Value, theme, Shape.YesTone).Put("  ", default).Put(PromptLook.Button(_no, !Value, theme, Shape.NoTone)),
            ConfirmShape.Toggle => Toggle(theme),
            _ => Radio(true, theme).Put("   ", default).Put(Radio(false, theme)),
        };
        return With(theme, field: room => answers.Columns() <= room ? [.. answers] : Letters(theme), fieldRoom: answers.Columns(), gap: shape == ConfirmShape.Letters ? " " : null,
            keys: shape == ConfirmShape.Letters ? null : Keys(theme, "←→"));
    }

    private Func<int, Row> Keys(UiTheme theme, string arrows) =>
        room => PromptLook.Keys(room, string.Empty, theme, (arrows, "move"), ("Enter", "take"), ($"{char.ToLowerInvariant(_yes[0])}/{char.ToLowerInvariant(_no[0])}", "answer"));

    private UiStyle Color(bool yes, UiTheme theme) => (yes ? Shape.YesTone : Shape.NoTone).Style(theme).WithBold(false);

    /// <summary>[Y/n]: the big letter is the answer for Enter.</summary>
    private Row Letters(UiTheme theme)
    {
        char yes = char.ToLowerInvariant(_yes[0]), no = char.ToLowerInvariant(_no[0]);
        return RowKit.Of("[", theme.MutedStyle)
            .Put(Value ? char.ToUpperInvariant(yes).ToString() : yes.ToString(), Value ? Color(true, theme).Bold() : theme.MutedStyle)
            .Put("/", theme.MutedStyle)
            .Put(Value ? no.ToString() : char.ToUpperInvariant(no).ToString(), Value ? theme.MutedStyle : Color(false, theme).Bold())
            .Put("]", theme.MutedStyle);
    }

    private Row Toggle(UiTheme theme) => RowKit.Of(_no, Value ? theme.MutedStyle : theme.TextStyle.Bold())
        .Put(" ", default)
        .Put(Value ? "━━●" : "●──", Value ? Color(true, theme) : theme.MutedStyle)
        .Put(" ", default)
        .Put(_yes, Value ? Color(true, theme).Bold() : theme.MutedStyle);

    private Row Radio(bool yes, UiTheme theme)
    {
        bool on = yes == Value;
        return RowKit.Of(on ? "◉ " : "○ ", on ? Color(yes, theme) : theme.MutedStyle).Put(yes ? _yes : _no, on ? Color(yes, theme).Bold() : theme.TextStyle);
    }

    private Row Line(bool yes, UiTheme theme, bool active)
    {
        bool on = yes == Value;
        return RowKit.Of(on ? "❯ " : "  ", active ? Color(yes, theme).Bold() : theme.MutedStyle).Put(yes ? _yes : _no, on ? Color(yes, theme).Bold() : theme.TextStyle);
    }
}
