using System.Globalization;

namespace Consolette;

/// <summary>Reads the name of a language: "sl", "de-AT", or "sl_SI.UTF-8" of the terminal.</summary>
internal static class LanguageName
{
    private static readonly string[] Variables = ["LC_ALL", "LC_MESSAGES", "LANG"];

    /// <summary>"sl_SI.UTF-8" is "sl-si". Null for a text that is not the name of a language.</summary>
    public static string? Read(string name)
    {
        int end = name.AsSpan().IndexOfAny('.', '@');
        name = (end < 0 ? name : name[..end]).Trim().Replace('_', '-').ToLowerInvariant();
        if (name is "c" or "posix") return "en";
        string first = name.Split('-')[0];
        return first.Length is 2 or 3 && name.All(c => c == '-' || char.IsAsciiLetterOrDigit(c)) && first.All(char.IsAsciiLetter) ? name : null;
    }

    /// <summary>
    /// The language of the user: the first of the variables that is set, as every tool in a terminal does it, else the one of
    /// the computer.
    /// </summary>
    public static string OfUser(Func<string, string?> variable)
    {
        foreach (string name in Variables)
        {
            if (variable(name) is { Length: > 0 } value) return Read(value) ?? "en";
        }

        return Read(CultureInfo.CurrentUICulture.Name) ?? "en";
    }
}
