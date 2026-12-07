namespace Consolette;

/// <summary>
/// Ends the program with a message for the user, without a stack trace:
/// <c>throw new UiAppException("The server does not answer.", 3)</c>.
/// </summary>
/// <param name="message">What went wrong, for the person at the terminal.</param>
/// <param name="exitCode">The exit code of the program.</param>
public class UiAppException(string message, int exitCode = 1) : Exception(message)
{
    /// <summary>The exit code of the program.</summary>
    public int ExitCode { get; } = exitCode;

    /// <summary>More lines below the message, for example what is possible.</summary>
    public string? More { get; init; }

    /// <summary>
    /// For a name that does not exist. It finds the nearest one and lists what is possible:
    /// <c>throw UiAppException.Unknown("column", "sise", ["name", "size"])</c> says "Did you mean size?".
    /// </summary>
    public static UiAppException Unknown(string kind, string typed, IEnumerable<string> possible)
    {
        string[] all = [.. possible];
        return new UiAppException($"There is no {kind} \"{typed}\".{Nearest.Hint(typed, all)}", 2) { More = $"Possible: {string.Join(", ", all)}" };
    }
}

/// <summary>The command was written wrong: exit code 2.</summary>
internal sealed class UsageError : UiAppException
{
    public UsageError(string message, string? more = null)
        : base(message, 2) => More = more;
}
