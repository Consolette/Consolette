using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Consolette;

/// <summary>How another program went that was started with <see cref="UI.Run(string, string, string[])"/> or <see cref="TaskStep.Run(string, string[])"/>.</summary>
public sealed class ProgramRun
{
    private readonly StringBuilder _output = new(), _errors = new();

    private ProgramRun(string name) => Name = name;

    /// <summary>True when the program ended with code 0.</summary>
    public bool Ok => Code == 0;

    /// <summary>The exit code. 127 means that there is no such program, as in a shell.</summary>
    public int Code { get; private set; }

    /// <summary>What it wrote to its normal output.</summary>
    public string Output => _output.ToString();

    /// <summary>What it wrote to its error output.</summary>
    public string Errors => _errors.ToString();

    private string Name { get; }

    /// <summary>One short sentence about what went wrong.</summary>
    internal string Problem => Code == 127 ? $"There is no program \"{Name}\"" : $"{Name} ended with code {Code}";

    /// <summary>
    /// Starts the program and waits for its end. Every line that it writes is handed to <paramref name="line"/>. It has no
    /// keyboard, because its questions could not be seen. A cancelled program is ended with everything that it started.
    /// </summary>
    internal static async Task<ProgramRun> Do(ProcessStartInfo start, Action<string> line, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var run = new ProgramRun(Path.GetFileName(start.FileName));
        start.FileName = Find(start.FileName);
        (start.UseShellExecute, start.CreateNoWindow) = (false, true);
        start.RedirectStandardInput = start.RedirectStandardOutput = start.RedirectStandardError = true;
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => Take(e.Data, run._output);
        process.ErrorDataReceived += (_, e) => Take(e.Data, run._errors);
        try
        {
            process.Start();
        }
        catch (Win32Exception error)
        {
            run.Code = File.Exists(start.FileName) ? 126 : 127;
            Take(run.Code == 127 ? run.Problem : error.Message, run._errors);
            return run;
        }

        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        run.Code = process.ExitCode;
        return run;

        void Take(string? text, StringBuilder into)
        {
            if (text is null) return; // the end of the stream
            lock (into) into.AppendLine(text);
            line(text);
        }
    }

    /// <summary>On Windows npm is "npm.cmd", and only a shell knows that. Elsewhere the name is enough.</summary>
    private static string Find(string name)
    {
        if (!OperatingSystem.IsWindows() || Path.HasExtension(name)) return name;
        string[] endings = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<string> folders = name.Contains('\\') || name.Contains('/') ? [""]
            : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        return folders.SelectMany(folder => endings.Select(ending => Path.Combine(folder, name + ending))).FirstOrDefault(File.Exists) ?? name;
    }
}
