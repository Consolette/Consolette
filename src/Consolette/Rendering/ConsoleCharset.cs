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
    public static string Fit(string text, Encoding encoding) => HasSigns(encoding) ? text : AsciiGlyphs.Map(text);

    /// <summary>True when the bytes can go to the console as they are.</summary>
    public static bool HasSigns(Encoding encoding)
    {
        if (encoding.CodePage is 65001 or 1200 or 1201 or 12000 or 12001) return true;
        Answer? last = _last;
        if (last is null || !ReferenceEquals(last.Encoding, encoding))
            _last = last = new Answer(encoding, encoding.GetString(encoding.GetBytes(Signs)) == Signs);
        return last.HasSigns;
    }

    /// <summary>UTF-8 and control codes for the console, until the program ends.</summary>
    private static void SwitchOn(bool error)
    {
        if (WindowsTerminal.SwitchOnCodes(error) is not { } switchBack) return; // a pipe keeps its character set
        _before ??= Console.OutputEncoding;
        Use(new UTF8Encoding(false));
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            switchBack();
            Use(_before);
            _switched = 0; // somebody who still writes switches it on again
        };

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
