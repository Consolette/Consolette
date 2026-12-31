using System.Runtime.InteropServices;
using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// The terminal itself, for a program whose input or output is a pipe: /dev/tty, on Windows CONIN$ and CONOUT$.
/// It is opened for one question and gives the terminal back as it was.
/// </summary>
internal abstract class TerminalDevice : IDisposable
{
    /// <summary>Draws on the terminal.</summary>
    public abstract UiOutput Output { get; }

    /// <summary>The keys of the terminal.</summary>
    public abstract IKeySource Keys { get; }

    /// <summary>Opens the terminal, or returns null when the program has none, for example in a scheduled job.</summary>
    public static TerminalDevice? TryOpen()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return WindowsTerminal.Open();
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD()) return UnixTerminal.Open();
            return null;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// This program and all that it starts have no terminal from now on, so none of them can ask there for a password or an answer. On Windows a
    /// program without a window has none already, see <see cref="WindowsTerminal.Open"/>.
    /// </summary>
    public static void Leave()
    {
        if (!OperatingSystem.IsWindows()) UnixTerminal.LeaveIt();
    }

    /// <summary>False for a program in the background ("tool &amp;"): the system stops it when it wants a key.</summary>
    public virtual bool IsInFront => true;

    /// <summary>Runs something that needs the terminal with the settings it had before.</summary>
    public abstract void Lend(Action work);

    public abstract void Dispose();
}

/// <summary>Draws on an opened terminal.</summary>
internal sealed class DeviceOutput(Action<ReadOnlySpan<byte>> write, Func<(int Width, int Height)> size) : UiOutput
{
    public override bool IsInteractive => true;

    public override ColorMode Colors => TerminalDetection.DetectColorMode(true);

    public override (int Width, int Height) Size => size();

    internal override string? Copied { get => CopiedHere; set => CopiedHere = value; }

    internal override bool CanCopy => TerminalDetection.CanCopy();

    internal override StateTeller? Teller => StateTeller.OfConsole;

    internal override void WriteText(string text) => write(Encoding.UTF8.GetBytes(text));

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => write(bytes);
}

/// <summary>/dev/tty on macOS, Linux and FreeBSD.</summary>
internal sealed unsafe partial class UnixTerminal : TerminalDevice, IKeySource
{
    private const int ReadWrite = 2, Now = 0, Again = 11, AgainOnMac = 35, Interrupted = 4;

    private readonly int _in, _out;
    private readonly byte[] _before = new byte[256]; // larger than struct termios on every system
    private readonly KeyDecoder _keys = new() { TakesAnswers = true };
    private readonly byte[] _buffer = new byte[1024];
    private readonly LastMoment _end;
    private readonly ShellStop _stop;
    private bool _raw, _closed, _gone, _wasRaw;

    private UnixTerminal(int input, int output)
    {
        (_in, _out) = (input, output);
        Output = new DeviceOutput(Write, Size);
        _end = new LastMoment(Restore);
        _stop = new ShellStop(() =>
        {
            _wasRaw = _raw;
            Restore();
        }, () =>
        {
            if (_wasRaw) MakeRaw();
        });
    }

    public override UiOutput Output { get; }

    // The keys arrive one by one and without an echo as soon as somebody wants to read them. When only the drawing
    // needs the terminal, its input belongs to the console of .NET.
    public override IKeySource Keys
    {
        get
        {
            MakeRaw();
            return this;
        }
    }

    public override bool IsInFront => tcgetpgrp(_in) == getpgrp();

    public static UnixTerminal? Open()
    {
        int nonBlocking = OperatingSystem.IsLinux() ? 0x800 : 0x4;
        int input = open("/dev/tty", ReadWrite | nonBlocking);
        if (input < 0) return null;
        int output = open("/dev/tty", ReadWrite);
        if (output >= 0) return new UnixTerminal(input, output);
        _ = close(input);
        return null;
    }

    /// <summary>
    /// Begins a session of its own, which has no terminal. The system does not allow that to the first program of a group, so that one gives the
    /// terminal back.
    /// </summary>
    public static void LeaveIt()
    {
        if (setsid() >= 0 || getsid(0) == Environment.ProcessId) return; // the first program of a session stops all others when it gives it back
        int terminal = open("/dev/tty", ReadWrite);
        if (terminal < 0) return;
        _ = ioctl(terminal, OperatingSystem.IsLinux() ? (nuint)0x5422 : 0x20007471); // TIOCNOTTY
        _ = close(terminal);
    }

    /// <summary>
    /// Switches the terminal to single keys. libc knows the layout of its own struct, so only one field is touched
    /// here: the output flags stay as they were, or every new line would start in the middle of the window.
    /// </summary>
    private void MakeRaw()
    {
        if (_raw) return;
        lock (QuietKeys.Gate) // what was before is with the echo, also when something moves
            fixed (byte* before = _before)
            {
                QuietKeys.End();
                if (tcgetattr(_in, before) != 0) return;
                byte[] raw = (byte[])_before.Clone();
                fixed (byte* changed = raw)
                {
                    cfmakeraw(changed);
                    bool wide = OperatingSystem.IsMacOS();
                    _before.AsSpan(wide ? 8 : 4, wide ? 8 : 4).CopyTo(raw.AsSpan(wide ? 8 : 4));
                    _raw = tcsetattr(_in, Now, changed) == 0;
                }
            }
    }

    public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early) => TypedAhead.PutBack(early);

    public bool PeekKey()
    {
        _keys.TellsMouse = TypedAhead.TellsMouse;
        if (_keys.HasKey || TypedAhead.Any) return true;
        int count;
        fixed (byte* buffer = _buffer) count = (int)read(_in, buffer, (nuint)_buffer.Length);
        if (count > 0) _keys.Add(_buffer.AsSpan(0, count));
        else _keys.Pause();
        if (_keys.NextIsCtrl(ConsoleKey.Z))
        {
            _ = _keys.Next();
            ShellStop.StopAll(); // here the terminal makes no signal of it
        }

        // No key yet is an error that says "again". The end of the file or another error: the terminal was closed.
        _gone = count == 0 || (count < 0 && Marshal.GetLastPInvokeError() is not (Again or AgainOnMac or Interrupted));
        return _keys.HasKey || _gone;
    }

    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        while (!PeekKey())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                key = default;
                return false;
            }

            Thread.Sleep(16);
        }

        if (TypedAhead.TryTake(out key)) return true;
        key = _keys.HasKey ? _keys.Next() : default;
        return key != default || !_gone;
    }

    private void Write(ReadOnlySpan<byte> bytes)
    {
        fixed (byte* start = bytes)
        {
            int done = 0;
            while (done < bytes.Length)
            {
                nint count = write(_out, start + done, (nuint)(bytes.Length - done));
                if (count > 0)
                {
                    done += (int)count;
                    continue;
                }

                if (Marshal.GetLastPInvokeError() is not (Again or AgainOnMac or Interrupted)) return; // the window is closed
                Thread.Sleep(1);
            }
        }
    }

    private (int Width, int Height) Size() =>
        NativeTerminal.TryGetWindowSize(_out, out int columns, out int rows) ? (columns, rows) : TerminalDetection.GetSize();

    public override void Lend(Action work)
    {
        bool raw = _raw;
        Restore();
        try
        {
            work();
        }
        finally
        {
            if (raw) MakeRaw();
        }
    }

    private void Restore()
    {
        if (!_raw) return;
        _raw = false;
        byte* now = stackalloc byte[256];
        fixed (byte* before = _before)
        {
            // .NET has given the terminal to a program that was started in the meantime and wants whole lines. It would wait for one for ever.
            if (!GivesLines(before) && tcgetattr(_in, now) == 0 && GivesLines(now)) return;
            _ = tcsetattr(_in, Now, before);
        }
    }

    /// <summary>
    /// True while a thread of the program waits for a key or a line of .NET. Only then the terminal gives single keys, or when the program was started by one
    /// that uses them, for example by the editor of a shell. So .NET is asked only in these cases, because that takes some time.
    /// </summary>
    private bool IsRead()
    {
        byte* now = stackalloc byte[256];
        return tcgetattr(_in, now) == 0 && !GivesLines(now) && QuietKeys.SomebodyReads();
    }

    /// <summary>True when the terminal waits for Enter before it gives something to a program.</summary>
    private static bool GivesLines(byte* settings) =>
        (*(uint*)(settings + (OperatingSystem.IsMacOS() ? 24 : 12)) & (OperatingSystem.IsLinux() ? 0x2u : 0x100u)) != 0; // ICANON of c_lflag

    public override void Dispose()
    {
        if (_closed) return;
        _closed = true;
        _end.Dispose();
        _stop.Dispose();
        Restore();
        if (_keys.TakeRest() is { Count: > 0 } rest) TypedAhead.PutBack(rest); // for the next question
        _ = close(_in);
        _ = close(_out);
    }

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int open(string path, int flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int close(int file);

    [LibraryImport("libc", SetLastError = true)]
    private static partial nint read(int file, byte* buffer, nuint count);

    [LibraryImport("libc", SetLastError = true)]
    private static partial nint write(int file, byte* buffer, nuint count);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int tcgetattr(int file, byte* settings);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int tcsetattr(int file, int when, byte* settings);

    [LibraryImport("libc")]
    private static partial void cfmakeraw(byte* settings);

    [LibraryImport("libc")]
    private static partial int setsid();

    [LibraryImport("libc")]
    private static partial int getsid(int process);

    [LibraryImport("libc")]
    private static partial int ioctl(int file, nuint request);
}

internal static unsafe partial class NativeTerminal
{
    /// <summary>The window size of an opened terminal.</summary>
    public static bool TryGetWindowSize(int file, out int columns, out int rows) => TIOCGWINSZCall(file, out columns, out rows);
}

/// <summary>CONIN$ and CONOUT$ on Windows.</summary>
internal sealed unsafe partial class WindowsTerminal : TerminalDevice, IKeySource
{
    private const uint Read = 0x80000000, Write = 0x40000000, ShareAll = 3, OpenExisting = 3;
    private const uint ControlCodes = 0x0004, WindowInput = 0x0008;

    private readonly nint _in, _out;
    private readonly uint _inMode, _outMode;
    private readonly WindowsKeys _keys;
    private bool _closed;

    private WindowsTerminal(nint input, nint output)
    {
        (_in, _out) = (input, output);
        _keys = new WindowsKeys(input, output);
        _ = GetConsoleMode(_in, out _inMode);
        _ = GetConsoleMode(_out, out _outMode);
        _ = SetConsoleMode(_out, _outMode | ControlCodes);
        _ = SetConsoleMode(_in, WindowInput); // single keys, no echo, Ctrl+C is a key
        Output = new DeviceOutput(WriteBytes, Size);
        AppDomain.CurrentDomain.ProcessExit += Restore;
    }

    public override UiOutput Output { get; }

    public override IKeySource Keys => this;

    public static WindowsTerminal? Open()
    {
        if (GetConsoleWindow() == 0) return null; // a program that was started without a window: nobody would see the question
        nint input = CreateFile("CONIN$", Read | Write, ShareAll, 0, OpenExisting, 0, 0);
        nint output = CreateFile("CONOUT$", Read | Write, ShareAll, 0, OpenExisting, 0, 0);
        if (input != -1 && output != -1) return new WindowsTerminal(input, output);
        if (input != -1) _ = CloseHandle(input);
        if (output != -1) _ = CloseHandle(output);
        return null;
    }

    /// <summary>
    /// Lets the normal output or the error stream understand control codes, which an old console does not do by itself.
    /// Returns what gives the old setting back, or null when the stream is no console.
    /// </summary>
    public static Action? SwitchOnCodes(bool error)
    {
        nint handle = GetStdHandle(error ? -12 : -11);
        if (GetConsoleMode(handle, out uint before) == 0) return null;
        _ = SetConsoleMode(handle, before | ControlCodes);
        return () => _ = SetConsoleMode(handle, before);
    }

    /// <summary>A text in the character set that a console of this Windows has by itself, for example 850 in the west of Europe. .NET alone does not know it.</summary>
    public static string OldLetters(ReadOnlySpan<byte> bytes)
    {
        var letters = new char[bytes.Length]; // never more letters than bytes
        fixed (byte* from = bytes)
        fixed (char* to = letters)
            return new string(letters, 0, MultiByteToWideChar(1, 0, from, bytes.Length, to, letters.Length)); // CP_OEMCP
    }

    public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early) => TypedAhead.PutBack(early);

    public bool PeekKey()
    {
        if (TypedAhead.Any) return true;
        _keys.TellsMouse = TypedAhead.TellsMouse;
        return _keys.Any();
    }

    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        while (!PeekKey())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                key = default;
                return false;
            }

            Thread.Sleep(16);
        }

        if (!TypedAhead.TryTake(out key)) key = _keys.Next();
        return true;
    }

    private void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        string text = Encoding.UTF8.GetString(bytes);
        fixed (char* start = text)
        {
            for (int done = 0; done < text.Length;)
            {
                if (WriteConsole(_out, start + done, (uint)Math.Min(8000, text.Length - done), out uint count, 0) == 0 || count == 0) return;
                done += (int)count;
            }
        }
    }

    private (int Width, int Height) Size()
    {
        WindowsKeys.ScreenInfo info;
        if (WindowsKeys.GetConsoleScreenBufferInfo(_out, &info) == 0) return (80, 24);
        return (Math.Max(1, info.Right - info.Left + 1), Math.Max(1, info.Bottom - info.Top + 1));
    }

    public override void Lend(Action work)
    {
        _ = SetConsoleMode(_in, _inMode);
        try
        {
            work();
        }
        finally
        {
            _ = SetConsoleMode(_out, _outMode | ControlCodes);
            _ = SetConsoleMode(_in, WindowInput);
        }
    }

    private void Restore(object? sender, EventArgs e) => Dispose();

    public override void Dispose()
    {
        if (_closed) return;
        _closed = true;
        AppDomain.CurrentDomain.ProcessExit -= Restore;
        _ = SetConsoleMode(_in, _inMode);
        _ = SetConsoleMode(_out, _outMode);
        _ = CloseHandle(_in);
        _ = CloseHandle(_out);
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFile(string name, uint access, uint share, nint security, uint how, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(nint handle);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetConsoleWindow();

    [LibraryImport("kernel32.dll")]
    private static partial int MultiByteToWideChar(uint characterSet, uint flags, byte* bytes, int byteCount, char* letters, int letterCount);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int number);

    [LibraryImport("kernel32.dll")]
    private static partial int GetConsoleMode(nint handle, out uint mode);

    [LibraryImport("kernel32.dll")]
    private static partial int SetConsoleMode(nint handle, uint mode);

    [LibraryImport("kernel32.dll", EntryPoint = "WriteConsoleW")]
    private static partial int WriteConsole(nint handle, char* text, uint length, out uint count, nint reserved);
}
