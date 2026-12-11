namespace Consolette;

/// <summary>Where the answers of the questions come from.</summary>
public enum PromptInput
{
    /// <summary>
    /// The keyboard when the input of the program is a terminal. When it is a pipe, every question takes one line of it.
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
    private PromptStyle _style = PromptStyles.Simple;
    private SelectStyle _listStyle = SelectStyles.Pointer;
    private ConfirmStyle _confirmStyle = ConfirmStyles.Simple;

    internal PromptSettings()
    {
    }

    /// <summary>
    /// Where the answers come from. A question is never written into a redirected output: it goes to the error stream
    /// or straight to the terminal, so <c>name=$(tool)</c> gets only the answer.
    /// </summary>
    public PromptInput Input { get; set; }

    /// <summary>The look of all questions that have no own one.</summary>
    public PromptStyle Style { get => _style; set => _style = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>The look of all lists that have no own one.</summary>
    public SelectStyle ListStyle { get => _listStyle; set => _listStyle = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>The look of all yes/no questions that have no own one.</summary>
    public ConfirmStyle ConfirmStyle { get => _confirmStyle; set => _confirmStyle = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>Shows the line with the keys below lists and forms.</summary>
    public bool ShowKeys { get; set; } = true;
}
