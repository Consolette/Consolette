using System.Buffers;

namespace Consolette;

/// <summary>Says at once what is wrong with a sign of the user, and not in the middle of the work with a broken picture.</summary>
internal static class SignCheck
{
    public static string[] Frames(string[]? icons)
    {
        if (icons is not { Length: > 0 }) throw new ArgumentException("A spinner needs at least one picture.", nameof(icons));
        for (int i = 0; i < icons.Length; i++)
        {
            if (Problem(icons[i]) is { } problem) throw new ArgumentException($"Picture {i + 1} of the spinner {problem}.", nameof(icons));
        }

        return icons; // an empty one among others is a pause, and alone it leaves only the text
    }

    public static string? Sign(string? sign, string parameter) =>
        sign is null ? null
        : sign.Length == 0 ? throw new ArgumentException($"The sign for \"{parameter}\" is empty. Leave it out to get the usual one.", parameter)
        : Problem(sign) is { } problem ? throw new ArgumentException($"The sign for \"{parameter}\" {problem}.", parameter)
        : sign;

    private static string? Problem(string? sign)
    {
        if (sign is null) return "is null";
        foreach (char c in sign)
        {
            if (char.IsControl(c)) return c is '\n' or '\r' ? "has more than one line" : c == '\e' ? "has the codes of a color in it, but the color comes from the style" : "has a control character in it";
        }

        for (ReadOnlySpan<char> rest = sign; rest.Length > 0;)
        {
            if (System.Text.Rune.DecodeFromUtf16(rest, out _, out int used) != OperationStatus.Done) return "is only half of a character";
            rest = rest[used..];
        }

        return null;
    }
}
