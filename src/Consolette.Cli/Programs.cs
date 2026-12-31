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
        var start = new ProcessStartInfo(command[0], command.Skip(1)) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = !keyboard };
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
        var process = new Process { StartInfo = start };
        try
        {
            if (ProgramFile.Start(process)) return process;
        }
        catch (Win32Exception)
        {
            bool exists = File.Exists(start.FileName);
            throw new UiAppException(exists ? $"\"{name}\" cannot be run." : $"There is no command \"{name}\".", exists ? 126 : 127);
        }

        throw new UiAppException($"\"{name}\" is a batch file, and it cannot get a text with several lines.", 126);
    }

    /// <summary>One line without colors and control characters.</summary>
    public static string Clean(string line) => new([.. Source.WithoutColors(line).Where(c => !char.IsControl(c))]);
}
