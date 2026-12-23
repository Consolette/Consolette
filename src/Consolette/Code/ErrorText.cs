namespace Consolette;

/// <summary>The message of an exception.</summary>
internal static class ErrorText
{
    /// <summary>The message. An own exception can throw while it makes its message; the error that is shown is worth more than that one.</summary>
    public static string Of(Exception error)
    {
        try
        {
            return error.Message ?? string.Empty;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return $"(no message: it throws {e.GetType().Name})";
        }
    }
}
