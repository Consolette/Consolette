using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// The characters that the console can show. Nearly always these are all of them (UTF-8). A console of Windows is
/// switched to UTF-8 for the time of the program. Where another character set is wanted, for example with
/// <c>LC_ALL=de_DE.ISO8859-1</c>, lines and signs become ASCII and letters like "ä" are written in that character set.
/// </summary>
internal static class ConsoleCharset
{
    private const string Signs = "─╭✓⠋";

    private sealed record Answer(Encoding Encoding, bool HasSigns);

    private static Answer? _last;
    private static int _switched; // 1 for the normal output, 2 for the error stream: each can be a pipe
    private static Encoding? _before;

    /// <summary>Prepares the console of Windows before the first write. Everywhere else there is nothing to do.</summary>
    public static void Prepare(bool error)
    {
        if (OperatingSystem.IsWindows() && (Interlocked.Or(ref _switched, error ? 2 : 1) & (error ? 2 : 1)) == 0) SwitchOn(error);
    }

    /// <summary>The text with signs that this encoding can write.</summary>
    public static string Fit(string text, Encoding encoding)
    {
        if (HasSigns(encoding)) return text;
        text = AsciiGlyphs.Map(text);
        return Ascii.IsValid(text) ? text : InWidth(text, encoding);
    }

    /// <summary>
    /// The text as this character set shows it. What it does not know becomes "?", as often as the character has columns, so
    /// that everything behind it stays at its place.
    /// </summary>
    private static string InWidth(string text, Encoding encoding)
    {
        string shown = encoding.GetString(encoding.GetBytes(text));
        if (shown == text) return text; // nearly always: letters such as "ä"
        var all = new StringBuilder(text.Length + 8);
        for (int i = 0; i < text.Length;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int columns);
            string one = text.Substring(i, length);
            shown = encoding.GetString(encoding.GetBytes(one));
            if (shown == one || CharacterWidth.Width(shown) == columns) all.Append(shown);
            else all.Append(shown, 0, Math.Min(columns, shown.Length)).Append(' ', Math.Max(0, columns - shown.Length));
            i += length;
        }

        return all.ToString();
    }

    /// <summary>True when the bytes can go to the console as they are.</summary>
    public static bool HasSigns(Encoding encoding)
    {
        if (encoding.CodePage is 65001 or 1200 or 1201 or 12000 or 12001) return true;
        Answer? last = _last;
        if (last is null || !ReferenceEquals(last.Encoding, encoding))
            _last = last = new Answer(encoding, encoding.GetString(encoding.GetBytes(Signs)) == Signs);
        return last.HasSigns;
    }

    /// <summary>What a shell from Unix says about its pipes, for example Git Bash with <c>LANG=en_US.UTF-8</c>. Other shells of Windows say nothing.</summary>
    internal static bool PipesAreUtf8(string? all, string? letters, string? lang) =>
        Array.Find([all, letters, lang], value => value is { Length: > 0 }) is { } said
        && (said.Contains(".UTF-8", StringComparison.OrdinalIgnoreCase) || said.Contains(".UTF8", StringComparison.OrdinalIgnoreCase));

    /// <summary>UTF-8 and control codes for the console, until the program ends.</summary>
    private static void SwitchOn(bool error)
    {
        Action? switchBack = WindowsTerminal.SwitchOnCodes(error);
        if (switchBack is null && !PipesAreUtf8(Variable("LC_ALL"), Variable("LC_CTYPE"), Variable("LANG"))) return; // a pipe keeps its character set
        _before ??= Console.OutputEncoding;
        Use(new UTF8Encoding(false));
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            switchBack?.Invoke();
            Use(_before);
            _switched = 0; // somebody who still writes switches it on again
        };

        static string? Variable(string name) => Environment.GetEnvironmentVariable(name);

        static void Use(Encoding encoding)
        {
            try
            {
                if (Console.OutputEncoding.CodePage != encoding.CodePage) Console.OutputEncoding = encoding;
            }
            catch (IOException)
            {
                // A console that does not know UTF-8 gets ASCII signs, see Fit.
            }
        }
    }
}
