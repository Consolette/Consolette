using System.Diagnostics;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Asks a question: draws it, gives it the keys and leaves one line with the answer.</summary>
internal static class PromptLoop
{
    private const string Moving = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏";

    private static readonly Lock Gate = new();
    // Nobody cancels them: their tokens are the marks of our own exceptions, for Esc and for Ctrl+C.
    private static readonly CancellationTokenSource Left = new(), Stopped = new();
    private static Exception? _quiet;
    private static bool _hooked;

    /// <summary>Asks until there is an answer. Returns false when the user pressed Esc.</summary>
    public static bool Run(IQuestion question, IInputReader? own, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        question.Restart();
        using PromptTerminal? terminal = PromptTerminal.Open(own, pipeIsData: false, question.Name, cancellationToken);
        if (terminal is not null) return Ask(question, terminal, cancellationToken);
        // One after the other, also for lines.
        using KeyTurn turn = KeyTurn.Take(RemoteTerminal.Now?.Keys, isWindow: false, question.Name, cancellationToken);
        if (ReadLines(question, cancellationToken) is not { } missing) return true;
        // The pipe has no answer, but there can be a person at the terminal.
        using PromptTerminal? late = PromptTerminal.OpenAfterPipe(question.Name, cancellationToken);
        if (late is not null) return Ask(question, late, cancellationToken);
        if (missing.Problem.Length > 0) throw WrongAnswer(Said($"The default of {NameOf(missing)} is not possible.") + " " + missing.Problem);
        throw WrongAnswer(TerminalDetection.IsInputInteractive() ? Said($"{NameOf(missing)} needs an answer, but the input has ended.")
            : Said($"{NameOf(missing)} needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question."), missing);
    }

    private static string NameOf(IQuestion question) => $"\"{(question.Name.Length > 0 ? question.Name : Said("Question"))}\"";

    private static readonly object InInput = new(); // marks the exceptions that are about the input and not about the program

    /// <summary>The exception for a pipe or a file whose answer is wrong or missing.</summary>
    private static InvalidOperationException WrongAnswer(string message, IQuestion? missing = null)
    {
        var error = new InvalidOperationException(message.TrimEnd());
        error.Data[InInput] = missing;
        return error;
    }

    /// <summary>True for an answer of a pipe that is wrong or missing. Whoever sends it needs the message only, without the place in the code.</summary>
    public static bool IsWrongAnswer(Exception error) => error.Data.Contains(InInput);

    /// <summary>The question that got no answer, because there was nobody to ask. Null for a wrong answer and for every other error.</summary>
    public static IQuestion? Unanswered(Exception error) => error.Data[InInput] as IQuestion;

    /// <summary>Asks on this terminal. Returns false when the user pressed Esc.</summary>
    public static bool Ask(IQuestion question, PromptTerminal terminal, CancellationToken cancellationToken)
    {
        UiOutput output = terminal.Output;
        IInputReader reader = terminal.Reader;
        KeyTurn turn = terminal.Turn;
        var keys = reader as IKeySource;
        PasteReader? pastes = keys is null ? null : new PasteReader(keys);
        keys = pastes;
        var early = new List<(ConsoleKeyInfo Key, int Paste)>(); // typed while an answer is checked, so they are for the next question
        bool live = output.IsInteractive;
        StateTeller? teller = live ? output.Teller : null;
        var region = PromptRegion.For(question, output);
        UiScreen? screen = null;
        List<Row>? shown = null;
        (int Width, int Height) window = default;
        bool works = false; // something goes on beside the keys, for example loading
        TimeProvider clock = output.Clock;
        long lastKey = clock.GetTimestamp(), started = lastKey;
        using var checking = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<string?>? check = null;
        bool stopped = false, gone = false, seen = false, drops = question.IsCareful && keys is not null;
        var drawing = new Lock();
        bool aside = false, sleeps = false, wakes = false, calls = true; // another question has the terminal, or the shell after Ctrl+Z
        Pulse? pulse = null;

        void Stop(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true; // the question ends and the program can clean up
            if (!KeyTurn.IsCtrlCForOthers && !CopyKey.Takes(e)) Volatile.Write(ref stopped, true);
        }

        // A full screen program has hidden the cursor itself and wants it to stay hidden.
        bool covered = terminal.IsRemote ? UiScreen.Of(output) is not null : TerminalSession.IsActive;
        bool cursor = live && !question.UsesWindow && !covered, marks = live && pastes is not null;
        bool paste = marks && region.Window is not { MarksPastes: true }; // the window below has done it and needs it later
        bool tells = marks && question.TellsShiftEnter && TerminalDetection.TellsShiftEnter();
        string on = (cursor ? Caret.Hide : string.Empty) + (paste ? PasteReader.On : string.Empty) + (tells ? KeyDecoder.TellAll : string.Empty);
        string off = (tells ? KeyDecoder.TellLess : string.Empty) + (paste ? PasteReader.Off : string.Empty) + (cursor ? Caret.Show : string.Empty);
        bool inText = live && !question.UsesWindow; // it stands below the text of the program
        LastMoment? lastMoment = null;

        _ = keys?.PeekKey(); // the terminal shows what is typed until somebody looks for a key, and then it would stand in the question
        bool signals = keys is not null && !terminal.IsRemote; // at the other end of a connection Ctrl+C is a key
        if (signals) Console.CancelKeyPress += Stop;
        if (inText) region.Open();
        if (on.Length > 0)
        {
            region.WriteCodes(on);

            // A page needs nothing when the server ends, and one that reads nothing would hold up its end.
            if (RemoteTerminal.Of(output) is not { Info.IsPage: true }) lastMoment = new LastMoment(() => region.WriteCodes(region.ToTheEnd + off));
        }

        using ShellStop? sleep = keys is null or StreamKeys || !region.KeepsLine || question.UsesWindow ? null : new ShellStop(Sleep, () => Wake(stopped: false));
        if (sleep is not null) pulse = Pulse.OfProgram();
        (turn.Aside, turn.Back) = (StepAside, ComeBack);
        string end = Said("cancelled");
        teller?.GoOn();
        try
        {
            if (live && question.UsesWindow) screen = new UiScreen(GuideOutput.Without(output));
            while (question.Stage is PromptStage.Open or PromptStage.Checking)
            {
                if (turn.IsWanted) turn.LetOthers();
                if (question.Stage == PromptStage.Checking)
                {
                    check ??= question.CheckSlowly(checking.Token) ?? Task.FromResult<string?>(null);
                    if (check.IsCompleted)
                    {
                        question.EndCheck(ResultOf(check));
                        check = null;
                        if (question.Stage == PromptStage.Open) early.Clear(); // the answer was not good, so there is no next question yet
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
                        end = Said("no answer in time");
                        throw new TimeoutException($"No answer to \"{question.Name}\" in time" + (question.Problem.Length > 0 ? $": {question.Problem}" : ", and the question has no default."));
                    }

                    continue;
                }

                if (live) Draw();
                else pulse?.GoOn(16);
                if (!live && drops) DropEarlyKeys();
                Tell();
                if (!seen) (seen, lastKey) = (true, clock.GetTimestamp()); // nobody can answer a question that is not there yet
                if (keys is null)
                {
                    // A reader without a keyboard behind it: no more keys means that nobody will answer.
                    if (check is not null || works) Thread.Sleep(5);
                    else if (reader is UiKeys test && Passes(test, left)) cancellationToken.ThrowIfCancellationRequested(); // in a film that takes time
                    else if (reader.TryReadKey(out ConsoleKeyInfo own, cancellationToken)) Step(own);
                    else if (left is null) throw new OperationCanceledException("There are no more keys.", cancellationToken);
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
                    if (reader is StreamKeys connection) connection.IsForText = question.Marking is { IsMarked: true }; // the key before can have marked it
                    if (keys.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
                    {
                        KeyBurst.Next(pastes!.More, pastes.Paste);
                        if (check is null || IsCtrlC(key) || key.Key == ConsoleKey.Escape) Step(key);
                        else if (MouseReport.Of(key) is null) early.Add((key, pastes.Paste)); // the next question stands somewhere else
                        continue;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    throw Gone();
                }

                KeyBurst.End();
                KeepMark();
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

        // Somebody has to answer. A person with many tabs sees that now.
        void Tell()
        {
            if (teller is null) return;
            lock (drawing)
            {
                if (sleeps || aside) return;
                StateReport report = question.WaitsFor is { Length: > 0 } kind ? new StateReport(ProgramState.Blocked, Text: question.Name, Kind: kind) : teller.Rest;
                output.WriteCodes(teller.Say(question, report), unseen: true);
                if (calls && teller.Call(report) is { } call) DesktopMessage.Send(output, StateTeller.App, call, hasKeys: true);
                calls = false; // whoever comes sees it
            }
        }

        void Untell()
        {
            if (teller is not null) output.WriteCodes(teller.Answered(question, isHere: question.Patience is null || clock.GetElapsedTime(lastKey) < question.Patience), unseen: true);
        }

        // The time before the next key of a test passes at once, and what lies below the question moves too.
        bool Passes(UiKeys test, TimeSpan? left)
        {
            UiScreen? below = screen ?? region.Window;
            if (!test.LetTimePass(below is null ? left : below.UntilChange(left))) return left is { } rest && test.LetTimeEnd(rest);
            below?.Passed();
            return true;
        }

        // An Enter that was meant for something else must not delete a database. This comes right before the first picture: what is pressed as soon as
        // the picture is there is an answer, and without it the question would wait for ever.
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
            UiScreen? below = screen ?? region.Window;
            _ = below?.TakeAgain();
            StepOnce(key, below);
            // The press that has closed a menu of this question can open the next one.
            while (!question.IsMenu && below?.TakeAgain() is { } next) StepOnce(next.ToKey(), below);
        }

        void StepOnce(ConsoleKeyInfo key, UiScreen? below)
        {
            MouseReport? report = MouseReport.Of(key);
            if (report is { } hit && below?.KeyAt(hit, question) is { } named) (key, report) = (named, null);
            if (report is not null && below is null) return;
            lastKey = clock.GetTimestamp();
            teller?.IsHere();
            if (report is null) below?.Typed();
            if (report is { } click) turn.Work(() => OneStepBack(() => below!.Give(click, question)));
            else if (IsCtrlC(key))
            {
                if (question.Marking?.Copies() != true) Interrupt(below);
            }
            else turn.Work(() => OneStepBack(() => question.Step(key)));
            if (question.TakeOutside() is { } outside) turn.Work(() => Lend(() => Alone(outside)));
            if (question.TakeMenu() is { } menu) turn.Work(() => Lend(menu, stays: below is not null));
            if (question.TakeWork() is { } work) turn.Work(() => Lend(work));
        }

        void Interrupt(UiScreen? window = null)
        {
            if (question.Interrupted()) return;
            turn.StopWaiting();
            window?.Interrupt(); // it gets the signal by itself, but not the key
            throw Quietly(question.Name);
        }

        // Ctrl+C copies a marked text, so as long as there is one it must not be a signal that ends other programs too.
        void KeepMark()
        {
            lock (drawing)
            {
                if (!sleeps && !aside) CopyKey.Keep(reader, turn, question.Marking is { IsMarked: true });
            }

            if (CopyKey.IsAsked(turn)) _ = question.Marking?.Copies();
        }

        // An editor needs the whole terminal: a window goes away, and others do not write into its picture.
        void Alone(Action outside)
        {
            using (Loan.Begin(output)) outside();
        }

        // Another program gets the terminal the way it was before the question, and the question is drawn again below it. In a window it stays below its menu.
        void Lend(Action work, bool stays = false)
        {
            if (stays && live) Draw(); // the cursor stands where the menu is for
            GoAside(stays);
            try
            {
                // On the whole window the next question lies on this picture.
                if (screen is not null) UI.With(screen.Writer, () => terminal.Lend(() => UiScreen.Alone(work)));
                else terminal.Lend(() => UiScreen.Alone(work));
            }
            finally
            {
                ComeBack();
            }

            Volatile.Write(ref stopped, false); // Ctrl+C was for the other program
        }

        // Something else needs the terminal: a key of the program, or a question that is asked inside this one.
        void StepAside() => GoAside(stays: false);

        void GoAside(bool stays)
        {
            lock (drawing)
            {
                if (aside) return;
                aside = true;
                CopyKey.Forget(reader, turn);
                if (live && !stays) region.Erase();
                if (on.Length > 0) region.WriteCodes(off);
                Untell();
                if (inText) region.Close();
            }
        }

        void ComeBack()
        {
            lock (drawing)
            {
                if (!aside) return;
                aside = false;
                if (inText) region.Open();
                if (on.Length > 0) region.WriteCodes(on);
                (shown, lastKey) = (null, clock.GetTimestamp());
            }
        }

        // Ctrl+Z: the shell gets the terminal, and after "fg" the question stands below what it wrote.
        void Sleep()
        {
            lock (drawing)
            {
                sleeps = true;
                CopyKey.Forget(reader, turn);
                if (!aside && live) region.WriteCodes(region.ToTheEnd + off);
                if (teller is not null) output.WriteCodes(teller.Sleep(), unseen: true);
            }
        }

        void Wake(bool stopped)
        {
            lock (drawing)
            {
                if (!sleeps && !stopped && pulse?.MayHaveStopped != true) return; // zsh says "go on" to programs too that never stopped
                sleeps = false;
                teller?.Wake();
                if (aside) return;
                if (on.Length > 0) region.WriteCodes(on);
                region.Forget();
                (shown, lastKey) = (null, clock.GetTimestamp());
                Volatile.Write(ref wakes, true);
                pulse?.Heard();
            }
        }

        void WaitForChange(TimeSpan? left)
        {
            // The countdown and the moving sign need a new frame now and then, everything else waits for a key.
            long from = clock.GetTimestamp();
            double seconds = check is not null || works ? 0.08 : left is { } time ? time.TotalSeconds - Math.Ceiling(time.TotalSeconds) + 1 : double.MaxValue;
            Func<bool> isKey = keys!.PeekKey;
            if (pulse?.Beat(16, isKey) == true) Wake(stopped: true); // whoever saw the question can have stopped the program at once
            while (!isKey())
            {
                cancellationToken.ThrowIfCancellationRequested();
                KeepMark();
                if (Volatile.Read(ref stopped) || output.Size.Height != window.Height) return;
                if (turn.IsWanted || Volatile.Read(ref wakes) || (screen?.IsOutdated ?? (region.IsOutdated || region.HasTextAbove))) return;
                region.Waits();
                if ((screen ?? region.Window)?.Waits(question) == true) return;
                if (check is { IsCompleted: true } || clock.GetElapsedTime(from).TotalSeconds >= seconds) return;
                keys.Wait(16);
                if (pulse?.Beat(16, isKey) == true) Wake(stopped: true);
            }
        }

        void Draw()
        {
            window = output.Size;
            int seconds = question.Patience is { } patience ? Math.Max(0, (int)Math.Ceiling((patience - clock.GetElapsedTime(lastKey)).TotalSeconds)) : -1;
            string busy = check is null ? string.Empty : Moving[(int)(clock.GetElapsedTime(started).TotalMilliseconds / 80) % Moving.Length] + " " + Said("checking");
            if (screen is not null)
            {
                DrawInWindow(busy, seconds);
                return;
            }

            (int width, int height) = region.Room;
            Volatile.Write(ref wakes, false);
            List<Row> rows = PlainText.Draw(output.Colors, () => region.Window is { } below ? below.Ask(question, Picture) : Picture(), asked: true);
            List<Row> Picture() => question.Picture(width, height, busy, seconds);
            pulse?.GoOn(16);
            lock (drawing)
            {
                if (sleeps || aside || (shown is not null && !region.IsOutdated && !region.HasTextAbove && Same(rows, shown))) return;
                shown = rows;
                if (drops) DropEarlyKeys();
                try
                {
                    region.Show(rows);
                }
                catch (IOException) when (live)
                {
                    throw Gone();
                }
            }
        }

        void DrawInWindow(string busy, int seconds)
        {
            if (drops) DropEarlyKeys();
            try
            {
                screen!.Show(rows => screen.Ask(question, () => question.Picture(output.Width, rows, busy, seconds)));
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
            turn.StopWaiting();
            return Quietly(question.Name);
        }

        void Finish()
        {
            checking.Cancel(); // a check that nobody waits for any more
            question.StopWork();
            KeyBurst.End();
            if (question.Stage != PromptStage.Done) early.Clear();
            pastes?.Return(early);
            if (signals) Console.CancelKeyPress -= Stop;
            (turn.Aside, turn.Back) = (null, null);
            CopyKey.Keep(reader, turn, marked: false);
            ComeBack();
            screen?.Dispose(); // the window is as it was before
            if (gone || screen is { IsInside: true }) shown = null;
            else if (region.KeepsLine && question.LastRow(end) is { } last) region.ShowLast(question, last, question.Stage != PromptStage.Done);
            else if (live) region.Erase();
            if (on.Length > 0) region.WriteCodes(off);
            Untell();
            if (inText) region.Close();
            lastMoment?.Dispose();
        }
    }

    /// <summary>What a slow check says. When it has asked something and the user pressed Esc there, the answer is not checked.</summary>
    private static string? ResultOf(Task<string?> check)
    {
        try
        {
            return check.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException error) when (IsEscape(error))
        {
            return Said("The check was cancelled");
        }
    }

    internal static bool IsCtrlC(ConsoleKeyInfo key) => key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0;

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
            bool ended = false;
            while (true)
            {
                if (parts.FirstOrDefault(part => !asked.Contains(part)) is not { } part)
                {
                    if (question.Accept(finish: true) && CheckNow(question, person && !ended, cancellationToken)) break;
                    // The answers do not fit together. A person gets the field with the problem again, or all of them when it belongs to none.
                    IQuestion? wrong = question.Parts.FirstOrDefault(one => one.Problem.Length > 0);
                    string why = wrong?.Problem ?? question.Problem;
                    if (!person || ended) throw WrongAnswer(Said($"The answers to {NameOf(question)} are not complete.") + " " + why);
                    if (wrong is not null)
                    {
                        asked.Remove(wrong);
                        continue;
                    }

                    output.WriteLine(why);
                    asked.Clear();
                    continue;
                }

                if (person && question.HeadingOf(part) is { } heading) output.WriteLine(heading);
                asked.Add(part);
                if (!ReadLine(part, output, person, last: parts.All(asked.Contains), ref ended, cancellationToken)) return part;
                parts = question.Parts;
            }
        }
        else
        {
            bool ended = false;
            do
            {
                if (!ReadLine(question, output, person, last: true, ref ended, cancellationToken)) return question;
            }
            while (!CheckNow(question, person && !ended, cancellationToken));
        }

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

    /// <summary>Takes a line for the question, or its default at the end of the input. False when it has none. <paramref name="ended"/>: nothing more comes.</summary>
    private static bool ReadLine(IQuestion question, UiOutput output, bool person, bool last, ref bool ended, CancellationToken cancellationToken)
    {
        // A text with several lines takes everything that is left, except when other fields of the form still need a line.
        // In a chat Enter answers, so there every line is one text.
        bool all = question.TakesLines && question.EnterDoes is not null && (last || person);
        bool drawn = person && !UI.Plain;
        StateTeller? teller = person ? output.Teller : null;
        question.ByLine = drawn;
        // The terminal shows what is typed until somebody looks for a key. A password can be typed as soon as its question is there.
        if (person && question.IsSecret && RemoteTerminal.Now is null) _ = Console.KeyAvailable;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (person)
            {
                foreach (Row row in PlainText.Draw(drawn, () => question.Picture(output.Width, int.MaxValue, string.Empty, -1), asked: true))
                {
                    string shown = string.Concat(row.Select(s => s.Text)).TrimEnd();
                    // The text is typed below, so the empty place for it is not needed.
                    if (!all || shown.AsSpan().Trim(" │").Length > 0) output.WriteLine(shown);
                }

                output.WriteText("> ");
                if (teller?.Call(new StateReport(ProgramState.Blocked, Text: question.Name)) is { } call) DesktopMessage.Send(output, StateTeller.App, call);
            }

            string? line = !person && !HasLines() ? null
                : all ? ReadAll(question, output, person, cancellationToken)
                : person ? TypedLine(question, output, cancellationToken) : Console.In.ReadLine();
            teller?.IsHere();
            if (line is null)
            {
                ended = true;
                return question.TakeDefault(orCurrent: false);
            }

            // Enter alone takes what the picture shows, as it does with single keys.
            string? problem = drawn && !all && string.IsNullOrWhiteSpace(line) ? question.Accept(finish: true) ? null : question.Problem : question.TakeLine(line);
            if (problem is null) return true;
            if (person) continue;
            throw WrongAnswer((question.IsSecret ? Said($"The answer to {NameOf(question)} is not possible.") // a password must not get into a log
                : Said($"The answer \"{RowKit.Shorten(line.ReplaceLineEndings(" "), 200)}\" to {NameOf(question)} is not possible.")) + " " + problem);
        }
    }

    /// <summary>
    /// False in a test of a command line that somebody has started in a terminal: no line comes from there. With <see cref="PromptInput.Lines"/>
    /// the test has lines of its own in <c>Console.In</c>.
    /// </summary>
    private static bool HasLines() => Console.IsInputRedirected || UI.Prompts.Input == PromptInput.Lines;

    private static string? ReadAll(IQuestion question, UiOutput output, bool person, CancellationToken cancellationToken)
    {
        if (!person) return Console.In.ReadToEnd() is { Length: > 0 } text ? text : null;
        // Ctrl+D ends the text of a person. There it is the end of one read only, so reading goes on line by line.
        var lines = new List<string>();
        bool remote = RemoteTerminal.Now is not null;
        while ((remote || lines.Count == 0 ? TypedLine(question, output, cancellationToken) : Console.In.ReadLine()) is { } line) lines.Add(line);
        return string.Join('\n', lines);
    }

    /// <summary>A line from the keyboard. The keys of a secret one do not appear, not even as stars.</summary>
    private static string? TypedLine(IQuestion question, UiOutput output, CancellationToken cancellationToken)
    {
        bool secret = question.IsSecret;
        if (RemoteTerminal.Now is { } remote) return RemoteLine.Read(output, remote.Keys, secret, question.Name, cancellationToken);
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

    /// <summary>Runs the slow check without drawing. False: the answer is not good, and the question can be asked <paramref name="again"/>.</summary>
    private static bool CheckNow(IQuestion question, bool again, CancellationToken cancellationToken)
    {
        if (question.Stage != PromptStage.Checking) return true;
        string? problem = question.CheckSlowly(cancellationToken)?.GetAwaiter().GetResult();
        question.EndCheck(problem);
        if (question.Stage == PromptStage.Done) return true;
        return again ? false : throw WrongAnswer(Said($"The answer to {NameOf(question)} is not possible.") + " " + problem);
    }

    /// <summary>True when the user left a question with Esc or Ctrl+C. Work that took too long throws the same kind of exception.</summary>
    public static bool IsFromUser(OperationCanceledException error) => IsEscape(error) || error.CancellationToken == Stopped.Token;

    /// <summary>True when the user left a question with Esc, so everything around it goes on.</summary>
    public static bool IsEscape(OperationCanceledException error) => error.CancellationToken == Left.Token;

    /// <summary>Runs work of a key. Esc in a question that it asks goes back to where the key was pressed. Ctrl+C ends everything.</summary>
    public static void OneStepBack(Action work)
    {
        try
        {
            work();
        }
        catch (OperationCanceledException error) when (IsEscape(error))
        {
            // The user does not want it any more, and the work has ended with it.
        }
    }

    /// <summary>The exception for Esc.</summary>
    public static OperationCanceledException Escaped(string question) => Marked(question, Left.Token);

    /// <summary>
    /// The exception for Ctrl+C. A program can catch it, and the one for Esc. When it does not, it ends the way people expect from
    /// Ctrl+C, with exit code 130 and without a page of error text.
    /// </summary>
    public static OperationCanceledException Quietly(string question) => Marked(question, Stopped.Token);

    private static OperationCanceledException Marked(string question, CancellationToken mark)
    {
        var exception = new OperationCanceledException($"The question \"{question}\" was cancelled.", mark);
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
