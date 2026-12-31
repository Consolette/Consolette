namespace Consolette;

/// <summary>The line of a <see cref="CommandShell"/>: commands, options and values are suggested, and the older lines come back.</summary>
internal sealed class ShellLine : WordPrompt<ShellLine, string>
{
    private static readonly PromptStyle Quiet = new() { Mark = string.Empty, DoneMark = string.Empty, CancelMark = string.Empty, Gap = " " };

    private readonly CommandDefinition _root;
    private readonly CommandSuggestions _suggestions;
    private bool _ended;

    public ShellLine(CommandDefinition root) : base(UI.Line().Accent(root.Shell!.TrimEnd()), null)
    {
        _root = root;
        _suggestions = new CommandSuggestions(root);
        Style(UI.Prompts.Style.Ascii ? Quiet with { Ascii = true } : Quiet);
        History(root.Name);
        Colors = new TypedColors("bash");
    }

    /// <summary>The next line, or null when the user leaves the shell.</summary>
    public string? Next(CancellationToken cancellationToken)
    {
        try
        {
            string line = Ask(cancellationToken);
            return _ended ? null : line;
        }
        catch (OperationCanceledException)
        {
            return null; // the terminal was closed, or the program ends
        }
    }

    private protected override string WaitsFor => string.Empty;

    private protected override bool HasSuggestions => true;

    private protected override void LookUp(SuggestList list, bool all) => _suggestions.Fill(list, Text, CursorPosition, all);

    private protected override bool Use(ConsoleKeyInfo key)
    {
        // The end of the input, as in every shell.
        if (key is { Key: ConsoleKey.D, Modifiers: ConsoleModifiers.Control } && Text.Length == 0)
        {
            _ended = AnswersNow = true;
            return true;
        }

        return base.Use(key);
    }

    /// <summary>Esc never leaves the shell. It takes the typed line away.</summary>
    private protected override bool Escaped()
    {
        if (!base.Escaped()) Interrupted();
        return true;
    }

    private protected override bool Interrupted()
    {
        base.Escaped();
        Reset();
        return true;
    }

    private protected override bool TryParse(string text, out string answer, out string problem)
    {
        (answer, problem) = (text, string.Empty);
        return true;
    }

    private protected override string TextOf(string answer) => answer;

    private protected override bool TryEmpty(out string answer, out string problem) => TryParse(string.Empty, out answer, out problem);

    private protected override Row Describe(string answer, UiTheme theme) => RowKit.Of(_ended ? "exit" : RowKit.Clean(answer), theme.TextStyle);

    private protected override void Clear()
    {
        base.Clear();
        _suggestions.Forget();
        _ended = false;
    }

    private protected override bool Keeps(string text) => !CommandShell.IsEnd(_root, text.Trim()) && !_suggestions.HasSecret(text);
}
