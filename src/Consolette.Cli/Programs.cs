using System.ComponentModel;
using System.Diagnostics;
using System.Text;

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
        Process process = Start(start, command[0]);
        if (!keyboard) process.StandardInput.Close();
        return process;
    }

    /// <summary>The same with one pipe for the output and the errors. With two nobody knows which line came first. Not for Windows.</summary>
    public static (Process Process, StreamReader Output) StartWithOnePipe(string[] command)
    {
        Process? process = null;
        Stream output = Pipe.ForBoth(() => process = Start(new ProcessStartInfo(command[0], command.Skip(1)), command[0]));
        return (process!, new StreamReader(output, new UTF8Encoding(false)));
    }

    private static Process Start(ProcessStartInfo start, string name)
    {
        try
        {
            return Process.Start(start)!;
        }
        catch (Win32Exception)
        {
            bool exists = File.Exists(start.FileName);
            throw new UiAppException(exists ? $"\"{name}\" cannot be run." : $"There is no command \"{name}\".", exists ? 126 : 127);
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
