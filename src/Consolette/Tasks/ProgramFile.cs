using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Consolette;

/// <summary>
/// Starts a program the way a shell does it. On Windows npm is "npm.cmd", and the system lets "cmd.exe" run such a file. That one reads quotes, % and &amp;
/// in its own way, and .NET writes the words for other programs. So a batch file gets a line of its own here, or a word could begin another command.
/// The command cui has this file too.
/// </summary>
internal static class ProgramFile
{
    /// <summary>Signs that cmd.exe leaves as they are. A word with any other one needs quotes.</summary>
    private const string Harmless = @"#$*+-./:?@\_";

    /// <summary>Starts it. False when a batch file cannot get these words, then nothing has begun.</summary>
    /// <exception cref="Win32Exception">There is no such program, or it cannot be run.</exception>
    public static bool Start(Process process)
    {
        ProcessStartInfo start = process.StartInfo;
        if (OperatingSystem.IsWindows()) start.FileName = Find(start.FileName);
        if (!OperatingSystem.IsWindows() || !IsBatch(start.FileName) || start.ArgumentList.Count == 0)
        {
            process.Start();
            return true;
        }

        string file = start.FileName;
        string[] words = [.. start.ArgumentList];
        if (LineFor(Whole(file), words) is not { } line) return false;
        try
        {
            start.ArgumentList.Clear();
            (start.FileName, start.Arguments) = (Path.Combine(Environment.SystemDirectory, "cmd.exe"), line);
            if (!File.Exists(Whole(file))) start.FileName = Whole(file); // the error is about this file and not about cmd.exe
            process.Start();
            return true;
        }
        finally
        {
            // Whoever starts it once more begins with the same words.
            (start.FileName, start.Arguments) = (file, string.Empty);
            foreach (string word in words) start.ArgumentList.Add(word);
        }
    }

    /// <summary>
    /// What cmd.exe gets for a batch file with these words, or null when there is no safe way to write them: a line cannot go on after its end, and
    /// nobody knows how a script with such a name reads itself.
    /// </summary>
    internal static string? LineFor(string file, IReadOnlyList<string> words)
    {
        if (file.Any("\"%^\r\n\0".Contains)) return null;
        var line = new StringBuilder($"/e:ON /v:OFF /d /c \"\"{file}\"");
        foreach (string word in words)
        {
            if (word.AsSpan().IndexOfAny('\r', '\n', '\0') >= 0) return null;
            line.Append(' ');
            Append(line, word);
        }

        return line.Append('"').ToString();
    }

    private static void Append(StringBuilder line, string word)
    {
        // A \ at the end would take the quote behind it, when the script writes one there.
        bool needsQuotes = word.Length == 0 || word[^1] == '\\';
        foreach (char c in word) needsQuotes |= char.IsAscii(c) ? !char.IsAsciiLetterOrDigit(c) && !Harmless.Contains(c) : char.IsControl(c);
        if (needsQuotes) line.Append('"');
        int before = 0; // so many \ stand directly before
        foreach (char c in word)
        {
            if (c == '"') line.Append('\\', before).Append('"'); // two quotes are one that belongs to the word
            else if (c == '%') line.Append("%%cd:~,"); // with the next % this is a variable without any letter, so "%PATH%" stays as it is
            line.Append(c);
            before = c == '\\' ? before + 1 : 0;
        }

        if (needsQuotes) line.Append('\\', before).Append('"');
    }

    /// <summary>The system takes no dots and blanks at the end of a name, so "run.cmd." is a batch file too.</summary>
    internal static bool IsBatch(string file)
    {
        string name = file.TrimEnd(' ', '.');
        return name.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The whole path of a batch file, from the places where the system looks for a program.</summary>
    private static string Whole(string file)
    {
        if (HasFolder(file)) return Path.GetFullPath(file);
        string[] first = [AppContext.BaseDirectory, Environment.CurrentDirectory, Environment.SystemDirectory];
        foreach (string folder in (IEnumerable<string>)[.. first, .. Folders()])
        {
            string path = Path.GetFullPath(Path.Combine(folder, file));
            if (File.Exists(path)) return path;
        }

        return Path.GetFullPath(file);
    }

    /// <summary>On Windows npm is "npm.cmd", and only a shell knows that. Elsewhere the name is enough.</summary>
    private static string Find(string name)
    {
        if (Path.HasExtension(name)) return name;
        string[] endings = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (string folder in HasFolder(name) ? [""] : Folders())
        {
            foreach (string ending in endings)
            {
                string path = Path.Combine(folder, name + ending);
                if (File.Exists(path)) return path;
            }
        }

        return name;
    }

    private static bool HasFolder(string name) => name.Contains('\\') || name.Contains('/');

    private static string[] Folders() => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
}
