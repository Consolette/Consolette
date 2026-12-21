using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>What the tab or the taskbar of the terminal shows. State 0 is nothing, 1 a bar, 2 an error, 3 a moving bar, 4 a pause.</summary>
internal readonly record struct TabState(int State, int Percent)
{
    public string Codes => $"\x1b]9;4;{State};{Percent}\x1b\\";
}

/// <summary>Something that moves at the bottom of the output: a progress, a status, a list of steps, a live picture.</summary>
internal abstract class LivePart
{
    /// <summary>The rows that could be drawn last. They stay when the next ones cannot be made.</summary>
    internal List<Row> Shown { get; set; } = [];

    /// <summary>The rows of this moment, at most <paramref name="height"/>.</summary>
    internal abstract List<Row> Rows(int width, int height);

    /// <summary>What the tab of the terminal shows.</summary>
    internal virtual TabState Tab => default;

    /// <summary>True when keys do something in it.</summary>
    internal virtual bool TakesKeys => false;

    internal virtual void Press(ConsoleKeyInfo key)
    {
    }
}

/// <summary>
/// The one place that draws moving pictures. Everything that moves at the same time stands below each other at the
/// bottom of the output. Other text goes above it. A thread of its own draws at most 20 pictures per second, so the
/// work never waits for the terminal.
/// </summary>
#pragma warning disable CA1001 // End() gives back the guard and the clock of the thread. There is one stage for a terminal.
internal sealed class LiveStage(bool drawsByItself, bool isConsole = true) : ITextCatcher
#pragma warning restore CA1001
{
    private const int FrameMs = 50;

    /// <summary>Terminals that know these codes show everything between them at once. Others ignore them.</summary>
    internal const string TogetherBegin = "\x1b[?2026h", TogetherEnd = "\x1b[?2026l";

    private static readonly TimeSpan PromptRest = TimeSpan.FromMilliseconds(200), SignalRest = TimeSpan.FromMilliseconds(500);

    private ToastPile? _toasts; // short messages over the picture

    /// <summary>Text that waits until the next picture: codes for a stream, or text for a writer of the program.</summary>
    private readonly record struct Waiting(UiOutput? Output, byte[] Codes, TextWriter? Writer, string Text);

    [ThreadStatic] private static bool _drawsPrompt;
    [ThreadStatic] private static TimeSpan? _moment;

    private readonly Lock _queueGate = new();
    private readonly object _gate = new(); // held while a picture is made and written; always taken before _queueGate
    private readonly List<LivePart> _parts = [];
    private readonly List<Waiting> _queue = [];
    private volatile bool _active;
    private int _pauses, _questions;
    private bool _hidden, _cursorHidden, _broken;
    private long _promptAt, _silentSince;
    private volatile bool _silent;
    private long _started;
    private TabState _tab;
    private UiOutput _target = UiOutput.Console;
    private FramePainter _painter = new(ColorMode.None);
    private ConsoleGuard? _guard;
    private ManualResetEventSlim? _run;

    /// <summary>The time since the picture that is drawn now began. Null when a component is drawn for a still picture.</summary>
    public static TimeSpan? Moment => _moment;

    /// <summary>True when text has to wait for the next picture. False: it can be written at once.</summary>
    public bool KeepsText => _active && !_drawsPrompt && Volatile.Read(ref _pauses) == 0;

    private TimeProvider Clock => _target.Clock;

    /// <summary>Shows a part below the ones that already move.</summary>
    public void Begin(LivePart part, UiOutput output)
    {
        lock (_gate)
        {
            Open(output);
            _parts.Add(part);
            if (_parts.Count > 1) return;

            _started = Clock.GetTimestamp();
            (_tab, _hidden, _cursorHidden, _broken, _silent) = (default, _questions > 0, false, false, false);
            if (!drawsByItself) return;

            if (isConsole) QuietKeys.Begin();
            var run = _run = new ManualResetEventSlim();
            new Thread(() => Loop(run)) { IsBackground = true, Name = "Consolette pictures" }.Start();
        }
    }

    /// <summary>From now on everything else that is written waits for the next picture and goes above it.</summary>
    private void Open(UiOutput output)
    {
        if (_active) return;
        _target = output;
        _painter = new FramePainter(output.Colors).Put(UiOutput.FreshLine(output.Width + output.Inset));
        lock (_queueGate) _active = true;
        if (drawsByItself && isConsole) _guard = new ConsoleGuard(this);
        Send();
    }

    /// <summary>Everything goes straight to the terminal again. Text that came in the meantime is written before.</summary>
    private void Close(int width)
    {
        while (true)
        {
            WriteWaiting(width, true);
            Send();
            lock (_queueGate)
            {
                if (_queue.Count > 0) continue;
                _active = false;
                break;
            }
        }

        _guard?.Dispose();
        _guard = null;
    }

    /// <summary>Takes a part away. Its last rows stay in the output, above everything that still moves.</summary>
    public void End(LivePart part, Func<int, List<Row>> last)
    {
        lock (_gate)
        {
            if (!_parts.Remove(part)) return;
            List<Row> rows = [];
            try
            {
                rows = PlainText.Draw(_target.Colors == ColorMode.None, () => last(_target.Width));
            }
            finally
            {
                Finish(rows);
            }
        }
    }

    private void Finish(List<Row> rows)
    {
        (int width, int height) = Size();
        bool ends = _parts.Count == 0;
        if (ends)
        {
            _run?.Set();
            _run = null;
        }

        if (ends && _toasts?.Take() is { Count: > 0 } toasts) KeepToasts(toasts);
        if (_questions > 0)
        {
            // Below stands a question, so the last picture is a text that goes above it.
            var last = new FramePainter(_target.Colors);
            last.Draw(Frame(rows, width));
            Add(new Waiting(_target, last.Take(), null, string.Empty));
            return;
        }

        _hidden = false;
        bool replaces = !_painter.IsEmpty;
        if (replaces) _painter.Put(TogetherBegin);
        WriteWaiting(width, ends);
        // The last picture usually is the one that is shown, so only a few cells change.
        if (rows.Count > Math.Max(1, height - 1)) _painter.Erase(width);
        _painter.Draw(Frame(rows, width));
        _painter.Forget();
        if (!ends)
        {
            _painter.Draw(Frame(Compose(width, height), width));
        }
        else if (_cursorHidden || _tab.State != 0)
        {
            _painter.Put(Rest());
        }

        if (replaces) _painter.Put(TogetherEnd);
        Send();
        if (ends) Close(width);
    }

    /// <summary>The picture ends before the time of these messages. Each one stays as a line, so that nobody misses it.</summary>
    private void KeepToasts(List<Toast> toasts)
    {
        _toasts = null;
        foreach (Toast toast in toasts) _target.Print(toast.AsLine());
    }

    // ------------------------------------------------------------------ text above

    /// <summary>Keeps the codes until the next picture. False when nothing moves: then they can be written at once.</summary>
    public bool Take(UiOutput output, ReadOnlySpan<byte> codes) =>
        KeepsText && Add(new Waiting(output, codes.ToArray(), null, string.Empty));

    /// <summary>The same for text that the program writes to the console by itself.</summary>
    public bool Take(TextWriter writer, string text) => KeepsText && Add(new Waiting(null, [], writer, text));

    private bool Add(Waiting text)
    {
        lock (_queueGate)
        {
            if (!_active || _pauses > 0) return false;
            _queue.Add(text);
            return true;
        }
    }

    /// <summary>Writes the text that waits, at the place of the picture. The picture has to be drawn again after it.</summary>
    private void WriteWaiting(int width, bool withRest)
    {
        if (withRest) _guard?.FlushRest();
        Waiting[] waiting;
        lock (_queueGate)
        {
            if (_queue.Count == 0) return;
            waiting = [.. _queue];
            _queue.Clear();
        }

        _painter.Erase(width);
        foreach (Waiting text in waiting)
        {
            if (ReferenceEquals(text.Output, _target))
            {
                _painter.Put(text.Codes);
                continue;
            }

            Send();
            text.Output?.WriteRaw(text.Codes);
            text.Writer?.Write(text.Text);
            text.Writer?.Flush();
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
            if (!_active || _pauses > 0)
            {
                draw();
                return;
            }

            if (_parts.Count > 0) Hide();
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
        lock (_gate)
        {
            Open(output);
            _questions++;
        }
    }

    /// <summary>The question has its answer. What moved before comes back a moment later.</summary>
    public void EndQuestion()
    {
        lock (_gate)
        {
            if (--_questions > 0) return;
            _promptAt = Clock.GetTimestamp();
            if (_parts.Count == 0) Close(_target.Width + _target.Inset);
        }
    }

    /// <summary>True when text waits that belongs above an open question.</summary>
    public bool HasText
    {
        get
        {
            lock (_queueGate) return _questions > 0 && _queue.Count > 0;
        }
    }

    /// <summary>Writes the text that waits, in the place of the question. The question has to be drawn again after it.</summary>
    public void WriteAbove()
    {
        WriteWaiting(_target.Width + _target.Inset, false);
        Send();
    }

    /// <summary>Says that the question still waits for an answer.</summary>
    public void PromptWaits()
    {
        if (_active) Volatile.Write(ref _promptAt, Clock.GetTimestamp());
    }

    /// <summary>Takes the picture away until the result is disposed.</summary>
    public IDisposable Pause()
    {
        lock (_gate)
        {
            if (_parts.Count > 0) Hide();
            lock (_queueGate) _pauses++;
            return new Resume(this);
        }
    }

    /// <summary>It stands in the real terminal of this program with real keys.</summary>
    public bool HasKeys => drawsByItself && isConsole;

    /// <summary>True when the keys belong to the pictures and not to a question or to another program.</summary>
    public bool WantsKeys
    {
        get
        {
            lock (_gate) return _questions == 0 && _pauses == 0 && !_hidden && !PromptTerminal.IsBusy && _parts.Exists(part => part.TakesKeys);
        }
    }

    /// <summary>Gives a key to everything that moves.</summary>
    public void Press(ConsoleKeyInfo key)
    {
        LivePart[] parts;
        lock (_gate) parts = [.. _parts];
        foreach (LivePart part in parts) part.Press(key); // outside of the lock: it can take its time, and it can write
    }

    private void Hide()
    {
        if (_hidden) return;
        WriteWaiting(_target.Width + _target.Inset, true);
        _painter.Erase(_target.Width + _target.Inset);
        if (_cursorHidden || _tab.State != 0) _painter.Put(Rest());
        Send();
    }

    private sealed class Resume(LiveStage stage) : IDisposable
    {
        private LiveStage? _stage = stage;

        public void Dispose()
        {
            LiveStage? stage = Interlocked.Exchange(ref _stage, null);
            if (stage is null) return;
            lock (stage._queueGate) stage._pauses--;
        }
    }

    // ------------------------------------------------------------------ drawing

    private void Loop(ManualResetEventSlim run)
    {
        int wait = FrameMs / 2, last = 0;
        while (!run.Wait(wait))
        {
            long before = Environment.TickCount64;
            Tick();
            // Pictures that take long to make are drawn less often, so that most of the time is left for the work. One slow
            // picture says nothing: the first one always is, and a busy computer makes one slow now and then.
            int took = (int)(Environment.TickCount64 - before);
            wait = Math.Max(FrameMs, Math.Min(took, last) * 4);
            last = took;
        }

        run.Dispose();
    }

    /// <summary>Draws the picture of this moment.</summary>
    public void Tick()
    {
        lock (_gate)
        {
            if (_parts.Count == 0 || _questions > 0 || _pauses > 0 || _broken) return;
            if (_hidden && Clock.GetElapsedTime(Volatile.Read(ref _promptAt)) < PromptRest) return;
            if (_silent && Clock.GetElapsedTime(_silentSince) < SignalRest) return;
            _hidden = _silent = false;
            Draw();
        }
    }

    private void Draw()
    {
        (int width, int height) = Size();
        ScreenBuffer frame = Frame(Compose(width, height), width);
        if (_silent) return; // the program ends, and the terminal was given back while this picture was made
        bool text;
        lock (_queueGate) text = _queue.Count > 0 && !_painter.IsEmpty;
        if (text) _painter.Put(TogetherBegin);
        WriteWaiting(width, false);
        if (!_cursorHidden && frame.Height > 0)
        {
            _painter.Put("\x1b[?25l");
            _cursorHidden = true;
        }

        _painter.Draw(frame);
        TabState tab = UI.TabProgress ? _parts.Select(p => p.Tab).FirstOrDefault(t => t.State != 0) : default;
        if (tab != _tab) _painter.Put(tab.Codes);
        _tab = tab;
        if (text) _painter.Put(TogetherEnd);
        Send();
    }

    /// <summary>The rows of all parts. What scrolled out of the window cannot be drawn again, so they never need more rows than it has.</summary>
    private List<Row> Compose(int width, int height)
    {
        width = Math.Max(1, width - _target.Inset);
        var rows = new List<Row>();
        int room = Math.Max(1, height - 1);
        TimeSpan? before = _moment;
        _moment = Clock.GetElapsedTime(_started);
        try
        {
            for (int i = 0; i < _parts.Count; i++)
            {
                int own = Math.Max(1, room - rows.Count - (_parts.Count - i - 1));
                try
                {
                    LivePart part = _parts[i];
                    part.Shown = PlainText.Draw(_target.Colors == ColorMode.None, () => part.Rows(width, own));
                }
                catch (Exception)
                {
                    // The work changes this picture in the same moment, for example it adds a row to a table. The next
                    // one is right again. A real fault in a component shows up at the end, in the thread of the work.
                }

                rows.AddRange(_parts[i].Shown.Take(own));
            }
        }
        finally
        {
            _moment = before;
        }

        if (rows.Count > room) rows.RemoveRange(room, rows.Count - room);
        if (_toasts is null) return rows;
        _toasts.Pass();
        return PlainText.Draw(_target.Colors == ColorMode.None, () => _toasts.Cover(rows, width, room, ThemeManager.Current));
    }

    /// <summary>Shows a short message over the picture. False when nothing moves.</summary>
    public bool Show(Toast toast)
    {
        lock (_gate)
        {
            if (_parts.Count == 0) return false;
            _toasts ??= new ToastPile(Clock, isTest: GuideOutput.Without(_target) is MemoryOutput { IsTest: true });
            _toasts.Add(toast);
            return true;
        }
    }

    private ScreenBuffer Frame(List<Row> rows, int width)
    {
        rows = _target.Dress(rows);
        var frame = ScreenBuffer.Create(width, rows.Count);
        TextLayout.Draw(frame, 0, 0, rows, rows.Count);
        return frame;
    }

    private (int Width, int Height) Size()
    {
        (int width, int height) = _target.Size;
        return (Math.Max(1, width) + _target.Inset, Math.Max(1, height));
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
        catch (IOException)
        {
            _broken = true; // the terminal is gone, the work goes on
        }
    }

    // ------------------------------------------------------------------ the end of the program

    /// <summary>
    /// Gives the terminal back in a hurry: Ctrl+C, a crash or the end of the program. When the program goes on after
    /// that, the next picture follows half a second later.
    /// </summary>
    public void Rescue()
    {
        bool entered = Monitor.TryEnter(_gate, 1000);
        try
        {
            if (_parts.Count == 0 || _pauses > 0) return;
            if (!entered)
            {
                (_silentSince, _silent) = (Clock.GetTimestamp(), true);
                _target.WriteRaw(Encoding.ASCII.GetBytes("\x1b[?25h" + default(TabState).Codes));
                (_cursorHidden, _tab) = (false, default);
                return;
            }

            if (!_hidden && !_broken && !_silent) Draw();
            _painter.Put(Rest());
            Send();
            (_silent, _silentSince) = (true, Clock.GetTimestamp());
        }
        catch (Exception)
        {
            // Nothing more can be done for the terminal, and the fault that led here is the one to show.
        }
        finally
        {
            if (entered) Monitor.Exit(_gate);
        }
    }

    /// <summary>After "fg" in the shell other text stands below the old picture, so a new one begins.</summary>
    public void Continue()
    {
        lock (_gate)
        {
            _painter.Forget();
            _silent = false;
            if (_parts.Count > 0 && HasKeys) QuietKeys.Begin(); // it may have been in the background until now
        }
    }
}
