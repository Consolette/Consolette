using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The one place that draws moving pictures. Everything that moves at the same time stands below each other at the
/// bottom of the output. Other text goes above it. A thread of its own draws at most 20 pictures per second, so the
/// work never waits for the terminal.
/// <para>
/// Components, the size of a window and the parts of <see cref="LivePart"/> are code of the program. It can wait for a lock that the
/// work holds, and the work can call this library with it. So such code never runs while <see cref="_gate"/> is held.
/// </para>
/// </summary>
#pragma warning disable CA1001 // End() gives back the guard and the clock of the thread. There is one stage for a terminal.
internal sealed partial class LiveStage(bool drawsByItself, bool isConsole = true, KeyTurn? owner = null, StreamKeys? keys = null) : ITextCatcher
#pragma warning restore CA1001
{
    internal const int FrameMs = 50;

    /// <summary>The rows for text of the program that has no line end yet.</summary>
    private const int MostRestRows = 3;

    /// <summary>Terminals that know these codes show everything between them at once. Others ignore them.</summary>
    internal const string TogetherBegin = "\x1b[?2026h", TogetherEnd = "\x1b[?2026l";

    private static readonly TimeSpan PromptRest = TimeSpan.FromMilliseconds(200), SignalRest = TimeSpan.FromMilliseconds(500);

    /// <summary>The window. The width is the whole one, also when a guide stands at its left side.</summary>
    private sealed record Window(int Width, int Height, int Inset)
    {
        /// <summary>The columns for the pictures.</summary>
        public int Room => Math.Max(1, Width - Inset);

        /// <summary>The rows for the pictures. The cursor stands in the row below them.</summary>
        public int Rows => Math.Max(1, Height - 1);
    }

    [ThreadStatic] private static bool _drawsPrompt;
    [ThreadStatic] private static TimeSpan? _moment;

    private readonly Lock _gate = new(); // held while a picture is written; always taken before the one of _texts
    private readonly List<LivePart> _parts = [];
    private readonly TextQueue _texts = new();
    private volatile ToastPile? _toasts; // short messages over the picture
    private volatile Window _window = new(80, 24, 0); // as it was at the last look
    private volatile int _questions;
    private bool _hidden, _cursorHidden, _startsFresh;
    private volatile bool _broken, _silent, _over; // over: the program ends, and nothing is drawn any more
    private volatile bool _stopped; // by Ctrl+Z, until "fg"
    private long _promptAt, _silentSince, _rescued;
    private int _leftOut; // so many pictures are left out, see Continue
    private volatile Pulse? _pulse; // of the thread that draws
    private long _started;
    private int _restRows;
    private TabState _tab;
    private volatile UiOutput _target = UiOutput.Console;
    private FramePainter _painter = new(ColorMode.None);
    private volatile ConsoleGuard? _guard;
    private ManualResetEventSlim? _run;
    private volatile UiScreen? _screen;
    private volatile bool _endsLater;

    /// <summary>The time since the picture that is drawn now began. Null when a component is drawn for a still picture.</summary>
    public static TimeSpan? Moment => _moment;

    /// <summary>True when text has to wait for the next picture. False: it can be written at once.</summary>
    public bool KeepsText => _texts.IsOpen && !_drawsPrompt && !(_silent && (_questions > 0 || _lent is not null) && IsSilent);

    private bool IsSilent => _stopped || (_silent && Clock.GetElapsedTime(Volatile.Read(ref _silentSince)) < SignalRest);

    /// <summary>True after Ctrl+C, also when a handler of the program takes so long that the picture moves again.</summary>
    private bool MayEnd => _silent || StopSignal.Last is { IsOpen: true };

    private TimeProvider Clock => _target.Clock;

    /// <summary>Shows a part below the ones that already move.</summary>
    public void Begin(LivePart part, UiOutput output)
    {
        EndOver(now: true);
        // The colors may need a question to the terminal, which takes its keys for a moment. That has to be over before this returns: the
        // program may start another one next that reads from the terminal.
        if (IsOurs)
        {
            _ = ThemeManager.Current;
            if (owner is null) TerminalQuestion.AskState(); // else another program may read from the terminal
        }

        Window window = Look(output);
        lock (_gate)
        {
            Open(output, window);
            _parts.Add(part);
            if (_parts.Count > 1) return;
            owner?.IsShowing = true;

            _started = Clock.GetTimestamp();
            (_tab, _hidden, _cursorHidden, _silent, _hasFailed, _tabRests) = (default, IsCovered, false, false, false, false);
            Teller?.GoOn();
            if (!drawsByItself) return;

            _looksLater = _lent is not null;
            if (isConsole && !_looksLater) QuietKeys.Begin();
            var run = _run = new ManualResetEventSlim();
            Pulse? pulse = _pulse = Pulse.OfProgram(isConsole);
            new Thread(() => Loop(run, pulse)) { IsBackground = true, Name = "Consolette pictures" }.Start();
        }
    }

    /// <summary>From now on everything else that is written waits for the next picture and goes above it.</summary>
    /// <param name="output">The terminal.</param>
    /// <param name="window">Its size.</param>
    /// <param name="keepsLine">True when another program comes, which goes on in the line that this one began.</param>
    private void Open(UiOutput output, Window window, bool keepsLine = false)
    {
        if (_texts.IsOpen || _over || _questions > 0 || _parts.Count > 0) return;
        (_target, _window, _startsFresh, _broken) = (output, window, false, false);
        _painter = new FramePainter(output.Colors);
        if (!keepsLine) _painter.Put(UiOutput.FreshLine(window.Width));
        _texts.Open();
        if (drawsByItself && isConsole) _guard = new ConsoleGuard(this);
        if (_screen is null) Send();
    }

    /// <summary>Everything goes straight to the terminal again. Text that came in the meantime is written before.</summary>
    private void Close(int width)
    {
        do
        {
            _guard?.FlushRest();
            WriteWaiting(width, true);
            Send();
        }
        while (!_texts.TryClose());

        _guard?.Dispose();
        _guard = null;
        GiveKeysBack();
    }

    private void GiveKeysBack()
    {
        if (IsOurs) QuietKeys.End();
    }

    /// <summary>Takes a part away. Its last rows stay in the output, above everything that still moves.</summary>
    public void End(LivePart part, Func<int, List<Row>> last)
    {
        EndOver(now: false);
        bool ends;
        lock (_gate)
        {
            if (!_parts.Contains(part)) return;
            ends = _parts.Count == 1;
        }

        if (ends) KeepToasts();
        Window window = Look(_target);
        List<Row> rows = [];
        try
        {
            rows = part.Last(() => PlainText.Draw(_target.Colors, () => last(window.Room)));
        }
        finally
        {
            lock (_gate)
            {
                if (_parts.Remove(part)) Finish(part, rows, window);
                ends = _parts.Count == 0;
            }

            if (ends) KeepToasts(); // one that came in the last moment
        }
    }

    private void Finish(LivePart part, List<Row> rows, Window window)
    {
        int width = window.Width;
        bool ends = _parts.Count == 0;
        _leftOut = 0;
        if (ends)
        {
            _run?.Set();
            _run = null;
            owner?.IsShowing = false;
        }

        string tab = EndTab(part, ends);
        if (IsCovered || _isLeft)
        {
            Tell(tab, _target);
            // Below stands a question, or a window lies on it, so the last picture is a text that comes above or after it.
            var last = new FramePainter(_target.Colors);
            last.Draw(Frame([], rows, width));
            if (_isLeft) _target.WriteBytes(last.Take());
            else _texts.End(part, last.Length > 0 ? new WaitingText(_target, last.Take(), null, string.Empty) : null);
            return;
        }

        _hidden = false;
        bool replaces = !_painter.IsEmpty;
        if (replaces) _painter.Put(TogetherBegin);
        if (ends) _guard?.FlushRest();
        StartFresh(width);
        WriteWaiting(width, ends);
        _texts.End(part, null);
        // The last picture usually is the one that is shown, so only a few cells change.
        if (rows.Count > window.Rows || _restRows > 0) _painter.Erase(width);
        _painter.Draw(Frame([], rows, width));
        _painter.Forget();
        if (!ends)
        {
            _painter.Draw(Picture(window));
        }
        else if (_cursorHidden || _tab.State != 0)
        {
            _painter.Put(Rest());
        }

        _painter.Put(tab);
        if (replaces) _painter.Put(TogetherEnd);
        Send();
        if (ends) Close(width);
    }

    /// <summary>
    /// Ends the parts in which nothing moves any more, when text comes after them. <paramref name="now"/>: it comes in a moment.
    /// </summary>
    private void EndOver(bool now)
    {
        while (_texts.NextOver(now) is { } part) part.Close();
    }

    /// <summary>Says that nothing moves in this part any more. It stays in the picture until something else is written.</summary>
    public void Over(LivePart part) => _texts.Over(part);

    /// <summary>The picture ends before the time of these messages. Each one stays as a line, so that nobody misses it.</summary>
    private void KeepToasts()
    {
        if (_toasts?.Take() is not { Count: > 0 } toasts) return;
        foreach (Toast toast in toasts)
        {
            try
            {
                _target.Print(toast.AsLine());
            }
            catch (Exception)
            {
                // It could be drawn before. The end of the work is more important.
            }
        }
    }

    // ------------------------------------------------------------------ text above

    /// <summary>Keeps the codes until the next picture. False when nothing moves: then they can be written at once.</summary>
    public bool Take(UiOutput output, ReadOnlySpan<byte> codes)
    {
        if (Here is var here && here != this) return here.Take(output, codes);
        if (_screen?.Catch(output, codes) == true) return true;
        if (!KeepsText) return false;
        var text = new WaitingText(output, codes.ToArray(), null, string.Empty);
        if (text.EndsRow)
        {
            EndOver(now: true);
            _guard?.HandOverRest(); // the program wrote the start of this row
        }

        return KeepsText && Add(text);
    }

    /// <summary>The same for text that the program writes to the console by itself.</summary>
    public bool Take(TextWriter writer, string text) => KeepsText && Add(new WaitingText(null, [], writer, text));

    private bool Add(WaitingText text)
    {
        if (_broken) return true; // nobody sees it any more
        if (!_texts.Add(text)) return false;
        if (MayEnd) WriteNow();
        return true;
    }

    /// <summary>The program wrote something without a line end. The next picture shows it.</summary>
    public void RestGrows()
    {
        if (MayEnd) WriteNow();
    }

    /// <summary>
    /// After Ctrl+C the program may end at every moment, and no next picture comes. So its text is written at once. The one who writes
    /// may hold the lock of the console, so it does not wait for ever.
    /// </summary>
    private void WriteNow()
    {
        if (!_gate.TryEnter(200)) return;
        try
        {
            if (!MayEnd || _stopped || !CanDraw) return;
            Paint(_window);
            _painter.Put(Rest());
            Send();
            GiveKeysBack();
        }
        finally
        {
            _gate.Exit();
        }
    }

    /// <summary>Writes the text that waits, at the place of the picture. The picture has to be drawn again after it.</summary>
    private void WriteWaiting(int width, bool all)
    {
        WaitingText[] waiting = _texts.Take(all);
        if (waiting.Length == 0) return;
        _painter.Erase(width);
        StartFresh(width);
        foreach (WaitingText text in waiting) Write(text);
        if (all && waiting[^1].IsOpen) _painter.Put("\r\n");
    }

    private void Write(WaitingText text)
    {
        if (ReferenceEquals(text.Output, _target))
        {
            _painter.Put(text.Codes);
            return;
        }

        Send();
        try
        {
            text.Output?.WriteRaw(text.Codes);
            text.Writer?.Write(text.Text);
            text.Writer?.Flush();
        }
        catch (Exception)
        {
            // This output is gone. The picture stands on another one and goes on.
        }
    }

    // ------------------------------------------------------------------ questions and pauses

    /// <summary>
    /// A question needs the terminal for itself: the picture goes away and comes back a moment after the question is
    /// answered.
    /// </summary>
    public void DrawPrompt(Action draw)
    {
        lock (_gate)
        {
            if (!_texts.IsOpen)
            {
                draw();
                return;
            }

            if (_parts.Count > 0) Hide(keepsLine: false);
            _hidden = true;
            _promptAt = Clock.GetTimestamp();
            _drawsPrompt = true;
            try
            {
                draw();
            }
            finally
            {
                _drawsPrompt = false;
            }
        }
    }

    /// <summary>
    /// A question begins. Until <see cref="EndQuestion"/> it is drawn with <see cref="DrawPrompt"/>, nothing else moves, and text of
    /// other threads waits for <see cref="WriteAbove"/>.
    /// </summary>
    public void BeginQuestion(UiOutput output)
    {
        EndOver(now: true);
        Window window = Look(output);
        lock (_gate)
        {
            Open(output, window);
            _questions++;
        }
    }

    /// <summary>The question has its answer. What moved before comes back a moment later.</summary>
    public void EndQuestion()
    {
        EndOver(now: false);
        lock (_gate)
        {
            if (--_questions > 0) return;
            _promptAt = Clock.GetTimestamp();
            CloseWhenFree();
        }
    }

    private void CloseWhenFree()
    {
        if (_texts.IsOpen && _parts.Count == 0 && !IsCovered) Close(_window.Width);
    }

    /// <summary>The whole window that a program uses now. It lies on everything that is drawn here.</summary>
    public UiScreen? Screen => _screen;

    private bool IsCovered => _questions > 0 || _screen is not null || _lent is not null;

    /// <summary>A window lies on the normal output until <see cref="Uncover"/>: nothing moves, and the window keeps what others write.</summary>
    public void Cover(UiScreen screen)
    {
        EndOver(now: true);
        lock (_gate)
        {
            if (_parts.Count > 0) Hide(keepsLine: false);
            (_hidden, _screen) = (true, screen);
            Tell(Teller?.Leave(this), _target);
        }
    }

    /// <summary>The normal screen is back. What moved comes back a moment later, unless the program ends.</summary>
    public void Uncover(UiScreen screen)
    {
        if (_screen != screen) return;
        EndOver(now: false);
        lock (_gate)
        {
            if (_screen != screen) return;
            _screen = null;
            _promptAt = Clock.GetTimestamp();
            CloseWhenFree();
        }

        if (_endsLater) Rescue(ends: true);
    }

    /// <summary>True when text waits that belongs above an open question.</summary>
    public bool HasText => _questions > 0 && _texts.HasRows;

    /// <summary>Writes the text that waits, in the place of the question. The question has to be drawn again after it.</summary>
    public void WriteAbove()
    {
        WriteWaiting(_window.Width, false);
        Send();
    }

    /// <summary>Says that the question still waits for an answer.</summary>
    public void PromptWaits()
    {
        if (_texts.IsOpen) Volatile.Write(ref _promptAt, Clock.GetTimestamp());
    }

    /// <summary>It stands in the real terminal of this program with real keys.</summary>
    private bool IsOurs => drawsByItself && isConsole;

    /// <summary>The keys of a terminal at the other end of a connection. Null: they are the ones of the console.</summary>
    public StreamKeys? Keys => keys;

    /// <summary>Takes a key that waits in the terminal of this stage. False when there is none.</summary>
    public bool Look(out ConsoleKeyInfo key) => keys is null ? QuietKeys.TryRead(out key) : keys.TryReadNow(out key);

    /// <summary>Somebody can press a key while it moves.</summary>
    public bool HasKeys => IsOurs || (drawsByItself && keys is not null);

    /// <summary>True when the keys belong to the pictures and not to a question or to another program.</summary>
    public bool WantsKeys
    {
        get
        {
            bool busy = isConsole && PromptTerminal.IsBusy;
            lock (_gate) return !IsCovered && _texts.IsOpen && !_hidden && !busy && _parts.Exists(part => part.TakesKeys);
        }
    }

    /// <summary>Gives a key to everything that moves.</summary>
    public void Press(ConsoleKeyInfo key)
    {
        LivePart[] parts;
        lock (_gate) parts = [.. _parts];
        Teller?.IsHere();
        foreach (LivePart part in parts) part.Press(key); // outside of the lock: it can take its time, and it can write
    }

    /// <summary>Takes the picture away. A program that asks for a line by itself goes on in the line that it began.</summary>
    private void Hide(bool keepsLine)
    {
        if (_hidden && !keepsLine) return; // after a question. What was written since then has to be there before another program comes
        int width = _window.Width;
        if (keepsLine) _guard?.HandOverRest();
        else _guard?.FlushRest();
        WaitingText[] waiting = _texts.Take(all: true);
        _painter.Erase(width);
        foreach (WaitingText text in waiting) Write(text);
        if (_cursorHidden || _tab.State != 0) _painter.Put(Rest());
        Send();
        GiveKeysBack();
    }

    // ------------------------------------------------------------------ drawing

    private void Loop(ManualResetEventSlim run, Pulse? pulse)
    {
        int wait = FrameMs / 2, last = 0;
        pulse?.GoOn(wait);
        while (!run.Wait(wait))
        {
            if (pulse?.Beat(last * 2) == true) Continue(stopped: true);
            long before = Environment.TickCount64;
            try
            {
                Tick();
            }
            catch (Exception)
            {
                // Nobody can catch an error of this thread, and it would end the program. The next picture may be right again.
            }

            // Pictures that take long to make are drawn less often, so that most of the time is left for the work. One slow
            // picture says nothing: the first one always is, and a busy computer makes one slow now and then.
            int took = (int)(Environment.TickCount64 - before);
            wait = Math.Max(FrameMs, Math.Min(took, last) * 4);
            last = took;
            if (pulse?.Beat(wait) == true) Continue(stopped: true); // whoever saw this picture can have stopped the program before it came here
        }

        run.Dispose();
    }

    private bool CanDraw => _parts.Count > 0 && !IsCovered && _texts.IsOpen && !_broken && !_over;

    /// <summary>True when it is time for a picture.</summary>
    private bool IsDue => CanDraw && !IsSilent && !(_hidden && Clock.GetElapsedTime(Volatile.Read(ref _promptAt)) < PromptRest);

    /// <summary>Draws the picture of this moment.</summary>
    public void Tick()
    {
        EndOver(now: false);
        lock (_gate)
        {
            if (!IsDue || LeavesOut())
            {
                _toasts?.Hold(); // a question or a window covers them
                return;
            }
        }

        _toasts?.GoOn();
        Window window = Look(_target);
        Compose(window);
        if (_pulse?.Beat(0) == true) Continue(stopped: true); // it can stop here too
        lock (_gate)
        {
            if (!IsDue || _leftOut > 0) return; // the program ends or asks something since this picture was begun
            _tabRests |= _silent;
            _hidden = _silent = false;
            Paint(window);
        }
    }

    /// <summary>Writes the text that waits and the rows that the parts have made.</summary>
    private void Paint(Window window)
    {
        bool text = !_painter.IsEmpty && _texts.HasRows;
        if (text) _painter.Put(TogetherBegin);
        StartFresh(window.Width);
        WriteWaiting(window.Width, false);
        ScreenBuffer frame = Picture(window);
        // The system can stop the program at every moment then, or end it, and the shell needs its cursor.
        bool ends = StopSignal.Last is { IsOpen: true }, shows = ends || ShellStop.IsDeaf;
        if (_cursorHidden ? shows : frame.Height > 0 && !shows)
        {
            _cursorHidden = !_cursorHidden;
            _painter.Put(_cursorHidden ? "\x1b[?25l" : "\x1b[?25h");
        }

        // When the program ends, .NET has given the echo back just before, and nobody would do it again.
        if (IsOurs && frame.Height > 0 && !ends) QuietKeys.Keep();
        _painter.Draw(frame);
        ShowTab(ends);
        if (text) _painter.Put(TogetherEnd);
        Send();
    }

    /// <summary>
    /// Asks all parts and messages for their rows. What scrolled out of the window cannot be drawn again, so they never need more rows
    /// than it has.
    /// </summary>
    private void Compose(Window window)
    {
        LivePart[] parts;
        lock (_gate) parts = [.. _parts];
        TimeSpan? before = _moment;
        _moment = Clock.GetElapsedTime(_started);
        try
        {
            int room = Math.Max(1, window.Rows - _restRows);
            for (int i = 0; i < parts.Length; i++)
            {
                int own = Math.Max(1, room - (parts.Length - i - 1));
                parts[i].Refresh(window.Room, own, _target.Colors);
                room -= Math.Min(own, parts[i].Shown.Count);
            }

            if (_toasts is not { } toasts) return;
            toasts.Pass();
            PlainText.Draw(_target.Colors, () => toasts.Draw(window.Room, window.Rows, ThemeManager.Current));
        }
        finally
        {
            _moment = before;
        }
    }

    /// <summary>The picture from the rows that <see cref="Compose"/> made.</summary>
    private ScreenBuffer Picture(Window window)
    {
        List<Row> rest = RestRows(window), rows = [];
        _restRows = rest.Count;
        int room = Math.Max(1, window.Rows - rest.Count);
        for (int i = 0; i < _parts.Count; i++)
        {
            int most = Math.Max(1, room - rows.Count - (_parts.Count - i - 1));
            rows.AddRange(_parts[i].Shown.GetRange(0, Math.Min(most, _parts[i].Shown.Count)));
        }

        if (rows.Count > room) rows.RemoveRange(room, rows.Count - room);
        if (_toasts is { } toasts) rows = toasts.Cover(rows, window.Room, room, ThemeManager.Current);
        return Frame(rest, rows, window.Width);
    }

    /// <summary>Text of the program that has no line end yet, for example its own question. It stands above the picture until the line is whole.</summary>
    private List<Row> RestRows(Window window)
    {
        int most = Math.Min(MostRestRows, window.Rows - 1);
        if (most <= 0 || _guard?.Rest(window.Width, most) is not { Length: > 0 } text) return [];
        List<Row> rows = new AnsiText(text).RowsFor(window.Width);
        return rows.Count > most ? rows[^most..] : rows;
    }

    /// <summary>Shows a short message over the picture. False when nothing moves.</summary>
    public bool Show(Toast toast)
    {
        ToastPile toasts;
        lock (_gate)
        {
            if (_parts.Count == 0) return false;
            toasts = _toasts ??= new ToastPile(Clock);
        }

        // It is drawn once in the thread of the program. So a fault in its component comes to the one who shows it.
        Window window = _window;
        PlainText.Draw(_target.Colors, () => toasts.Add(toast, window.Room, window.Rows, ThemeManager.Current));
        lock (_gate) return _parts.Count > 0 || !toasts.Remove(toast);
    }

    private ScreenBuffer Frame(List<Row> rest, List<Row> rows, int width)
    {
        rows = _target.Dress(rows);
        if (rest.Count > 0) rows = [.. rest, .. rows];
        var frame = ScreenBuffer.Create(width, rows.Count);
        TextLayout.Draw(frame, 0, 0, rows, rows.Count);
        return frame;
    }

    /// <summary>Asks for the size of the window. The function for it is code of the program: when it fails, the last size is good enough.</summary>
    private Window Look(UiOutput output)
    {
        try
        {
            (int width, int height) = output.Size;
            var now = new Window(Math.Max(1, width) + output.Inset, Math.Max(1, height), output.Inset);
            if (ReferenceEquals(output, _target) && now != _window) _window = now;
            return now;
        }
        catch (Exception)
        {
            return _window;
        }
    }

    /// <summary>The codes that give the terminal back: a visible cursor and no progress in the tab.</summary>
    private string Rest()
    {
        string codes = (_cursorHidden ? "\x1b[?25h" : string.Empty) + (_tab.State != 0 ? default(TabState).Codes : string.Empty);
        (_cursorHidden, _tab) = (false, default);
        return codes;
    }

    private void Send()
    {
        if (_painter.Length == 0) return;
        byte[] codes = _painter.Take();
        try
        {
            _target.WriteRaw(codes);
        }
        catch (Exception)
        {
            _broken = true; // the terminal is gone, the work goes on
        }
    }

    // ------------------------------------------------------------------ the end of the program

    /// <summary>
    /// Gives the terminal back in a hurry: Ctrl+C, a crash or the end of the program. When the program goes on after
    /// that, the next picture follows half a second later. <paramref name="ends"/>: it does not go on. <paramref name="stops"/>: it was Ctrl+Z.
    /// </summary>
    public void Rescue(bool ends = false, bool stops = false)
    {
        if (_over || !_texts.IsOpen) return;
        Volatile.Write(ref _rescued, Environment.TickCount64);
        if (_screen is not null)
        {
            _endsLater |= ends; // the window gives the terminal back
            return;
        }

        if (_questions == 0 && !_broken) ComposeQuickly();
        string tab = ends ? string.Empty : RestTab(stops);
        bool entered = _gate.TryEnter(1000);
        try
        {
            if (!entered)
            {
                (_silentSince, _silent, _over) = (Clock.GetTimestamp(), true, _over || ends);
                _target.WriteRaw(Encoding.ASCII.GetBytes("\x1b[?25h" + default(TabState).Codes + tab));
                (_cursorHidden, _tab) = (false, default);
                GiveKeysBack();
                return;
            }

            _leftOut = 0;
            if (ends) _guard?.FlushRest();
            if (CanDraw && !_hidden) Paint(_window);
            else if (_lent is not null) WriteWaiting(_window.Width, all: true);
            _painter.Put(Rest() + tab);
            if (ends) WriteLast();
            Send();
            GiveKeysBack();
            (_silentSince, _silent) = (Clock.GetTimestamp(), true);
        }
        catch (Exception)
        {
            // Nothing more can be done for the terminal, and the fault that led here is the one to show.
        }
        finally
        {
            if (entered) _gate.Exit();
        }
    }

    /// <summary>
    /// Ctrl+Z: gives the terminal back and draws nothing until <see cref="Continue"/>. After "fg" the thread of the pictures runs before anybody
    /// has said so, and what it writes would stand in the text of the shell.
    /// </summary>
    public void Stop()
    {
        Rescue(stops: true);
        _stopped = true;
        _toasts?.Hold();
    }

    /// <summary>
    /// Makes the last picture. Components are code of the program and can wait for something that never comes. So another thread
    /// asks them, and after a moment the old rows are good enough.
    /// </summary>
    private void ComposeQuickly()
    {
        var thread = new Thread(() =>
        {
            try
            {
                EndOver(now: false);
                Compose(Look(_target));
            }
            catch (Exception)
            {
                // The rows of the last picture stay.
            }
        })
        { IsBackground = true, Name = "Consolette last picture" };
        thread.Start();
        thread.Join(300);
    }

    /// <summary>The program ends. What it still writes goes straight to the terminal, below the last picture.</summary>
    private void WriteLast()
    {
        _over = true;
        foreach (WaitingText text in _texts.TakeRest()) Write(text);
    }

    /// <summary>
    /// After "fg" in the shell other text stands below the old picture, so a new one begins. <paramref name="stopped"/>: it was Ctrl+Z. Without that the
    /// program was stopped by force, or it never was: zsh says "go on" also after Ctrl+C and when another program of the pipe has ended. Then the
    /// old picture is still the last thing on the screen. Both signals come at the same time and in any order, so the next pictures are left out until it is
    /// clear that the work goes on.
    /// </summary>
    public void Continue(bool stopped)
    {
        if (!stopped && (_pulse is { MayHaveStopped: false } || Environment.TickCount64 - Volatile.Read(ref _rescued) < 5000)) return;
        lock (_gate)
        {
            if (stopped) _painter.Forget();
            else _leftOut = 6;
            _silent = _stopped = false;
            Teller?.Wake();
            if (_parts.Count > 0 && IsOurs) QuietKeys.GoOn(); // it may have been in the background until now
        }

        _pulse?.Heard();
    }

    /// <summary>True for the next pictures after a "go on". With the last one of them it is clear that other text stands below the old picture.</summary>
    private bool LeavesOut()
    {
        if (_leftOut == 0) return false;
        if (--_leftOut == 0) _painter.Forget();
        return _leftOut > 0;
    }
}
