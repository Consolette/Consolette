namespace Consolette;

/// <summary>Asks for a secret text: <c>new PasswordBox("Password").Ask()</c>. The answer is never shown, also not its length afterwards.</summary>
public sealed partial class PasswordBox : TextPrompt<PasswordBox, string>
{
    private string _mask = "•";

    /// <summary>Creates the question.</summary>
    public PasswordBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader) => (Editor.OneWord, Editor.IsSecret) = (true, true);

    /// <summary>Creates a password field that reads from <paramref name="reader"/>.</summary>
    public PasswordBox(IInputReader reader) : this(null, reader)
    {
    }

    /// <summary>Sets the character that stands for every typed one.</summary>
    public PasswordBox Mask(char mask)
    {
        _mask = mask.ToString();
        Editor.CanMark = true;
        return this;
    }

    /// <summary>Shows nothing at all while typing, so nobody sees how long the password is.</summary>
    public PasswordBox ShowNothing()
    {
        _mask = string.Empty;
        Editor.CanMark = false; // nobody would see what is marked
        return this;
    }

    /// <summary>The user has to type something.</summary>
    public PasswordBox Required(StyledLine? message = null)
    {
        Needed = message.Or(Said("Please type the password"));
        return this;
    }

    // One bullet alone would be the beginning of an item there.
    private protected override string? MaskText => _isShown ? null : UI.Plain && _mask == "•" ? "*" : _mask;

    private protected override bool IsSecret => true;

    private protected override string Aside => HasDefault ? Said("Enter keeps the old one") : string.Empty;

    private protected override bool TryRead(out string answer, out string problem)
    {
        answer = Text.Length == 0 && _first is null && HasDefault ? DefaultValue : Text;
        problem = answer.Length == 0 && Needed is not null ? Said(Needed) : string.Empty;
        if (problem.Length == 0) problem = NotTwice();
        return problem.Length == 0;
    }

    private protected override Row Describe(string answer, UiTheme theme) =>
        RowKit.Of(answer.Length == 0 ? Said("(empty)") : RowKit.Repeat(_mask.Length == 0 ? '•' : _mask[0], 8), theme.MutedStyle);
}
