using Consolette.Rendering;

namespace Consolette;

// The language of the library.
public static partial class UI
{
    /// <summary>
    /// The language of the texts that the library itself shows. It speaks English ("en"). A language that you added with
    /// <c>UI.Words.Add("sl", words)</c> is chosen here: <c>UI.Language = "sl"</c>. "auto" takes the language of the user (LC_ALL,
    /// LC_MESSAGES, LANG), and in a page of <c>UI.Serve</c> the one of the browser. Your own texts never change.
    /// </summary>
    public static string Language
    {
        get => Words.Language;
        set => Words.Language = !string.Equals(value, "auto", StringComparison.OrdinalIgnoreCase) ? value
            : Visitor.Now is { } person ? Words.BestOf(person.Speaks) : LanguageName.OfUser(TerminalDetection.Env);
    }

    /// <summary>
    /// The texts of the library: <c>UI.Words["move"] = "go"</c> changes one of them, <c>UI.Words.Add("sl", words)</c> adds a language.
    /// </summary>
    public static UiWords Words { get; } = new();
}
