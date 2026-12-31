using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Consolette;

/// <summary>How another program went that was started with <see cref="UI.Run(StyledLine, string, string[])"/> or <see cref="TaskStep.Run(string, string[])"/>.</summary>
public sealed partial class ProgramRun
{
    /// <summary>What a program left behind, such as a server, can keep its output open for ever. So this waits only as long as lines come, and never longer.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400), MostRest = TimeSpan.FromSeconds(3);

    private readonly StringBuilder _output = new(), _errors = new();
    private readonly Lock _gate = new();
    private readonly Action<string> _line;
    private string? _problem; // why it did not begin
    private int _most = int.MaxValue; // so many characters of each output are kept
    private long _left; // and so many were not
    private long _heard; // when the last line came
    private bool _over;

    private ProgramRun(string name, Action<string> line) => (Name, _line) = (name, line);

    /// <summary>True when the program ended with code 0.</summary>
    public bool Ok => Code == 0;

    /// <summary>The exit code. 127 means that there is no such program and 126 that it could not begin, as in a shell.</summary>
    public int Code { get; private set; }

    /// <summary>What it wrote to its normal output.</summary>
    public string Output => _output.ToString();

    /// <summary>What it wrote to its error output.</summary>
    public string Errors => _errors.ToString();

    /// <summary>So many characters were too many to be kept.</summary>
    internal long Left => _left;

    private string Name { get; }

    /// <summary>False when it could not begin, so the code is not one of the program.</summary>
    internal bool Began => _problem is null;

    /// <summary>One short sentence about what went wrong.</summary>
    internal string Problem => _problem ?? Said($"{Name} ended with code {Code}");

    /// <summary>
    /// Starts the program and waits for its end. Every line that it writes is handed to <paramref name="line"/>. It has no
    /// keyboard, because its questions could not be seen. A cancelled program is ended with everything that it started. What it
    /// left behind when it ended by itself goes on.
    /// </summary>
    /// <param name="start">What to start.</param>
    /// <param name="line">Gets every line.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <param name="patience">With it a cancelled program gets Ctrl+C first, and it is ended when this is over.</param>
    /// <param name="most">So many characters of each output are kept.</param>
    internal static async Task<ProgramRun> Do(ProcessStartInfo start, Action<string> line, CancellationToken cancellationToken, Func<Task>? patience = null, int most = int.MaxValue)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var run = new ProgramRun(Path.GetFileName(start.FileName), line) { _most = most };
        if (start.WorkingDirectory is { Length: > 0 } folder && !Directory.Exists(folder)) return run.Fails(126, Said($"There is no folder \"{folder}\""));
        start.FileName = Find(start.FileName);
        (start.UseShellExecute, start.CreateNoWindow) = (false, true);
        start.RedirectStandardInput = start.RedirectStandardOutput = start.RedirectStandardError = true;
        Encoding? usual = OperatingSystem.IsWindows() ? null : Encoding.UTF8;
        ChildWatch others = ChildWatch.Begin();
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        var exit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exit.TrySetResult();
        try
        {
            process.Start();
        }
        catch (Win32Exception error)
        {
            process.Dispose();
            return File.Exists(start.FileName) ? run.Fails(126, Said($"\"{run.Name}\" could not begin: {error.Message}")) : run.Fails(127, Said($"There is no program \"{run.Name}\""));
        }

        using WindowsJob? job = OperatingSystem.IsWindows() ? WindowsJob.For(process) : null;
        process.StandardInput.Close();
        LineCutter output = new(start.StandardOutputEncoding ?? usual, line => run.Take(line, run._output)), errors = new(start.StandardErrorEncoding ?? usual, line => run.Take(line, run._errors));
        var reader = new ProgramReader(process, output, errors);
        try
        {
            await exit.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (patience is not null && Interrupt(process)) await Task.WhenAny(exit.Task, patience()).ConfigureAwait(false);
            if (job?.End() == true) process.Dispose();
            else End(process);
            lock (run._gate) run._over = true; // nobody wants its last words any more
            throw;
        }

        job?.LetGo();
        run.Code = process.ExitCode;
        process.Dispose(); // the reader goes on, or a server that was left behind would end with its next line
        await run.Rest(reader).ConfigureAwait(false);
        others.End();
        return run;
    }

    /// <summary>Takes the last lines. The program wrote all of its own before it ended, so none of them is lost on a busy computer.</summary>
    private async Task Rest(ProgramReader reader)
    {
        await reader.ReadNow().ConfigureAwait(false);
        long began = Stopwatch.GetTimestamp();
        Volatile.Write(ref _heard, began);
        while (!reader.Over.IsCompleted && Stopwatch.GetElapsedTime(Volatile.Read(ref _heard)) < Quiet && Stopwatch.GetElapsedTime(began) < MostRest)
        {
            await Task.WhenAny(reader.Over, Task.Delay(Quiet / 8)).ConfigureAwait(false);
            await reader.ReadNow().ConfigureAwait(false);
        }

        lock (_gate) _over = true;
    }

    /// <summary>What Ctrl+C does, for a program that has no terminal. Windows knows it only for programs that share a window.</summary>
    private static bool Interrupt(Process process) => !OperatingSystem.IsWindows() && kill(process.Id, 2) == 0;

    [LibraryImport("libc")]
    private static partial int kill(int process, int signal);

    private static void End(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or AggregateException)
        {
            // It has just ended by itself.
        }

        process.Dispose();
    }

    private ProgramRun Fails(int code, string problem)
    {
        (Code, _problem) = (code, problem);
        Take(problem, _errors);
        return this;
    }

    private void Take(string text, StringBuilder into)
    {
        Volatile.Write(ref _heard, Stopwatch.GetTimestamp());
        lock (_gate)
        {
            if (_over) return;
            int room = Math.Clamp(_most - into.Length, 0, text.Length);
            _left += text.Length - room;
            if (room == text.Length) into.AppendLine(text);
            else into.Append(text, 0, room);
        }

        _line(text);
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
