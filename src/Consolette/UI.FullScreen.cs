using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

// Programs that use the whole window, like an editor or a monitor.
public static partial class UI
{
    /// <summary>
    /// Gives the whole window to <paramref name="work"/> and gives it back afterwards, exactly as it was: also after an exception
    /// and after Ctrl+C. Returns false when the user pressed Ctrl+C.
    /// <code>
    /// UI.FullScreen(screen =>
    /// {
    ///     do screen.Show(Picture());
    ///     while (screen.ReadKey().Key != ConsoleKey.Q);
    /// });
    /// </code>
    /// In a pipe or a file there is no window: the first picture before a key is written once.
    /// </summary>
    public static bool FullScreen(Action<UiScreen> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        _ = Theme; // it asks the terminal for its background, and later the keys belong to the screen
        UiOutput? before = Redirected.Value;
        using var screen = new UiScreen(GuideOutput.Without(Output)); // the line of a guide ends where a whole window begins
        Redirected.Value = screen.Writer;
        try
        {
            work(screen);
        }
        catch (OperationCanceledException) when (screen.HasEnded || screen.IsCtrlC)
        {
        }
        catch
        {
            // Not only "finally": without a catch the runtime would print the exception on the screen that disappears.
            screen.Dispose();
            throw;
        }
        finally
        {
            Redirected.Value = before;
        }

        bool stopped = screen.IsCtrlC;
        screen.Dispose();
        screen.PrintLast();
        return !stopped;
    }

    /// <summary>
    /// Shows a picture in the whole window and draws it again after every key, after a new size of the window and, with
    /// <paramref name="every"/>, again and again. <paramref name="key"/> gets the keys and returns false to end; without it q, Esc and
    /// Ctrl+C end. <c>UI.FullScreen(() => Dashboard(), every: TimeSpan.FromSeconds(1))</c> A <see cref="Section"/> and an
    /// <see cref="Accordion"/> in the picture get their keys first.
    /// </summary>
    public static bool FullScreen(Func<UiComponent> draw, Func<ConsoleKeyInfo, bool>? key = null, TimeSpan? every = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        key ??= pressed => pressed.Key is not (ConsoleKey.Q or ConsoleKey.Escape);
        return FullScreen(screen =>
        {
            do screen.Show(draw);
            while ((every is { } pause ? screen.ReadKey(pause) : screen.ReadKey()) is not { } pressed || screen.Use(pressed) || key(pressed));
        });
    }
}

/// <summary>The whole window, see <see cref="UI.FullScreen(Action{UiScreen})"/>.</summary>
public sealed partial class UiScreen : IDisposable
{
    private readonly UiOutput _output;
    private readonly bool _interactive, _plain;
    private readonly TerminalSession.Scope? _session;
    private readonly List<PosixSignalRegistration> _signals = [];
    private readonly FrameDiff _diff = new();
    private readonly Lock _gate = new();
    private Func<UiComponent>? _draw;
    private ScreenBuffer? _shown;
    private IInputReader? _reader;
    private readonly UiScreen? _outer; // a question on the whole window can be asked while the program already uses it
    private bool _open, _covered, _typing, _dirty = true; // typing: the cursor stands in a field of the picture
    private int _interrupts, _opened, _seen;

    internal UiScreen(UiOutput output, IInputReader? reader = null)
    {
        (_output, _reader, Writer) = (output, reader, new Output(output, this));
        _interactive = output.IsInteractive;
        _plain = _interactive && UI.Plain;
        if (!_interactive) return;

        _outer = (output as Output)?.Screen;
        bool memory = output is MemoryOutput or MemoryScreen; // it has nothing to do with the terminal of the program
        IsInside = _outer is not null || (!memory && TerminalSession.IsActive);
        if (IsInside)
        {
            Stopped = _outer?.Stopped ?? default;
            if (_outer is null) Console.CancelKeyPress += Interrupted;
            else _outer._covered = true;
        }
        else if (!memory)
        {
            _session = TerminalSession.Begin();
            Stopped = _session.CtrlC;
            Console.CancelKeyPress += Interrupted;
            AppDomain.CurrentDomain.ProcessExit += Leave; // Environment.Exit
            AppDomain.CurrentDomain.UnhandledException += Leave; // in another thread
            Watch(PosixSignal.SIGTERM, Close); // "kill"
            if (!OperatingSystem.IsWindows())
            {
                Watch(PosixSignal.SIGQUIT, Close);
                Watch(PosixSignal.SIGHUP, Close);
                Watch(PosixSignal.SIGTSTP, Close); // Ctrl+Z shows the shell again …
                Watch(PosixSignal.SIGCONT, Open); // … and "fg" comes back
            }
        }

        Open();
    }

    /// <summary>The columns of the window.</summary>
    public int Width => _output.Width;

    /// <summary>The rows of the window.</summary>
    public int Height => Math.Max(1, _output.Size.Height);

    /// <summary>Is cancelled when the user presses Ctrl+C. Give it to long work.</summary>
    public CancellationToken Stopped { get; }

    /// <summary>The output for everything that is written while the window is used.</summary>
    internal Output Writer { get; }

    internal bool IsCtrlC => _interrupts > 0 || Stopped.IsCancellationRequested || _outer?.IsCtrlC == true;

    /// <summary>True when somebody else has opened the window before and closes it later.</summary>
    internal bool IsInside { get; }

    /// <summary>True when the picture has to be drawn again: another size, or something else was written over it.</summary>
    internal bool IsOutdated =>
        _dirty || _shown is null || (_shown.Width, _shown.Height) != (Width, Height) || (_outer is not null && _outer._opened != _seen);

    /// <summary>True when the work was ended on purpose.</summary>
    internal bool HasEnded { get; private set; }

    /// <summary>Shows a component. A <see cref="Split"/> and a pane fill the window. Only what is different is drawn again.</summary>
    public void Show(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Show(() => component);
    }

    /// <summary>Shows what the function returns. It is asked again when the window gets another size.</summary>
    public void Show(Func<UiComponent> draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        ThrowIfStopped();
        _draw = draw;
        if (_interactive && (!_plain || _spoken is null || _pressed)) Draw();
    }

    /// <summary>Shows the rows that the function returns for a height.</summary>
    internal void Show(Func<int, List<Row>> rows)
    {
        var picture = new Picture(rows);
        Show(() => picture);
    }

    /// <summary>
    /// Waits for a key. Meanwhile the picture follows the size of the window. After Ctrl+C it does not return, <see cref="UI.FullScreen(Action{UiScreen})"/> ends.
    /// </summary>
    public ConsoleKeyInfo ReadKey() => Next(null)!.Value;

    /// <summary>Waits for a key, but not longer than this. Returns null when no key was pressed.</summary>
    public ConsoleKeyInfo? ReadKey(TimeSpan timeout) => Next(timeout);

    private ConsoleKeyInfo? Next(TimeSpan? timeout)
    {
        if (!_interactive) End(); // nobody can press a key: the picture is done
        _reader ??= UI.TestKeys ?? (IInputReader)Keyboard();
        if (_plain && timeout is null && _draw is not null) Draw(); // nothing changes any more until a key comes
        if (_reader is IKeySource console && !WaitFor(console, timeout)) return null;
        if (_draw is not null && !_plain && IsOutdated) Draw(); // keys of a test do not wait
        _pressed = _reader.TryReadKey(out ConsoleKeyInfo key, Stopped);
        if (_pressed) return key;
        ThrowIfStopped();
        if (_reader is IKeySource) End(); // the terminal is gone
        throw new OperationCanceledException("There are no more keys.");
    }

    private static ConsoleInputReader Keyboard() => TerminalDetection.IsInputInteractive()
        ? new ConsoleInputReader()
        : throw new InvalidOperationException("Cannot read a key: standard input is redirected. Run the application in an interactive terminal.");

    /// <summary>Waits. The picture follows the size of the window, and Ctrl+C ends the work.</summary>
    public void Wait(TimeSpan time)
    {
        if (!_interactive) End();
        if (_output is not MemoryOutput) WaitFor(null, time);
    }

    private bool WaitFor(IKeySource? keys, TimeSpan? timeout)
    {
        long start = Environment.TickCount64;
        while (true)
        {
            ThrowIfStopped();
            if (keys?.PeekKey() == true) return true;
            if (_draw is not null && !_plain && IsOutdated) Draw();
            _output.Stage?.PromptWaits();
            double left = timeout is { } time ? time.TotalMilliseconds - (Environment.TickCount64 - start) : 16;
            if (left <= 0) return false;
            Thread.Sleep((int)Math.Ceiling(Math.Min(16, left)));
        }
    }

    private void ThrowIfStopped()
    {
        if (IsCtrlC) End();
    }

    private void End()
    {
        HasEnded = true;
        throw new OperationCanceledException("The screen is closed.");
    }

    // In plain mode a picture is normal text: it comes at the start and after a key, when it is another one than before.
    private string? _spoken;
    private bool _pressed;

    private void Speak()
    {
        UiComponent picture = _draw!();
        string text = picture.ToText(Width);
        _pressed = false;
        if (text == _spoken) return;
        if (_spoken is not null) _output.WriteLine();
        _spoken = text;
        _output.Print(picture);
    }

    private void Draw()
    {
        if (_plain)
        {
            Speak();
            return;
        }

        var frame = ScreenBuffer.Create(Width, Height);
        int used = 0;
        if (_draw is not null) used = Math.Min(TextLayout.Draw(frame, 0, 0, Fill(_draw(), frame.Width, frame.Height), frame.Height), frame.Height);
        LayOver(frame);
        Write(frame, used);
    }

    /// <summary>Puts the short messages on the picture and writes what is different. Also called by their clock, so it must not ask the program.</summary>
    private void Write(ScreenBuffer page, int used)
    {
        lock (_gate)
        {
            (_page, _used) = (page, used);
            if (!_open || _covered || _outer is { _open: false }) return;
            ScreenBuffer frame = WithToasts(page);
            (int Column, int Row)? cursor = _output.HasCursor ? Caret.Take(frame) : null;
            // After another size or after foreign text everything is drawn again. All of it is one write, so nothing flickers.
            bool all = IsOutdated || _shown!.Width != frame.Width || _shown.Height != frame.Height;
            _diff.Compute(all ? ScreenBuffer.Create(frame.Width, frame.Height) : _shown!, frame, _output.Colors);
            (_shown, _dirty, _seen) = (frame, false, _outer?._opened ?? 0);
            if (_diff.Length == 0 && !all) return;
            byte[] start = System.Text.Encoding.ASCII.GetBytes((_typing ? Caret.Hide : string.Empty) + (all ? "\x1b[0m\x1b[2J\x1b[H" : "\x1b[H"));
            byte[] end = System.Text.Encoding.ASCII.GetBytes(cursor is { } at ? $"\e[{at.Row + 1};{at.Column + 1}H{Caret.Show}" : Below(frame));
            _typing = cursor is not null;
            byte[] picture = [.. start, .. _diff.Bytes, .. end];
            try
            {
                Write(() => _output.WriteBytes(picture));
            }
            catch (IOException) when (_interactive)
            {
                End(); // the terminal is gone
            }
        }
    }

    /// <summary>The first row below the picture. A question without a place of its own comes there.</summary>
    private string Below(ScreenBuffer frame) => $"\e[{Math.Min(_used + 1, frame.Height)};1H";

    /// <summary>Something else is written now, so the cursor leaves the field.</summary>
    private void LeaveField()
    {
        lock (_gate)
        {
            if (!_typing || _shown is null) return;
            _typing = false;
            _output.WriteCodes(Caret.Hide + Below(_shown));
        }
    }

    // ------------------------------------------------------------------ the terminal

    /// <summary>What moves in the normal output goes away first and comes back when the window is free again.</summary>
    private void Write(Action write)
    {
        if (_output.Stage is { } stage) stage.DrawPrompt(write);
        else write();
    }

    private void Open()
    {
        lock (_gate)
        {
            if (_open) return;
            (_open, _dirty) = (true, true);
            _opened++;
            if (!_plain && !IsInside) Write(() => _output.WriteCodes("\x1b[?1049h\x1b[?25l"));
        }
    }

    private void Close()
    {
        lock (_gate)
        {
            if (!_open) return;
            _open = false;
            if (_typing && IsInside) _output.WriteCodes(Caret.Hide);
            _typing = false;
            if (!_plain) Write(() => _output.WriteCodes(IsInside ? "\x1b[0m\x1b[2J\x1b[H" : "\x1b[0m\x1b[?1049l\x1b[?25h"));
        }
    }

    private void Leave(object? sender, EventArgs e) => Close();

    private void Interrupted(object? sender, ConsoleCancelEventArgs e)
    {
        if (++_interrupts < 2) return; // the session has cancelled the token
        Close();
        e.Cancel = false; // the work does not listen: the second Ctrl+C ends the program
    }

    private void Watch(PosixSignal signal, Action action) => _signals.Add(PosixSignalRegistration.Create(signal, _ => action()));

    /// <summary>Gives the window back.</summary>
    public void Dispose()
    {
        Close();
        _outer?._covered = false;
        Console.CancelKeyPress -= Interrupted;
        EndToasts();
        if (_session is null) return;
        AppDomain.CurrentDomain.ProcessExit -= Leave;
        AppDomain.CurrentDomain.UnhandledException -= Leave;
        foreach (PosixSignalRegistration signal in _signals) signal.Dispose();
        _signals.Clear();
        _session.Dispose();
    }

    /// <summary>A pipe or a file gets the last picture as normal output.</summary>
    internal void PrintLast()
    {
        if (_draw is null) return;
        if (_plain) Speak();
        else if (!_interactive) UI.Print(_draw());
    }

    /// <summary>Rows for the whole window.</summary>
    private sealed class Picture(Func<int, List<Row>> rows) : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth) => TextLayout.SizeOf(rows(int.MaxValue));

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height) =>
            TextLayout.Draw(buffer, x, y, rows(height), height);

        internal override List<Row> Fill(int width, int height) => rows(height);
    }

    /// <summary>Notes that something else was written, so the next picture is drawn completely.</summary>
    internal sealed class Output(UiOutput below, UiScreen screen) : UiOutput
    {
        public UiOutput Below => below;

        /// <summary>The window that this output belongs to.</summary>
        public UiScreen Screen => screen;

        public override TimeProvider Clock => below.Clock;

        public override bool IsInteractive => below.IsInteractive;

        internal override bool TakesCodes => below.TakesCodes;

        public override ColorMode Colors => below.Colors;

        public override (int Width, int Height) Size => below.Size;

        internal override bool HasCursor => below.HasCursor;

        internal override void WriteText(string text)
        {
            screen._dirty = true;
            screen.LeaveField();
            below.WriteText(text);
        }

        internal override void WriteBytes(ReadOnlySpan<byte> bytes)
        {
            screen._dirty = true;
            screen.LeaveField();
            below.WriteBytes(bytes);
        }
    }
}
