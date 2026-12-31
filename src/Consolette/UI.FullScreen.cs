using System.Runtime.CompilerServices;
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
    /// In a pipe or a file there is no window: the first picture before a key is written once. A very simple terminal without codes gets the
    /// pictures as normal text. What other threads print meanwhile comes after the window, and what they ask lies on it.
    /// </summary>
    public static bool FullScreen(Action<UiScreen> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        _ = Theme; // it asks the terminal for its background, and later the keys belong to the screen
        using KeyTurn? turn = Output.IsInteractive ? KeyTurn.Take(UiScreen.KeysOf(Output), isWindow: true, string.Empty, CancellationToken.None) : null;
        UiOutput? before = Redirected.Value;
        using var screen = new UiScreen(GuideOutput.Without(Output), turn: turn); // the line of a guide ends where a whole window begins
        screen.Watch(draws: false);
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
            turn?.End();
            screen.Dispose();
            throw;
        }
        finally
        {
            Redirected.Value = before;
        }

        turn?.End(); // somebody may have asked something on this window
        return Finish(screen);
    }

    private static bool Finish(UiScreen screen)
    {
        bool stopped = screen.IsCtrlC;
        screen.Dispose();
        screen.PrintLast();
        return !stopped;
    }

    /// <summary>
    /// Shows a picture in the whole window and draws it again after every key, after a new size of the window and, with
    /// <paramref name="every"/>, again and again. <paramref name="key"/> gets the keys and returns false to end; without it q, Esc and
    /// Ctrl+C end. <c>UI.FullScreen(() => Dashboard(), every: TimeSpan.FromSeconds(1))</c> Lists, fields, tables and all other parts in the
    /// picture that can use a key (<see cref="IKeyTaker"/>) get it first, and Tab goes from one to the next. <paramref name="draw"/> is called for
    /// every picture, also after every key. What it changes itself comes with the next picture and does not ask for one.
    /// </summary>
    [OverloadResolutionPriority(1)] // a function that only throws fits to the keys with names too
    public static bool FullScreen(Func<UiComponent> draw, Func<ConsoleKeyInfo, bool>? key = null, TimeSpan? every = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        return FullScreen(screen => screen.Run(draw, key, every));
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
    private readonly KeyTurn? _turn;
    private readonly LiveStage? _stage; // what moves below the window. Only the lowest one knows it
    private readonly ShellStop? _stop;
    private readonly StreamKeys? _connection;
    private readonly CancellationTokenSource? _hungUp;
    private volatile UiScreen? _inner; // the one that lies on this one
    private volatile bool _isGone;
    private bool _open, _typing, _dirty = true; // typing: the cursor stands in a field of the picture
    private volatile bool _stale; // somebody wants a new picture
    private int _interrupts, _opened, _seen;

    internal UiScreen(UiOutput output, IInputReader? reader = null, KeyTurn? turn = null)
    {
        output = Front(output); // another thread may have opened a window before
        (_output, _reader, _turn, Writer) = (output, reader, turn, new Output(output, this));
        _interactive = output.IsInteractive;
        _plain = _interactive && (UI.Plain || !output.TakesCodes);
        if (!_interactive) return;

        _outer = (output as Output)?.Screen;
        bool memory = output is MemoryOutput or MemoryScreen or RemoteTerminal; // it has nothing to do with the terminal of the program
        _hidesKeys = !memory;
        IsInside = _outer is not null || (!memory && TerminalSession.IsActive);
        if (IsInside)
        {
            Stopped = _outer?.Stopped ?? default;
            if (_outer is null) Console.CancelKeyPress += Interrupted;
            else _outer._inner = this;
        }
        else if (!memory)
        {
            _session = TerminalSession.Begin();
            Stopped = _session.CtrlC;
            if (!_plain) _console = new CaughtConsole(this);
            Console.CancelKeyPress += Interrupted;
            AppDomain.CurrentDomain.ProcessExit += Leave; // Environment.Exit
            AppDomain.CurrentDomain.UnhandledException += Leave; // in another thread
            Watch(PosixSignal.SIGTERM, GiveBack); // "kill"
            if (!OperatingSystem.IsWindows())
            {
                Watch(PosixSignal.SIGQUIT, GiveBack);
                Watch(PosixSignal.SIGHUP, GiveBack);
                _stop = new ShellStop(CloseAll, OpenAll); // Ctrl+Z shows the shell again, and "fg" comes back
            }
        }
        else if (RemoteTerminal.Of(output) is { } remote)
        {
            _hungUp = new CancellationTokenSource();
            Stopped = _hungUp.Token;
            _connection = remote.Keys;
            _connection.Listen(HangUp);
        }

        if (_outer is null && !_plain) _stage = _output.Stage;
        _stage?.Cover(this);

        Open();
    }

    /// <summary>The columns of the window.</summary>
    public int Width => _output.Width;

    /// <summary>The rows of the window.</summary>
    public int Height => Math.Max(1, _output.Size.Height);

    /// <summary>Is cancelled when the user presses Ctrl+C, and when the connection of a <see cref="UiOutput.Terminal"/> ends. Give it to long work.</summary>
    public CancellationToken Stopped { get; }

    /// <summary>The output for everything that is written while the window is used.</summary>
    internal Output Writer { get; }

    internal bool IsCtrlC => _interrupts > 0 || Stopped.IsCancellationRequested || _outer?.IsCtrlC == true;

    /// <summary>True when somebody else has opened the window before and closes it later.</summary>
    internal bool IsInside { get; }

    /// <summary>
    /// True when the picture has to be drawn again now. Nobody sees more than one picture in 16 ms, however often somebody asks for one. A test
    /// does not wait.
    /// </summary>
    internal bool IsOutdated => IsUnknown || ((_stale || HasChanged) && (_output is MemoryOutput || Environment.TickCount64 - _drawnAt >= Beat));

    /// <summary>True after another size and after something else was written over the picture. Then all of it is drawn, not only what is different.</summary>
    private bool IsUnknown =>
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
        if (IsInPaste) _stale = true;
        else if (_interactive && (!_plain || _spoken is null || _pressed)) Draw();
    }

    /// <summary>Shows the rows that the function returns for a height.</summary>
    internal void Show(Func<int, List<Row>> rows)
    {
        var picture = new Picture(rows);
        Show(() => picture);
    }

    /// <summary>
    /// Waits for a key. Meanwhile the picture follows the size of the window. After Ctrl+C it does not return, <see cref="UI.FullScreen(Action{UiScreen})"/> ends.
    /// The letters of a pasted text have no name (<see cref="ConsoleKey.None"/>), so nobody takes them for keys, and <see cref="Use"/> gives them to a field.
    /// </summary>
    public ConsoleKeyInfo ReadKey() => Next(null)!.Value;

    /// <summary>Waits for a key, but not longer than this. Returns null when no key was pressed.</summary>
    public ConsoleKeyInfo? ReadKey(TimeSpan timeout) => Next(timeout);

    private ConsoleKeyInfo? Next(TimeSpan? timeout, CancellationToken cancellationToken = default)
    {
        if (ReaderFor(timeout) is IKeySource console) return WaitFor(console, timeout) ? Taken() : null;
        _turn?.WaitForOthers();
        long began = _output.Clock.GetTimestamp();
        do
        {
            DrawOld();
            if (_reader is UiKeys keys && !WaitsFor(keys, timeout, began, cancellationToken)) return null;
        }
        while (!TakesNext());
        return Taken();
    }

    private IInputReader ReaderFor(TimeSpan? timeout)
    {
        if (!_interactive) End(); // nobody can press a key: the picture is done
        _reader ??= UI.TestKeys ?? (IInputReader?)RemoteTerminal.Of(_output)?.Keys ?? Keyboard();
        if (_reader is IKeySource keys) _pastes ??= ReadPastes(keys);
        if (_plain && timeout is null && _draw is not null && !IsInPaste) Draw(); // nothing changes any more until a key comes
        return (IInputReader?)_pastes ?? _reader;
    }

    /// <summary>Takes the key that is there, when nobody else has the keys now.</summary>
    private bool TakeFrom(IKeySource keys)
    {
        KeyTurn? turn = Lowest._lent is { IsHere: true } lent ? lent : _turn; // "press a key" after another program
        if (turn is { HasKeys: false } || !Waits(keys)) return false;
        if (_draw is not null && !_plain && (_stale || IsUnknown) && !IsInPaste) Draw(); // the user has to see what the key does
        return turn is null ? Look() : turn.Read(Look);

        bool Look()
        {
            do
            {
                if (!keys.PeekKey()) return false; // a question came in between and got it
                Take();
            }
            while (IsNoKey);
            return true;
        }
    }

    private void Take()
    {
        _pressed = Read(out _key);
        _isClicked = _pressed && MouseReport.Of(_key) is { } report && KeyAt(report) is { };
        if (_isClicked) _key = KeyAt(MouseReport.Of(_key)!.Value)!.Value; // a click on the name of a key presses it
    }

    private ConsoleKeyInfo Taken()
    {
        if (_pressed)
        {
            _output.Teller?.IsHere();
            DropHint();
        }

        if (_pressed && MouseReport.Of(_key) is null) Typed();
        if (_pressed && PromptLoop.IsCtrlC(_key) && (_isClicked || CopyKey.Ends(_reader)))
        {
            if (Copies()) return default;
            Interrupt();
            End();
        }

        if (_pressed) return Clicked(_key);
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
        if (_output is MemoryOutput memory) PassIn(memory, time);
        else WaitFor(null, time);
    }

    private bool WaitFor(IKeySource? keys, TimeSpan? timeout)
    {
        var wait = new Waiting(timeout);
        Interlocked.Increment(ref _waits);
        if (keys is not null) Interlocked.Increment(ref _reads);
        try
        {
            while (true)
            {
                if (Looks(keys, wait)) return true;
                if (wait.Rest is not (> 0 and var rest)) return false;
                if (keys is null) Thread.Sleep(rest);
                else keys.Wait(rest);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _waits);
            if (keys is not null) Interlocked.Decrement(ref _reads);
            CopyKey.Release(this);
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
    private bool _pressed, _isClicked;
    private ConsoleKeyInfo _key;

    private void Speak()
    {
        UiComponent picture = _draw!();
        string text = WithParts(() => picture.TextOf(Width));
        _pressed = false;
        if (text == _spoken) return;
        if (_spoken is not null) _output.WriteLine();
        _spoken = text;
        _speaks = this;
        try
        {
            _output.Print(picture);
        }
        finally
        {
            _speaks = null;
        }
    }

    private void DrawNow()
    {
        if (_plain)
        {
            if (Lowest._lent is null) Speak(); // else the next look for a key does it
            return;
        }

        var frame = ScreenBuffer.Create(Width, Height);
        int used = 0;
        _marked = false;
        if (_draw is not null) used = Math.Min(TextLayout.Draw(frame, 0, 0, WithParts(() => PlainText.Draw(_output.Colors, () => _draw().Fill(frame.Width, frame.Height))), frame.Height), frame.Height);
        LayOver(frame);
        if (_toasts is { IsEmpty: false } toasts) toasts.Draw(frame.Width, frame.Height, ThemeManager.Current);
        _clicks = HasMouse || _marked || _layers.Length > 0 ? ClickMap.Take(frame, RemoteTerminal.Of(_output) is { Info.IsPage: true } ? HasMenu : null) : null;
        SettleHint();
        Pictures?.Prepare(frame, IsUnknown || IsOther(frame), isLater: false);
        Write(frame, used);
    }

    private bool IsOther(ScreenBuffer frame) => _shown is not { } shown || shown.Width != frame.Width || shown.Height != frame.Height;

    /// <summary>Puts the short messages on the picture and writes what is different. Also called by their clock, so it must not ask the program.</summary>
    private void Write(ScreenBuffer page, int used)
    {
        lock (_gate)
        {
            (_page, _used) = (page, used);
            if (!_open || _inner is not null || _outer is { _open: false }) return;
            ScreenBuffer frame = WithToasts(page);
            (int Column, int Row)? cursor = _output.HasCursor ? Caret.Take(frame) : null;
            // After another size or after foreign text everything is drawn again. All of it is one write, so nothing flickers.
            bool all = IsUnknown || IsOther(frame);
            ScreenBuffer shown = all ? ScreenBuffer.Create(frame.Width, frame.Height) : _shown!;
            PictureCodes pixels = Pictures?.Take(frame, shown, all, _output.Colors) ?? new PictureCodes(frame, shown, [], []);
            _diff.Compute(pixels.Shown, pixels.Frame, _output.Colors);
            (_shown, _dirty, _seen) = (pixels.Frame, false, _outer?._opened ?? 0);
            if (_diff.Length + pixels.Before.Length + pixels.After.Length == 0 && !all) return;
            byte[] start = System.Text.Encoding.ASCII.GetBytes((_typing ? Caret.Hide : string.Empty) + (all ? "\x1b[0m\x1b[2J\x1b[H" : "\x1b[H"));
            byte[] end = System.Text.Encoding.ASCII.GetBytes(cursor is { } at ? $"\e[{at.Row + 1};{at.Column + 1}H{Caret.Show}" : Below(frame));
            _typing = cursor is not null;
            byte[] picture = [.. pixels.Before, .. start, .. _diff.Bytes, .. pixels.After, .. end];
            try
            {
                _output.WriteRaw(picture);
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
            WriteCodes(Caret.Hide + Below(_shown));
        }
    }

    // ------------------------------------------------------------------ the terminal

    /// <summary>Writes codes past the ones who have to wait for the end of the window.</summary>
    private void WriteCodes(string codes)
    {
        if (!_output.TakesCodes) return;
        try
        {
            _output.WriteRaw(System.Text.Encoding.ASCII.GetBytes(codes));
        }
        catch (IOException)
        {
            // The terminal was closed. It needs no codes any more.
        }
    }

    /// <summary>
    /// The wheel of the mouse sends the arrow keys, so everything scrolls with it and text can still be marked. The terminal remembers what
    /// it did before (s) and goes back to it (r), because in some of them the wheel always does this.
    /// </summary>
    private const string WheelOn = "\x1b[?1007s\x1b[?1007h", WheelOff = "\x1b[?1007r";

    private void Open()
    {
        // The work may load something before it looks for the first key, or never do it. Not in the lock: .NET waits here for whoever prints now.
        if (_hidesKeys && _outer is null && !_isGone) QuietKeys.Begin();
        lock (_gate)
        {
            _dirty = true;
            if (_open || _isGone) return;
            _open = true;
            _opened++;
            _toasts?.GoOn();
            KeepQuiet();
            if (_outer?.Pictures?.Leave() is { Length: > 0 } pixels) WriteCodes(pixels);
            if (!_plain && !IsInside) WriteCodes("\x1b[?1049h\x1b[?25l" + WheelOn + (_mouse ? MouseReport.On : string.Empty));
            else if (!_plain && BringsMouse) WriteCodes(MouseReport.On);
            if (!_plain && _follows) WriteCodes(MouseReport.Follow);
            if (_marks) WriteCodes(PasteReader.On);
        }
    }

    private void Close()
    {
        if (_open && _outer is null && Pictures is not null) TakeLastAnswer();
        lock (_gate)
        {
            if (!_open) return;
            _open = false;
            CopyKey.Forget(_reader, this);
            ForgetHint();
            _toasts?.Hold();
            if (_typing && IsInside) WriteCodes(Caret.Hide);
            _typing = false;
            if (Pictures?.Leave() is { Length: > 0 } pixels) WriteCodes(pixels);
            if (_marks) WriteCodes(PasteReader.Off);
            if (!_plain) WriteCodes((BringsMouse ? MouseReport.Off : _follows && !OthersFollow ? MouseReport.Unfollow : string.Empty) + (IsInside ? "\x1b[0m\x1b[2J\x1b[H" : WheelOff + "\x1b[0m\x1b[?1049l\x1b[?25h"));
            if (_hidesKeys && _outer is null) QuietKeys.End();
        }
    }

    /// <summary>The program ends. What it has printed in the meantime comes on the normal screen.</summary>
    private void GiveBack()
    {
        _console?.FlushRest();
        Close();
        _isGone = true;
        _stage?.Uncover(this);
        WriteTexts(ends: true);
    }

    private void Leave(object? sender, EventArgs e) => GiveBack();

    private void Interrupted(object? sender, ConsoleCancelEventArgs e)
    {
        if (KeyTurn.IsCtrlCForOthers || CopyKey.Takes(e))
        {
            e.Cancel = true;
            return;
        }

        if (++_interrupts < 2) return; // the session has cancelled the token
        GiveBack();
        e.Cancel = false; // the work does not listen: the second Ctrl+C ends the program
    }

    /// <summary>Ctrl+C came as a key, so the system tells nobody about it. It ends this window and the ones below it, as the signal does.</summary>
    internal void Interrupt()
    {
        _interrupts++;
        _session?.Interrupt();
        if (_hungUp is not null) HangUp();
        _outer?.Interrupt();
    }

    /// <summary>Ctrl+C at the other end of a connection, or its end. The work gets it even when it does not look for a key.</summary>
    private void HangUp() => _ = _hungUp!.CancelAsync();

    private void Watch(PosixSignal signal, Action action) => _signals.Add(PosixSignalRegistration.Create(signal, _ => action()));

    /// <summary>Gives the window back.</summary>
    public void Dispose()
    {
        _pastes?.DropRest();
        GiveBack();
        if (BringsMouse) Listen(false);
        if (_outer?._inner == this)
        {
            _outer._inner = null;
            if (!IsCtrlC) _outer.ShowAgain(); // long work can come now, and nobody wants to look at an empty window then
        }

        Console.CancelKeyPress -= Interrupted;
        _stop?.Dispose();
        _connection?.Forget(HangUp);
        if (_hungUp?.IsCancellationRequested == true) _connection!.DropCtrlC();
        EndToasts();
        EndHints();
        EndWatch();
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
        else if (!_interactive) PrintForPipe(_draw);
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
    internal sealed partial class Output(UiOutput below, UiScreen screen) : UiOutput
    {
        public UiOutput Below => below;

        /// <summary>The window that this output belongs to.</summary>
        public UiScreen Screen => screen;

        public override TimeProvider Clock => below.Clock;

        internal override string? Copied { get => below.Copied; set => below.Copied = value; }

        internal override bool CanCopy => below.CanCopy;

        internal override StateTeller? Teller => below.Teller;

        internal override WindowTitle? Title => below.Title;

        internal override void WriteUnseen(ReadOnlySpan<byte> code) => below.WriteUnseen(code);

        public override bool IsInteractive => below.IsInteractive;

        internal override bool IsConsole => below.IsConsole;

        internal override bool TakesCodes => below.TakesCodes;

        public override ColorMode Colors => below.Colors;

        public override (int Width, int Height) Size => below.Size;

        internal override bool HasCursor => below.HasCursor;

        internal override bool HasPixels => below.HasPixels;

        internal override UiOutput Here => screen.IsLentHere ? Front(this) : this;

        internal override UiOutput ForPeople => IsInteractive ? this : below.ForPeople;

        internal override bool TakesData(UiComponent component) => below.TakesData(component);

        internal override void WriteBytes(ReadOnlySpan<byte> bytes)
        {
            screen._dirty = true;
            screen.LeaveField();
            if (screen._open) below.WriteRaw(bytes);
            else below.WriteBytes(bytes);
        }
    }
}
