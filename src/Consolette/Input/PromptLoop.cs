using System.Diagnostics;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Asks a question: draws it, gives it the keys and leaves one line with the answer.</summary>
internal static class PromptLoop
{
    private const string HideCursor = "\x1b[?25l", ShowCursor = "\x1b[?25h";
    private const string Moving = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏";

    private static readonly Lock Gate = new();
    private static Exception? _quiet;
    private static bool _hooked;

    /// <summary>Asks until there is an answer. Returns false when the user pressed Esc.</summary>
    public static bool Run(IQuestion question, IInputReader? own, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        question.Restart();
        using PromptTerminal? terminal = PromptTerminal.Open(own);
        if (terminal is null)
        {
            ReadLines(question, cancellationToken);
            return true;
        }

        return Ask(question, terminal, cancellationToken);
    }

    /// <summary>Asks on this terminal. Returns false when the user pressed Esc.</summary>
    public static bool Ask(IQuestion question, PromptTerminal terminal, CancellationToken cancellationToken)
    {
        UiOutput output = terminal.Output;
        IInputReader reader = terminal.Reader;
        var keys = reader as IKeySource;
        if (question.TakesLines && keys is not null) keys = new PasteReader(keys);
        bool live = output.IsInteractive;
        var region = new PromptRegion(output);
        UiScreen? screen = null;
        List<Row>? shown = null;
        (int Width, int Height) window = default;
        long lastKey = Stopwatch.GetTimestamp(), started = lastKey;
        using var checking = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<string?>? check = null;
        bool stopped = false, gone = false;

        void Stop(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true; // the question ends and the program can clean up
            Volatile.Write(ref stopped, true);
        }

        // A full screen program has hidden the cursor itself and wants it to stay hidden.
        bool cursor = live && !question.UsesWindow && !TerminalSession.IsActive, paste = live && keys is PasteReader;
        string on = (cursor ? HideCursor : string.Empty) + (paste ? PasteReader.On : string.Empty);
        string off = (paste ? PasteReader.Off : string.Empty) + (cursor ? ShowCursor : string.Empty);
        void Restore(object? sender, EventArgs e) => region.WriteCodes(off);

        if (keys is not null) Console.CancelKeyPress += Stop;
        if (on.Length > 0)
        {
            region.WriteCodes(on);
            AppDomain.CurrentDomain.ProcessExit += Restore;
        }

        string end = "cancelled";
        try
        {
            if (live && question.UsesWindow) screen = new UiScreen(output);
            while (question.Stage is PromptStage.Open or PromptStage.Checking)
            {
                if (question.Stage == PromptStage.Checking)
                {
                    check ??= question.CheckSlowly(checking.Token) ?? Task.FromResult<string?>(null);
                    if (check.IsCompleted)
                    {
                        question.EndCheck(check.GetAwaiter().GetResult());
                        check = null;
                        lastKey = Stopwatch.GetTimestamp();
                        continue;
                    }
                }

                TimeSpan? left = question.Patience - Stopwatch.GetElapsedTime(lastKey);
                if (check is null && left <= TimeSpan.Zero)
                {
                    if (!question.TakeDefault(orCurrent: true))
                    {
                        end = "no answer in time";
                        throw new TimeoutException($"No answer to \"{question.Name}\" in time, and the question has no default.");
                    }

                    continue;
                }

                if (live) Draw(Math.Max(0, (int)Math.Ceiling(left?.TotalSeconds ?? -1)));
                if (keys is null)
                {
                    // A reader without a keyboard behind it: no more keys means that nobody will answer.
                    if (check is null && reader.TryReadKey(out ConsoleKeyInfo own, cancellationToken)) Step(own);
                    else if (check is null && left is null) throw new OperationCanceledException("There are no more keys.", cancellationToken);
                    else Thread.Sleep(5);
                    continue;
                }

                WaitForChange(left);
                if (Volatile.Read(ref stopped)) throw Quietly(question.Name);
                // Pasted text arrives as many keys. All of them are read before the next frame.
                while (keys.PeekKey() && question.Stage != PromptStage.Cancelled && (question.Stage == PromptStage.Open || check is not null))
                {
                    if (keys.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
                    {
                        Step(key);
                        continue;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    throw Gone();
                }
            }

            Finish();
            return question.Stage != PromptStage.Cancelled;
        }
        catch
        {
            // Not "finally": an exception that nobody catches ends the program before a finally block runs, and
            // the cursor would stay hidden.
            Finish();
            throw;
        }

        void Step(ConsoleKeyInfo key)
        {
            lastKey = Stopwatch.GetTimestamp();
            if (key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0) throw Quietly(question.Name);
            question.Step(key);
            if (question.TakeOutside() is { } work) Lend(work);
        }

        // Another program gets the terminal the way it was before the question, and the question is drawn again below it.
        void Lend(Action work)
        {
            if (live) region.Erase();
            if (on.Length > 0) region.WriteCodes(off);
            terminal.Lend(work);
            if (on.Length > 0) region.WriteCodes(on);
            shown = null;
            lastKey = Stopwatch.GetTimestamp();
            Volatile.Write(ref stopped, false); // Ctrl+C was for the other program
        }

        void WaitForChange(TimeSpan? left)
        {
            // The countdown and the moving sign need a new frame now and then, everything else waits for a key.
            long from = Stopwatch.GetTimestamp();
            double seconds = check is not null ? 0.08 : left is { } time ? time.TotalSeconds - Math.Ceiling(time.TotalSeconds) + 1 : double.MaxValue;
            while (!keys!.PeekKey())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref stopped) || output.Size.Height != window.Height) return;
                if (screen?.IsOutdated ?? region.IsOutdated) return;
                region.Waits();
                if (check is { IsCompleted: true } || Stopwatch.GetElapsedTime(from).TotalSeconds >= seconds) return;
                Thread.Sleep(16);
            }
        }

        void Draw(int seconds)
        {
            window = output.Size;
            string busy = check is null ? string.Empty : Moving[(int)(Stopwatch.GetElapsedTime(started).TotalMilliseconds / 80) % Moving.Length] + " checking";
            if (screen is not null)
            {
                DrawInWindow(busy, question.Patience is null ? -1 : seconds);
                return;
            }

            // The cursor of the terminal stands below the picture, so one row of the window is not for it.
            List<Row> rows = PlainText.Draw(output.Colors == ColorMode.None,
                () => question.Picture(output.Width, Math.Max(1, window.Height - 1), busy, question.Patience is null ? -1 : seconds));
            if (shown is not null && !region.IsOutdated && Same(rows, shown)) return;
            shown = rows;
            try
            {
                region.Print(Frame(rows));
            }
            catch (IOException) when (live)
            {
                throw Gone();
            }
        }

        void DrawInWindow(string busy, int seconds)
        {
            try
            {
                screen!.Show(rows => question.Picture(output.Width, rows, busy, seconds));
            }
            catch (OperationCanceledException) when (screen!.HasEnded)
            {
                throw screen.IsCtrlC ? Quietly(question.Name) : Gone();
            }
        }

        // The terminal was closed, so nobody can answer any more. The same as Ctrl+C.
        Exception Gone()
        {
            gone = true;
            return Quietly(question.Name);
        }

        void Finish()
        {
            checking.Cancel(); // a check that nobody waits for any more
            if (keys is not null) Console.CancelKeyPress -= Stop;
            screen?.Dispose(); // the window is as it was before
            if (gone || screen is { IsInside: true }) shown = null;
            else if (question.LastRow(end) is { } last) region.Print(Frame([last.Cut(output.Width)]));
            else if (live) region.Erase();
            if (on.Length == 0) return;
            region.WriteCodes(off);
            AppDomain.CurrentDomain.ProcessExit -= Restore;
        }

        ScreenBuffer Frame(List<Row> rows)
        {
            var frame = ScreenBuffer.Create(output.Width, Math.Max(1, rows.Count));
            TextLayout.Draw(frame, 0, 0, rows, frame.Height);
            return frame;
        }
    }

    private static bool Same(List<Row> a, List<Row> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (!a[i].SequenceEqual(b[i])) return false;
        }

        return true;
    }

    /// <summary>
    /// One line of the input for every question. A person in front of a very simple terminal sees the question and is
    /// asked again; a script gets an error at once, because its next line belongs to the next question.
    /// </summary>
    private static void ReadLines(IQuestion question, CancellationToken cancellationToken)
    {
        UiOutput output = PromptTerminal.ForLines();
        bool person = TerminalDetection.IsInputInteractive();
        if (question.Parts.Count > 0)
        {
            for (int i = 0; i < question.Parts.Count; i++) ReadLine(question.Parts[i], output, person, i == question.Parts.Count - 1, cancellationToken);
            if (!question.Accept(finish: true)) throw new InvalidOperationException($"The answers to \"{question.Name}\" are not complete.");
        }
        else
        {
            ReadLine(question, output, person, last: true, cancellationToken);
        }

        if (question.Stage == PromptStage.Checking) CheckNow(question, cancellationToken);
        if (question.LastRow(string.Empty) is not { } last) return;
        last = last.Cut(output.Width);
        if (PromptTerminal.IsDumb())
        {
            output.WriteLine(string.Concat(last.Select(part => part.Text)));
            return;
        }

        var frame = ScreenBuffer.Create(output.Width, 1);
        TextLayout.Draw(frame, 0, 0, [last], 1);
        output.WriteFrame(frame);
    }

    private static void ReadLine(IQuestion question, UiOutput output, bool person, bool last, CancellationToken cancellationToken)
    {
        // A text with several lines takes everything that is left, except when other fields of the form still need a line.
        bool all = question.TakesLines && (last || person);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (person)
            {
                foreach (Row row in question.Picture(output.Width, int.MaxValue, string.Empty, -1))
                {
                    string shown = string.Concat(row.Select(s => s.Text)).TrimEnd();
                    // The text is typed below, so the empty place for it is not needed.
                    if (!all || shown.AsSpan().Trim(" │").Length > 0) output.WriteLine(shown);
                }

                output.WriteText("> ");
            }

            if ((all ? ReadAll(person) : Console.In.ReadLine()) is not { } line)
            {
                if (question.TakeDefault(orCurrent: false)) return;
                throw new InvalidOperationException(
                    $"Cannot read a prompt: standard input is redirected and has no more lines for \"{question.Name}\". " +
                    "Run the application in an interactive terminal, write the answer into the input or give the question a default.");
            }

            if (question.TakeLine(line) is not { } problem) return;
            if (!person) throw new InvalidOperationException($"The answer \"{RowKit.Shorten(line.ReplaceLineEndings(" "), 200)}\" to \"{question.Name}\" is not possible. {problem}".TrimEnd());
        }
    }

    private static string? ReadAll(bool person)
    {
        if (!person) return Console.In.ReadToEnd() is { Length: > 0 } text ? text : null;
        // Ctrl+D ends the text of a person. There it is the end of one read only, so reading goes on line by line.
        var lines = new List<string>();
        while (Console.In.ReadLine() is { } line) lines.Add(line);
        return string.Join('\n', lines);
    }

    /// <summary>Runs the slow check without drawing.</summary>
    private static void CheckNow(IQuestion question, CancellationToken cancellationToken)
    {
        string? problem = question.CheckSlowly(cancellationToken)?.GetAwaiter().GetResult();
        question.EndCheck(problem);
        if (question.Stage != PromptStage.Done) throw new InvalidOperationException($"The answer to \"{question.Name}\" is not possible. {problem}".TrimEnd());
    }

    /// <summary>
    /// The exception for Esc and Ctrl+C. A program can catch it. When it does not, it ends the way people expect from
    /// Ctrl+C, with exit code 130 and without a page of error text.
    /// </summary>
    public static OperationCanceledException Quietly(string question)
    {
        var exception = new OperationCanceledException($"The question \"{question}\" was cancelled.");
        lock (Gate)
        {
            _quiet = exception;
            if (!_hooked) AppDomain.CurrentDomain.UnhandledException += End;
            _hooked = true;
        }

        return exception;

        static void End(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.IsTerminating && ReferenceEquals(e.ExceptionObject, _quiet)) Environment.Exit(130);
        }
    }
}
