using System.Diagnostics;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Asks a question: draws it, gives it the keys and leaves one line with the answer.</summary>
internal static class PromptLoop
{
    private const string Moving = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏";

    private static readonly Lock Gate = new();
    private static readonly CancellationTokenSource Left = new(); // nobody cancels it: its token is the mark of our own exceptions
    private static Exception? _quiet;
    private static bool _hooked;

    /// <summary>Asks until there is an answer. Returns false when the user pressed Esc.</summary>
    public static bool Run(IQuestion question, IInputReader? own, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        question.Restart();
        using PromptTerminal? terminal = PromptTerminal.Open(own);
        if (terminal is not null) return Ask(question, terminal, cancellationToken);
        if (ReadLines(question, cancellationToken) is not { } missing) return true;
        // The pipe has no answer, but there can be a person at the terminal.
        using PromptTerminal? late = PromptTerminal.OpenAfterPipe();
        if (late is not null) return Ask(question, late, cancellationToken);
        throw new InvalidOperationException(
            $"Cannot read a prompt: standard input is redirected and has no more lines for \"{missing.Name}\". " +
            "Run the application in an interactive terminal, write the answer into the input or give the question a default.");
    }

    /// <summary>Asks on this terminal. Returns false when the user pressed Esc.</summary>
    public static bool Ask(IQuestion question, PromptTerminal terminal, CancellationToken cancellationToken)
    {
        UiOutput output = terminal.Output;
        IInputReader reader = terminal.Reader;
        var keys = reader as IKeySource;
        if (question.TakesLines && keys is not null) keys = new PasteReader(keys);
        bool live = output.IsInteractive;
        var region = PromptRegion.For(question, output);
        UiScreen? screen = null;
        List<Row>? shown = null;
        (int Width, int Height) window = default;
        bool works = false; // something goes on beside the keys, for example loading
        TimeProvider clock = output.Clock;
        long lastKey = clock.GetTimestamp(), started = lastKey;
        using var checking = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<string?>? check = null;
        bool stopped = false, gone = false, drops = question.IsCareful && keys is not null;

        void Stop(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true; // the question ends and the program can clean up
            Volatile.Write(ref stopped, true);
        }

        // A full screen program has hidden the cursor itself and wants it to stay hidden.
        bool cursor = live && !question.UsesWindow && !TerminalSession.IsActive, paste = live && keys is PasteReader;
        bool tells = paste && question.TellsShiftEnter && TerminalDetection.TellsShiftEnter();
        string on = (cursor ? Caret.Hide : string.Empty) + (paste ? PasteReader.On : string.Empty) + (tells ? KeyDecoder.TellAll : string.Empty);
        string off = (tells ? KeyDecoder.TellLess : string.Empty) + (paste ? PasteReader.Off : string.Empty) + (cursor ? Caret.Show : string.Empty);
        bool inText = live && !question.UsesWindow; // it stands below the text of the program
        LastMoment? lastMoment = null;

        if (keys is not null) Console.CancelKeyPress += Stop;
        if (inText) region.Open();
        if (on.Length > 0)
        {
            region.WriteCodes(on);
            lastMoment = new LastMoment(() => region.WriteCodes(region.ToTheEnd + off));
        }

        string end = "cancelled";
        try
        {
            if (live && question.UsesWindow) screen = new UiScreen(GuideOutput.Without(output));
            while (question.Stage is PromptStage.Open or PromptStage.Checking)
            {
                if (question.Stage == PromptStage.Checking)
                {
                    check ??= question.CheckSlowly(checking.Token) ?? Task.FromResult<string?>(null);
                    if (check.IsCompleted)
                    {
                        question.EndCheck(check.GetAwaiter().GetResult());
                        check = null;
                        lastKey = clock.GetTimestamp();
                        continue;
                    }
                }

                works = question.Stage == PromptStage.Open && question.Proceed(now: keys is null);
                if (question.Stage != PromptStage.Open && check is null) continue; // what was loaded has answered
                TimeSpan? left = question.Patience - clock.GetElapsedTime(lastKey);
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
                if (drops) DropEarlyKeys();
                if (keys is null)
                {
                    // A reader without a keyboard behind it: no more keys means that nobody will answer.
                    if (check is null && !works && left is { } rest && reader is UiKeys test && test.LetTimePass(rest)) continue;
                    if (check is null && !works && reader.TryReadKey(out ConsoleKeyInfo own, cancellationToken)) Step(own);
                    else if (check is null && !works && left is null) throw new OperationCanceledException("There are no more keys.", cancellationToken);
                    else Thread.Sleep(5);
                    continue;
                }

                WaitForChange(left);
                if (Volatile.Read(ref stopped))
                {
                    Volatile.Write(ref stopped, false);
                    Interrupt();
                }

                // Pasted text arrives as many keys. All of them are read before the next frame.
                while (keys.PeekKey() && question.Stage != PromptStage.Cancelled && (question.Stage == PromptStage.Open || check is not null))
                {
                    if (keys.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
                    {
                        KeyBurst.Next(more: keys.PeekKey());
                        Step(key);
                        continue;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    throw Gone();
                }

                KeyBurst.End();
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

        // An Enter that was meant for something else must not delete a database.
        void DropEarlyKeys()
        {
            drops = false;
            while (keys!.PeekKey() && keys.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
            {
                if (IsCtrlC(key)) throw Quietly(question.Name);
            }
        }

        void Step(ConsoleKeyInfo key)
        {
            lastKey = clock.GetTimestamp();
            if (IsCtrlC(key)) Interrupt();
            else question.Step(key);
            if ((question.TakeOutside() ?? question.TakeWork()) is { } work) Lend(work);
        }

        void Interrupt()
        {
            if (!question.Interrupted()) throw Quietly(question.Name);
        }

        // Another program gets the terminal the way it was before the question, and the question is drawn again below it.
        void Lend(Action work)
        {
            if (live) region.Erase();
            if (on.Length > 0) region.WriteCodes(off);
            if (inText) region.Close();
            // On the whole window the next question lies on this picture.
            if (screen is not null) UI.With(screen.Writer, () => terminal.Lend(work));
            else terminal.Lend(work);
            if (inText) region.Open();
            if (on.Length > 0) region.WriteCodes(on);
            shown = null;
            lastKey = clock.GetTimestamp();
            Volatile.Write(ref stopped, false); // Ctrl+C was for the other program
        }

        void WaitForChange(TimeSpan? left)
        {
            // The countdown and the moving sign need a new frame now and then, everything else waits for a key.
            long from = clock.GetTimestamp();
            double seconds = check is not null || works ? 0.08 : left is { } time ? time.TotalSeconds - Math.Ceiling(time.TotalSeconds) + 1 : double.MaxValue;
            while (!keys!.PeekKey())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref stopped) || output.Size.Height != window.Height) return;
                if (screen?.IsOutdated ?? (region.IsOutdated || region.HasTextAbove)) return;
                region.Waits();
                if (check is { IsCompleted: true } || clock.GetElapsedTime(from).TotalSeconds >= seconds) return;
                Thread.Sleep(16);
            }
        }

        void Draw(int seconds)
        {
            window = output.Size;
            string busy = check is null ? string.Empty : Moving[(int)(clock.GetElapsedTime(started).TotalMilliseconds / 80) % Moving.Length] + " checking";
            if (screen is not null)
            {
                DrawInWindow(busy, question.Patience is null ? -1 : seconds);
                return;
            }

            (int width, int height) = region.Room;
            List<Row> rows = PlainText.Draw(output.Colors == ColorMode.None,
                () => question.Picture(width, height, busy, question.Patience is null ? -1 : seconds));
            if (shown is not null && !region.IsOutdated && !region.HasTextAbove && Same(rows, shown)) return;
            shown = rows;
            try
            {
                region.Show(rows);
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
            question.StopWork();
            if (keys is not null) Console.CancelKeyPress -= Stop;
            screen?.Dispose(); // the window is as it was before
            if (gone || screen is { IsInside: true }) shown = null;
            else if (region.KeepsLine && question.LastRow(end) is { } last) region.ShowLast(question, last, question.Stage != PromptStage.Done);
            else if (live) region.Erase();
            if (on.Length > 0) region.WriteCodes(off);
            if (inText) region.Close();
            lastMoment?.Dispose();
        }
    }

    private static bool IsCtrlC(ConsoleKeyInfo key) => key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0;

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
    /// asked again; a script gets an error at once, because its next line belongs to the next question. Returns the question that has no
    /// line and no default, or null when all have an answer.
    /// </summary>
    private static IQuestion? ReadLines(IQuestion question, CancellationToken cancellationToken)
    {
        UiOutput output = PromptTerminal.ForLines();
        bool person = TerminalDetection.IsInputInteractive();
        if (question.Parts is { Count: > 0 } parts)
        {
            if (person && UI.Plain) output.WriteLine(question.Name);
            // An answer can bring other questions or take some away, so the parts are read again after every line.
            var asked = new HashSet<IQuestion>();
            while (parts.FirstOrDefault(part => !asked.Contains(part)) is { } part)
            {
                if (person && question.HeadingOf(part) is { } heading) output.WriteLine(heading);
                asked.Add(part);
                if (!ReadLine(part, output, person, last: parts.All(asked.Contains), cancellationToken)) return part;
                parts = question.Parts;
            }

            if (!question.Accept(finish: true)) throw new InvalidOperationException($"The answers to \"{question.Name}\" are not complete. {question.Problem}".TrimEnd());
        }
        else if (!ReadLine(question, output, person, last: true, cancellationToken))
        {
            return question;
        }

        if (question.Stage == PromptStage.Checking) CheckNow(question, cancellationToken);
        WriteLast(question, output, string.Empty);
        return null;
    }

    /// <summary>Leaves the line of a question that nobody has to answer, for example of a list without items.</summary>
    public static void Leave(IQuestion question, IInputReader? own, string why)
    {
        using PromptTerminal? terminal = PromptTerminal.Open(own);
        WriteLast(question, terminal?.Output ?? PromptTerminal.ForLines(), why);
    }

    private static void WriteLast(IQuestion question, UiOutput output, string why)
    {
        if (question.LastRow(why) is not { } last) return;
        if (PromptTerminal.IsDumb() || (UI.Plain && output.Colors == ColorMode.None)) output.WriteLine(string.Concat((UI.Plain ? last : last.Cut(output.Width)).Select(part => part.Text)));
        else if (question.Stage == PromptStage.Done) PromptRegion.For(question, output).ShowLast(question, last, cancelled: false);
        else PromptRegion.For(question, output).Show(TextLayout.Wrap(last, output.Width)); // a reason is longer than one word, so it is not cut
    }

    /// <summary>Takes a line for the question, or its default at the end of the input. False when it has none.</summary>
    private static bool ReadLine(IQuestion question, UiOutput output, bool person, bool last, CancellationToken cancellationToken)
    {
        // A text with several lines takes everything that is left, except when other fields of the form still need a line.
        // In a chat Enter answers, so there every line is one text.
        bool all = question.TakesLines && question.EnterDoes is not null && (last || person);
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

            if ((all ? ReadAll(output, person) : person ? TypedLine(output, question.IsSecret) : Console.In.ReadLine()) is not { } line) return question.TakeDefault(orCurrent: false);
            if (question.TakeLine(line) is not { } problem) return true;
            if (person) continue;
            string typed = question.IsSecret ? string.Empty : $"\"{RowKit.Shorten(line.ReplaceLineEndings(" "), 200)}\" "; // a password must not get into a log
            throw new InvalidOperationException($"The answer {typed}to \"{question.Name}\" is not possible. {problem}".TrimEnd());
        }
    }

    private static string? ReadAll(UiOutput output, bool person)
    {
        if (!person) return Console.In.ReadToEnd() is { Length: > 0 } text ? text : null;
        // Ctrl+D ends the text of a person. There it is the end of one read only, so reading goes on line by line.
        var lines = new List<string>();
        while ((lines.Count == 0 ? TypedLine(output, secret: false) : Console.In.ReadLine()) is { } line) lines.Add(line);
        return string.Join('\n', lines);
    }

    /// <summary>A line from the keyboard. The keys of a secret one do not appear, not even as stars.</summary>
    private static string? TypedLine(UiOutput output, bool secret)
    {
        // Keys that came while the terminal was asked for its colors are the start of the line.
        var line = new System.Text.StringBuilder();
        while (TypedAhead.TryTake(out ConsoleKeyInfo early))
        {
            if (early.Key == ConsoleKey.Enter) return Told(line.ToString());
            if (!char.IsControl(early.KeyChar)) line.Append(early.KeyChar);
        }

        if (!secret)
        {
            output.WriteText(line.ToString());
            return Console.In.ReadLine() is { } rest ? line + rest : line.Length > 0 ? line.ToString() : null;
        }

        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter || key.KeyChar is '\n' or '\r') return Told(line.ToString());
            if (key.KeyChar == '\u0004' && line.Length == 0) return null; // Ctrl+D
            if (key.Key == ConsoleKey.Backspace) line.Length = Math.Max(0, line.Length - 1);
            else if (!char.IsControl(key.KeyChar)) line.Append(key.KeyChar);
        }

        string Told(string text)
        {
            output.WriteLine(secret ? string.Empty : text);
            return text;
        }
    }

    /// <summary>Runs the slow check without drawing.</summary>
    private static void CheckNow(IQuestion question, CancellationToken cancellationToken)
    {
        string? problem = question.CheckSlowly(cancellationToken)?.GetAwaiter().GetResult();
        question.EndCheck(problem);
        if (question.Stage != PromptStage.Done) throw new InvalidOperationException($"The answer to \"{question.Name}\" is not possible. {problem}".TrimEnd());
    }

    /// <summary>True when the user left a question with Esc or Ctrl+C. Work that took too long throws the same kind of exception.</summary>
    public static bool IsFromUser(OperationCanceledException error) => error.CancellationToken == Left.Token;

    /// <summary>
    /// The exception for Esc and Ctrl+C. A program can catch it. When it does not, it ends the way people expect from
    /// Ctrl+C, with exit code 130 and without a page of error text.
    /// </summary>
    public static OperationCanceledException Quietly(string question)
    {
        var exception = new OperationCanceledException($"The question \"{question}\" was cancelled.", Left.Token);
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
