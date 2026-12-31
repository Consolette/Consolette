namespace Consolette;

/// <summary>Where the answers of the questions come from.</summary>
public enum PromptInput
{
    /// <summary>
    /// The keyboard when the input of the program is a terminal. When it is a pipe, every question takes one line of it.
    /// A question that finds no line any more and has no default is asked on the terminal, when somebody sits at one.
    /// </summary>
    Auto,

    /// <summary>
    /// Always the keyboard, also when the input is a pipe or a file: <c>cat names.txt | tool</c> can read the names
    /// and still ask a person. This is the right one for tools in shell scripts.
    /// </summary>
    Terminal,

    /// <summary>Always one line per question, without drawing. For very simple terminals and for tests of scripts.</summary>
    Lines,
}

/// <summary>What is the same for all questions of a program. Use it through <c>UI.Prompts</c>.</summary>
public sealed class PromptSettings
{
    private readonly PromptSettings? _all;
    private PromptInput? _input;
    private bool? _showKeys;

    /// <param name="all">The ones of the whole program, for everything that is not set here.</param>
    internal PromptSettings(PromptSettings? all = null) => _all = all;

    /// <summary>
    /// Where the answers come from. A question is never written into a redirected output: it goes to the error stream
    /// or straight to the terminal, so <c>name=$(tool)</c> gets only the answer.
    /// </summary>
    public PromptInput Input { get => _input ?? _all?.Input ?? PromptInput.Auto; set => _input = value; }

    /// <summary>The look of all questions that have no own one.</summary>
    public PromptStyle Style { get => field ?? _all?.Style ?? PromptStyles.Simple; set => field = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>The look of all lists that have no own one.</summary>
    public SelectStyle ListStyle { get => field ?? _all?.ListStyle ?? SelectStyles.Pointer; set => field = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>The look of all yes/no questions that have no own one.</summary>
    public ConfirmStyle ConfirmStyle { get => field ?? _all?.ConfirmStyle ?? ConfirmStyles.Simple; set => field = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>Shows the line with the keys below lists and forms.</summary>
    public bool ShowKeys { get => _showKeys ?? _all?.ShowKeys ?? true; set => _showKeys = value; }
}
