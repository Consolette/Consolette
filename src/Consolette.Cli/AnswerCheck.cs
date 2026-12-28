using System.Text.RegularExpressions;

namespace Consolette.Cli;

/// <summary>Which answers are good. A pattern is for <c>cui ask</c> and <c>cui form</c>: <c>--match '^[0-9]+$' --hint "Only digits"</c>.</summary>
internal sealed record AnswerCheck(bool Required, string? Match, string? Hint)
{
    /// <summary>The options, for <c>Group</c>.</summary>
    public static UiOptions<AnswerCheck> Options(UiCommand command) => command
        .Flag("required", "Do not take an empty answer")
        .Option<string?>("match", "Ask again until the answer fits this regular expression", null).Called("pattern")
        .Option<string?>("hint", "With --match: what to say when it does not fit", null).Called("text")
        .As((required, pattern, hint) => new AnswerCheck(required, pattern, hint));

    /// <summary>Gives null for an answer that fits, else what to say. Null without a pattern.</summary>
    public Func<string, string?>? Fits()
    {
        if (Match is null) return Hint is null ? null : throw new UiAppException("--hint needs --match: it is what to say when the answer does not fit.", 2);
        Regex regex;
        try
        {
            regex = new Regex(Match, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException e)
        {
            throw new UiAppException($"--match \"{Match}\" is no correct pattern: {e.Message}", 2);
        }

        return answer => IsGood(regex, answer) ? null : Hint ?? $"The answer has to fit {Match}";
    }

    private static bool IsGood(Regex regex, string answer)
    {
        try
        {
            return regex.IsMatch(answer);
        }
        catch (RegexMatchTimeoutException)
        {
            return false; // some patterns need for ever for a long text
        }
    }
}
