using System.ComponentModel;
using System.Diagnostics;

namespace Consolette.Cli;

/// <summary>Other programs, started the way a shell does it.</summary>
internal static class Programs
{
    /// <summary>Starts a command and reads its output. The errors have the same codes as in every shell.</summary>
    /// <param name="command">The program and its words.</param>
    /// <param name="keyboard">False: it gets no input, because its questions could not be seen.</param>
    public static Process Start(string[] command, bool keyboard = true)
    {
        var start = new ProcessStartInfo(Find(command[0]), command.Skip(1)) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = !keyboard };
        try
        {
            Process process = Process.Start(start)!;
            if (!keyboard) process.StandardInput.Close();
            return process;
        }
        catch (Win32Exception)
        {
            bool exists = File.Exists(start.FileName);
            throw new UiAppException(exists ? $"\"{command[0]}\" cannot be run." : $"There is no command \"{command[0]}\".", exists ? 126 : 127);
        }
    }

    /// <summary>One line without colors and control characters.</summary>
    public static string Clean(string line) => new([.. Source.WithoutColors(line).Where(c => !char.IsControl(c))]);

    /// <summary>On Windows npm is "npm.cmd", and only a shell knows that. Elsewhere the name is enough.</summary>
    private static string Find(string name)
    {
        if (!OperatingSystem.IsWindows() || Path.HasExtension(name)) return name;
        string[] endings = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<string> folders = name.Contains('\\') || name.Contains('/') ? [""] : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        return folders.SelectMany(folder => endings.Select(ending => Path.Combine(folder, name + ending))).FirstOrDefault(File.Exists) ?? name;
    }
}
