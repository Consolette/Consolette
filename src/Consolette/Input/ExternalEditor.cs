using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Consolette;

/// <summary>Opens a text in the editor of the user, the way git does it: the command comes from VISUAL or EDITOR.</summary>
internal static class ExternalEditor
{
    /// <summary>The command of the user, for example "code --wait", or an empty text.</summary>
    public static string Command =>
        Environment.GetEnvironmentVariable("VISUAL") is { } visual && !string.IsNullOrWhiteSpace(visual) ? visual.Trim()
        : Environment.GetEnvironmentVariable("EDITOR")?.Trim() ?? string.Empty;

    /// <summary>Edits the text and waits for the end of the editor. Returns what is wrong, or null.</summary>
    public static string? Edit(string command, ref string text)
    {
        // A folder of its own that nobody else can read: the text can be a secret.
        DirectoryInfo? folder = null;
        try
        {
            folder = Directory.CreateTempSubdirectory("text-");
            string file = Path.Combine(folder.FullName, "text.txt");
            File.WriteAllText(file, text);
            using Process editor = Process.Start(StartInfo(command, file)) ?? throw new InvalidOperationException();
            editor.WaitForExit();
            if (editor.ExitCode != 0) return Said($"The editor \"{command}\" ended with an error, so the text is as before");
            text = Clean(File.ReadAllText(file));
            return null;
        }
        catch (Exception problem) when (problem is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return Said($"The editor \"{command}\" does not start");
        }
        finally
        {
            try
            {
                folder?.Delete(recursive: true);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // The editor still holds the file. The system cleans its folder for such files by itself.
            }
        }
    }

    /// <summary>A text from a file or a pipe: one kind of line end, no signs that control a terminal, no empty line at the end.</summary>
    public static string Clean(string text)
    {
        text = text.ReplaceLineEndings("\n");
        if (text.EndsWith('\n')) text = text[..^1];
        if (!text.AsSpan().ContainsAnyInRange('\0', '\b') && !text.AsSpan().ContainsAnyInRange('\v', '\x1f') && !text.Contains('\x7f')) return text;
        var clean = new StringBuilder(text.Length);
        foreach (char c in RowKit.Clean(text))
        {
            if (c is '\n' or '\t' || !char.IsControl(c)) clean.Append(c);
        }

        return clean.ToString();
    }

    private static ProcessStartInfo StartInfo(string command, string file)
    {
        // The command can have its own arguments and quotes, so a shell reads it.
        if (OperatingSystem.IsWindows()) return new ProcessStartInfo("cmd.exe", $"/d /s /c \"{command} \"{file}\"\"") { UseShellExecute = false };

        var info = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
        // When a stream of this program is a pipe, the editor still needs the terminal, if there is one.
        string streams = Console.IsInputRedirected || Console.IsOutputRedirected || Console.IsErrorRedirected
            ? "if (exec </dev/tty) 2>/dev/null; then exec </dev/tty >/dev/tty 2>/dev/tty; fi; " : string.Empty;
        foreach (string part in new[] { "-c", $"{streams}{command} \"$1\"", "sh", file }) info.ArgumentList.Add(part);
        return info;
    }
}
