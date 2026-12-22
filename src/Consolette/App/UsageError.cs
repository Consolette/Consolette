namespace Consolette;

/// <summary>The command was written wrong: exit code 2.</summary>
internal sealed class UsageError : UiAppException
{
    public UsageError(string message, string? more = null)
        : base(message, 2) => More = more;
}
