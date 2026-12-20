using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Consolette.Cli;

/// <summary>The commands that wait for something.</summary>
internal static class LiveCommands
{
    public static void Add(UiCommand cui)
    {
        cui.Command("spin", "Runs a command behind a spinner", c => c
            .Argument<string>("text", "What is going on")
            .Arguments<string>("command", "The command, after \"--\"")
            .Flag("show", "Also show the output of a command that worked")
            .Flag("wait", "Do not run anything: wait for the end of the pipe. Its last line is the exit code")
            .Option<string?>("log", "With --wait: show this file when the exit code is not 0", null).File()
            .Option<SpinnerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SpinnerStyle>(typeof(SpinnerStyles))).Called("name")
            .Do(Spin)
            .Example("cui spin \"Loading packages\" -- npm install", "The output is shown only when it fails")
            .Example("files=$(cui spin \"Looking for files\" -- find . -name '*.png')", "The output goes into a variable")
            .About("It ends with the exit code of the command."));

        cui.Command("progress", "Moves a bar with every line of the pipe", c => c
            .Argument<string>("text", "What is going on")
            .Option<double?>("total|n", "How many lines will come", null).Called("number")
            .Flag("values", "Every line is a number: how far the work is")
            .Option<ProgressBarStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ProgressBarStyle>(typeof(ProgressBarStyles))).Called("name")
            .Do(Progress)
            .Example("for f in *.png; do convert \"$f\" \"${f%.png}.webp\"; echo \"$f\"; done | cui progress Pictures --total 120", "One step for each line")
            .Example("... | cui progress Upload --values --total 100", "The lines are 5, 12, 40 …")
            .About("When the output goes into a pipe or a file, the lines go there too."));
    }

    // What moves is drawn on the terminal, also when the output goes into a variable.
    private static UiOutput Screen => UI.Output.IsInteractive ? UI.Output : UiOutput.Error;

    // ------------------------------------------------------------------ spin

    private static int Spin(string text, string[] command, bool show, bool wait, string? log, SpinnerStyle? style)
    {
        if (wait == command.Length > 0) throw new UiAppException("Give a command after \"--\", or --wait.", 2);
        var said = new StringBuilder();
        int code = 1;
        NextProgram? next = NextProgram.Find();
        UI.WriteTo(Screen, () =>
        {
            using LiveStatus status = UI.Status(text);
            if (style is not null) status.Spinner(style);
            // The log of a build server would keep every line, so there the command says only how it ended.
            bool moves = Screen.IsInteractive && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"));
            void Now(string line)
            {
                if (moves) status.Text(line.Length > 0 ? UI.Line(text).Muted("  " + line) : UI.Line(text));
            }

            code = wait ? WaitForPipe(Now) : Start(command, said, Now, next);
            if (code == 0 || next is { HasEnded: true }) status.Ok(text);
            else status.Error(UI.Line(text).Muted($"  code {code}"));
        });

        // "… | head -1" has what it wants. That the command could not write any more is no mistake.
        if (next is { HasEnded: true }) return NextProgram.EndedCode;
        string output = wait ? log is not null && File.Exists(log) ? File.ReadAllText(log) : "" : said.ToString();
        if ((code != 0 || show) && output.Trim().Length > 0) Console.Error.WriteLine(output.TrimEnd());
        return code;
    }

    private static int WaitForPipe(Action<string> now)
    {
        if (!Console.IsInputRedirected) throw new UiAppException("--wait needs a pipe.", 2);
        string last = "";
        using var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        while (reader.ReadLine() is { } line)
        {
            if (line.Trim().Length == 0) continue;
            last = Clean(line);
            if (!int.TryParse(last, out _)) now(last);
        }

        return int.TryParse(last, out int code) ? code : 0;
    }

    private static int Start(string[] command, StringBuilder said, Action<string> now, NextProgram? next)
    {
        var start = new ProcessStartInfo(Programs.Find(command[0])) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string word in command.Skip(1)) start.ArgumentList.Add(word);
        using Process process = Run(start, command[0]);
        Task output = next is not null ? Pass(process.StandardOutput) : Task.Run(() => Read(process.StandardOutput));
        Task errors = Task.Run(() => Read(process.StandardError));
        process.WaitForExit();
        Task.WaitAll(output, errors);
        return process.ExitCode;

        void Read(StreamReader reader)
        {
            while (reader.ReadLine() is { } line)
            {
                lock (said) said.AppendLine(line);
                if (Clean(line) is { Length: > 0 } text) now(text);
            }
        }

        async Task Pass(StreamReader from)
        {
            await next.CopyAsync(from.BaseStream).ConfigureAwait(false);
            from.Close(); // when nobody reads any more, the command learns it the same way
        }
    }

    private static Process Run(ProcessStartInfo start, string name)
    {
        try
        {
            return Process.Start(start)!;
        }
        catch (Win32Exception)
        {
            // The same codes as in every shell.
            bool exists = File.Exists(start.FileName);
            throw new UiAppException(exists ? $"\"{name}\" cannot be run." : $"There is no command \"{name}\".", exists ? 126 : 127);
        }
    }

    /// <summary>One line without colors and control characters.</summary>
    private static string Clean(string line) => new([.. UI.Ansi(line).ToText(short.MaxValue).Where(c => !char.IsControl(c))]);

    // ------------------------------------------------------------------ progress

    private static int Progress(string text, double? total, bool values, ProgressBarStyle? style)
    {
        if (!Console.IsInputRedirected) throw new UiAppException("The steps come through a pipe: one line for each step.", 2);
        if (total <= 0) throw new UiAppException("--total must be more than 0.", 2);
        using var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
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
            while (reader.ReadLine() is { } line)
            {
                if (next?.Write(line) == false) break;
                if (!values) task.Note(task.Progress + 1 == task.Total ? "" : Clean(line)).Advance();
                else if (Data.TryNumber(line.Trim().TrimEnd('%'), out double value)) task.Value(value);
            }

            // With a known end and fewer lines, the bar says itself that it stopped before.
            if (task.Total is null) task.Note("").Done();
        }));
        return next is { HasEnded: true } ? NextProgram.EndedCode : 0;
    }
}

/// <summary>Finds programs the way a shell does.</summary>
internal static class Programs
{
    /// <summary>On Windows npm is "npm.cmd", and only a shell knows that. Elsewhere the name is enough.</summary>
    public static string Find(string name)
    {
        if (!OperatingSystem.IsWindows() || Path.HasExtension(name)) return name;
        string[] endings = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<string> folders = name.Contains('\\') || name.Contains('/') ? [""] : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        return folders.SelectMany(folder => endings.Select(ending => Path.Combine(folder, name + ending))).FirstOrDefault(File.Exists) ?? name;
    }
}
