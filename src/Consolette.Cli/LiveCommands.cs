using System.Diagnostics;
using System.Text;

namespace Consolette.Cli;

/// <summary>The commands that wait for something.</summary>
internal static class LiveCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("spin", "Runs a command behind a spinner", c => c
            .Argument<string>("text", "What is going on")
            .Arguments<string>("command", "The command, after \"--\"")
            .Flag("lines|l", "Show the last lines of the output below while it runs")
            .Flag("show", "Also show the output of a command that worked")
            .Flag("wait", "Do not run anything: wait for the end of the pipe. Its last line is the exit code; without one it is a failure")
            .Option<string?>("log", "With --wait: show this file when the exit code is not 0", null).File()
            .Group("The spinner", Look)
            .Do(Spin)
            .Example("cui spin \"Loading packages\" -- npm install", "The output is shown only when it fails")
            .Example("cui spin Building --lines -- make all", "See what it does")
            .Example("cui spin Deploying --icons 🌑,🌓,🌕,🌗 -- ./deploy.sh", "Your own icons, with a comma between them")
            .Example("files=$(cui spin \"Looking for files\" -- find . -name '*.png')", "The output goes into a variable")
            .About("It ends with the exit code of the command."));

        cui.AddCommand("progress", "Moves a bar with every line of the pipe", c => c
            .Argument<string>("text", "What is going on")
            .Option<double?>("total|n", "How many lines will come", null).Called("number")
            .Flag("values", "Every line is a number: how far the work is")
            .Option<ProgressBarStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ProgressBarStyle>(typeof(ProgressBarStyles))).Called("name")
            .Do(Progress)
            .Example("for f in *.png; do convert \"$f\" \"${f%.png}.webp\"; echo \"$f\"; done | cui progress Pictures --total 120", "One step for each line")
            .Example("... | cui progress Upload --values --total 100", "The lines are 5, 12, 40 …")
            .About("When the output goes into a pipe or a file, the lines go there too."));

        cui.AddCommand("countdown", "Waits and shows how much time is left", c => c
            .Argument<TimeSpan>("time", "How long: 90s, 5m, 1h30m, or 1:30 for a minute and a half").ParseWith(Times.Read)
            .Argument<string>("text", "What it is for", "")
            .Option<TimeCounterStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TimeCounterStyle>(typeof(TimeCounterStyles))).Called("name")
            .Do(Countdown)
            .Example("cui countdown 10s \"The server starts again\" && ./restart.sh", "Time to press Ctrl+C")
            .Example("cui countdown 25m Work --style Digits; cui notify \"Time for a break\"", "Digits that can be read from far away")
            .About("At the end nothing stays on the screen. Ctrl+C ends the script too, so what comes after it does not run."));
    }

    /// <summary>What moves is drawn on the terminal, also when the output goes into a variable.</summary>
    public static UiOutput Screen => UI.Output.IsInteractive ? UI.Output : UiOutput.Error;

    // ------------------------------------------------------------------ spin

    private static UiOptions<SpinnerStyle?> Look(UiCommand command) => command
        .Option<SpinnerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SpinnerStyle>(typeof(SpinnerStyles))).Called("name")
        .Option<string?>("icons|i", "Your own icons, one after the other: signs, emoji or words", null).Called("a,b")
        .Option<int?>("interval", "How long every icon stays, else a time that fits", null).Check(ms => ms > 0, "must be more than 0").Called("milliseconds")
        .As(LookOf);

    internal static SpinnerStyle? LookOf(SpinnerStyle? style, string? icons, int? interval)
    {
        if (icons is not null)
        {
            if (style is not null) throw new UiAppException("Give --style or --icons, not both.", 2);
            if (Source.Parts(icons) is not { Length: > 0 } parts) throw new UiAppException("--icons needs at least one icon, for example --icons ◐,◓,◑,◒", 2);
            try
            {
                style = SpinnerStyle.From(parts);
            }
            catch (ArgumentException wrong)
            {
                throw new UiAppException(wrong.Message.Split(" (Parameter", 2)[0], 2);
            }
        }

        return interval is { } ms ? (style ?? SpinnerStyles.Dots) with { Interval = ms } : style;
    }

    private static int Spin(string text, string[] command, bool lines, bool show, bool wait, string? log, SpinnerStyle? style)
    {
        if (wait == command.Length > 0) throw new UiAppException("Give a command after \"--\", or --wait.", 2);
        var said = new StringBuilder();
        int? code = 1;
        bool told = false; // the spinner has the output, and shows all of it after a failure
        NextProgram? next = NextProgram.Find();
        UI.WriteTo(Screen, () =>
        {
            // zsh does not wait for the programs of a pipe. The next prompt could already stand where this line would come.
            bool alone = wait || (next is null && !Pipe.IsThere);
            LiveStatus? shown = null;
            using var stop = new CtrlC(() =>
            {
                if (alone) shown?.Error(UI.Line(text).Muted("  cancelled"));
            });
            using LiveStatus status = stop.Begin(() => shown = UI.Status(text));
            if (style is not null) status.Spinner(style);
            // The log of a build server would keep every line, so there the command says only how it ended.
            bool moves = Screen.IsInteractive && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"));
            void Now(string line)
            {
                if (!moves) return;
                if (lines)
                {
                    told = true;
                    status.Log(line);
                }
                else status.Text(line.Length > 0 ? UI.Line(text).Muted("  " + line) : UI.Line(text));
            }

            code = wait ? WaitForPipe(Now) : Start(command, said, Now, next, status, stop);
            if (code is null or Questions.CancelledCode) stop.WaitForSignal();
            stop.Once(() =>
            {
                if (code == 0 || next is { HasEnded: true }) status.Ok(text);
                else status.Error(UI.Line(text).Muted(code is null ? "  no exit code came" : $"  code {code}"));
            });
        });

        // "… | head -1" has what it wants. That the command could not write any more is no mistake.
        if (next is { HasEnded: true }) return NextProgram.EndedCode;
        string output = wait ? log is not null && File.Exists(log) ? Source.Read(log, File.ReadAllText) : "" : said.ToString();
        if ((code != 0 ? !told : show) && output.Trim().Length > 0) Console.Error.WriteLine(output.TrimEnd());
        return code ?? 1;
    }

    /// <summary>The number in the last line. Null without one: then the work ended before it could say how, and that is a failure.</summary>
    private static int? WaitForPipe(Action<string> now)
    {
        if (!Pipe.IsThere) throw new UiAppException("--wait needs a pipe.", 2);
        string last = "";
        foreach (string line in Pipe.Lines())
        {
            if (line.Trim().Length == 0) continue;
            last = Programs.Clean(line);
            if (!int.TryParse(last, out _)) now(last);
        }

        return int.TryParse(last, out int code) ? code : null;
    }

    private static int Start(string[] command, StringBuilder said, Action<string> now, NextProgram? next, LiveStatus status, CtrlC stop)
    {
        // A person reads both streams as one text, so they stay in the order in which the command wrote them.
        if (next is null && !OperatingSystem.IsWindows())
        {
            (Process one, StreamReader both) = stop.Begin(InOrder, begun => begun.Process);
            using (one)
            using (both)
            {
                Read(both);
                one.WaitForExit();
                return one.ExitCode;
            }
        }

        using Process process = stop.Begin(() => Programs.Start(command), begun => begun);
        Task output = next is not null ? Pass(process.StandardOutput) : Task.Run(() => Read(process.StandardOutput));
        Task errors = Task.Run(() => Read(process.StandardError));
        process.WaitForExit();
        Task.WaitAll(output, errors);
        return process.ExitCode;

        (Process Process, StreamReader Output) InOrder()
        {
            using IDisposable pause = status.Pause(); // nobody else may write in this moment
            return Programs.StartWithOnePipe(command);
        }

        void Read(StreamReader reader)
        {
            while (reader.ReadLine() is { } line)
            {
                lock (said) said.AppendLine(line);
                if (Programs.Clean(line) is { Length: > 0 } text) now(text);
            }
        }

        async Task Pass(StreamReader from)
        {
            await next.CopyAsync(from.BaseStream).ConfigureAwait(false);
            from.Close(); // when nobody reads any more, the command learns it the same way
        }
    }

    // ------------------------------------------------------------------ countdown

    private static void Countdown(TimeSpan time, string text, TimeCounterStyle? style)
    {
        UI.WriteTo(Screen, () =>
        {
            using var cancel = new CancellationTokenSource();
            Task? waits = null;
            // The signal ends this program, and with it the script. Before that the picture goes, or it would stay as if it still moved.
            using var stop = new CtrlC(() =>
            {
                cancel.Cancel();
                waits?.ContinueWith(_ => { }, TaskScheduler.Default).Wait();
            });
            stop.Begin(() => waits = UI.CountdownAsync(text, time, style, cancel.Token));
            try
            {
                waits!.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                stop.WaitForSignal();
            }
        });
    }

    // ------------------------------------------------------------------ progress

    private static int Progress(string text, double? total, bool values, ProgressBarStyle? style)
    {
        if (!Pipe.IsThere) throw new UiAppException("The steps come through a pipe: one line for each step.", 2);
        if (total <= 0) throw new UiAppException("--total must be more than 0.", 2);
        NextProgram? next = NextProgram.Find();
        UI.WriteTo(Screen, () => UI.Progress(progress =>
        {
            if (style is not null) progress.Style(style);
            progress.Columns(c =>
            {
                c.Spinner().Name().Bar();
                if (!values) c.Count();
                c.Percent().TimeLeft().Note();
            });
            ProgressTask task = progress.Add(text, total ?? (values ? 100 : null));
            foreach (var (bytes, lines) in Pipe.Parts())
            {
                if (next?.Write(bytes.Span) == false) break;
                if (lines.Count == 0) continue;
                if (!values) task.Note(task.Progress + lines.Count >= task.Total ? "" : Programs.Clean(lines[^1])).Advance(lines.Count);
                else foreach (string line in lines) if (Data.TryNumber(line.Trim().TrimEnd('%'), out double value)) task.Value(value);
            }

            // With a known end and fewer lines, the bar says itself that it stopped before.
            if (task.Total is null) task.Note("").Done();
        }));
        return next is { HasEnded: true } ? NextProgram.EndedCode : 0;
    }
}
