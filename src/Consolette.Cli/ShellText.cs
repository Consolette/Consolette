using System.Buffers;

namespace Consolette.Cli;

/// <summary>Writes a text so that a shell reads exactly this text, whatever stands in it.</summary>
internal static class ShellText
{
    private static readonly SearchValues<char> Safe = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-+.,:/@%=");

    /// <summary>True for a name that a variable can have.</summary>
    public static bool IsName(string text) => text.Length > 0 && !char.IsAsciiDigit(text[0]) && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    /// <summary>For sh, bash and zsh. A word without special signs stays as it is.</summary>
    public static string Quote(string text) => IsSafe(text) ? text : "'" + text.Replace("'", "'\\''", StringComparison.Ordinal) + "'";

    /// <summary>For fish: there "\" is a special sign inside of quotes too.</summary>
    public static string QuoteFish(string text) => IsSafe(text) ? text : "'" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal) + "'";

    // In zsh "=ls" is the path of the program ls.
    private static bool IsSafe(string text) => text.Length > 0 && text[0] != '=' && !text.AsSpan().ContainsAnyExcept(Safe);
}
