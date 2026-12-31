using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;
using Consolette.Rendering;

namespace Consolette;

/// <summary>How another program went that was started with <see cref="UI.Run(StyledLine, string, string[])"/> or <see cref="TaskStep.Run(string, string[])"/>.</summary>
public sealed partial class ProgramRun
{
    /// <summary>
    /// After the end of the program its last lines are on their way for a moment. A program that it left behind, such as a server, can
    /// keep the output open for ever, so this waits only as long as lines come, and never longer than <see cref="MostRest"/>.
    /// </summary>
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
        // On Windows every byte comes as one sign at first, see Letters.
        bool mixedOutput = OperatingSystem.IsWindows() && start.StandardOutputEncoding is null, mixedErrors = OperatingSystem.IsWindows() && start.StandardErrorEncoding is null;
        if (mixedOutput) start.StandardOutputEncoding = Encoding.Latin1;
        if (mixedErrors) start.StandardErrorEncoding = Encoding.Latin1;
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        var exit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exit.TrySetResult();
        if (!OperatingSystem.IsWindows())
        {
            process.OutputDataReceived += (_, e) => run.Take(e.Data, run._output);
            process.ErrorDataReceived += (_, e) => run.Take(e.Data, run._errors);
        }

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
        Task? read = null;
        if (OperatingSystem.IsWindows())
        {
            read = Task.WhenAll(
                Listen(process.StandardOutput, line => run.Take(mixedOutput ? Letters(line) : line, run._output)),
                Listen(process.StandardError, line => run.Take(mixedErrors ? Letters(line) : line, run._errors)));
        }
        else
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        try
        {
            await exit.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (patience is not null && Interrupt(process)) await Task.WhenAny(exit.Task, patience()).ConfigureAwait(false);
            if (job?.End() == true) process.Dispose();
            else End(process);
            throw;
        }

        job?.LetGo();
        run.Code = process.ExitCode;
        // The end of the output. It is not disposed before, or a server that was left behind would end with its next line.
        Task all = read ?? process.WaitForExitAsync(CancellationToken.None);
        _ = all.ContinueWith(_ => process.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        await run.Rest(all).ConfigureAwait(false);
        return run;
    }

    /// <summary>Waits for the last lines.</summary>
    private async Task Rest(Task all)
    {
        long began = Stopwatch.GetTimestamp();
        Volatile.Write(ref _heard, began);
        while (!all.IsCompleted && Stopwatch.GetElapsedTime(Volatile.Read(ref _heard)) < Quiet && Stopwatch.GetElapsedTime(began) < MostRest)
            await Task.WhenAny(all, Task.Delay(Quiet / 8)).ConfigureAwait(false);
        lock (_gate) _over = true;
    }

    /// <summary>
    /// Reads lines on a thread of its own. On Windows a read from a pipe keeps its thread until something comes. The pool has only a few of them and gets
    /// new ones slowly, so with some programs at the same time everything else would wait.
    /// </summary>
    private static Task Listen(StreamReader from, Action<string> line)
    {
        var over = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(Read, 256 * 1024) { IsBackground = true, Name = "Consolette output" }.Start();
        return over.Task;

        void Read()
        {
            try
            {
                var text = new StringBuilder();
                var buffer = new char[4096];
                bool returned = false; // "\r\n" is one end of a line
                while (from.Read(buffer, 0, buffer.Length) is > 0 and int count)
                {
                    foreach (char c in buffer.AsSpan(0, count))
                    {
                        if (c is not ('\r' or '\n'))
                        {
                            text.Append(c);
                        }
                        else if (c == '\r' || !returned)
                        {
                            line(text.ToString());
                            text.Clear();
                        }

                        returned = c == '\r';
                    }
                }

                if (text.Length > 0) line(text.ToString());
            }
            catch (Exception error) when (error is IOException or ObjectDisposedException)
            {
                // The program was ended.
            }
            finally
            {
                from.Dispose();
                over.TrySetResult();
            }
        }
    }

    /// <summary>What Ctrl+C does, for a program that has no terminal. Windows knows it only for programs that share a window.</summary>
    private static bool Interrupt(Process process) => !OperatingSystem.IsWindows() && kill(process.Id, 2) == 0;

    [LibraryImport("libc")]
    private static partial int kill(int process, int signal);

    /// <summary>
    /// The line of a program on Windows. Many programs write UTF-8 there, others the character set of an old console, and one that starts others mixes
    /// both. Nobody says which it is, but a line that is no UTF-8 is not wrong by chance.
    /// </summary>
    private static string? Letters(string? line)
    {
        if (line is null || Ascii.IsValid(line)) return line;
        byte[] bytes = Encoding.Latin1.GetBytes(line);
        return Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : WindowsTerminal.OldLetters(bytes);
    }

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

    private void Take(string? text, StringBuilder into)
    {
        if (text is null) return; // the end of the stream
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
