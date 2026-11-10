using System.Runtime.InteropServices;
using System.Text;
using Consolette.Style;

namespace Consolette.Rendering;

/// <summary>
/// Owns the terminal's transient state while a console application runs: the
/// cursor's visibility, the active SGR style and the input mode (raw/no-echo).
/// <see cref="Begin"/> saves the current state and returns a scope; disposing the
/// scope restores everything — after normal exit, after an unhandled exception
/// (the runtime runs <c>finally</c>/dispose on the way out) and after Ctrl+C
/// (which <see cref="Console.CancelKeyPress"/> turns into a cancellation).
/// </summary>
public static partial class TerminalSession
{
    private static Scope? _active;
    private static readonly Lock Gate = new();

    /// <summary>
    /// Takes ownership of the terminal state. Only one scope can be active at a
    /// time; a second <see cref="Begin"/> call throws.
    /// </summary>
    public static Scope Begin()
    {
        lock (Gate)
        {
            if (_active is not null)
            {
                throw new InvalidOperationException("A terminal session is already active.");
            }

            _active = new Scope();
            return _active;
        }
    }

    /// <summary>Whether a session is currently active (useful for tests).</summary>
    public static bool IsActive
    {
        get { lock (Gate) return _active is not null; }
    }

    internal static void Restore(Scope scope)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_active, scope))
            {
                _active = null;
            }
        }
    }

    /// <summary>
    /// An active terminal session. Dispose it (typically with <c>using</c>) to
    /// restore the cursor, colors and input mode.
    /// </summary>
    public sealed class Scope : IDisposable
    {
        private readonly bool _cursorVisible;
        private readonly int _savedLflag;
        private readonly uint _savedWindowsMode;
        private readonly bool _savedWasInteractive;
        private readonly CancellationTokenSource _ctrlC = new();
        private bool _disposed;
        private bool _cancelled;
        private ConsoleCancelEventHandler? _handler;

        internal Scope()
        {
            // Capture state we can read without exceptions. Console.CursorVisible
            // throws when output is redirected; treat that as "unknown, leave alone".
            _cursorVisible = SafeGetCursorVisible();

            _savedWasInteractive = TerminalDetection.IsInputInteractive();

            if (OperatingSystem.IsWindows())
            {
                _savedWindowsMode = NativeWindows.TryGetConsoleMode(out int mode) ? (uint)mode : 0;
            }
            else
            {
                _savedLflag = NativePosix.GetLflag();
            }

            ApplyInputMode();
            ApplyCursor();
            ApplyColorReset();

            // Ctrl+C: swallow the default "process dies" behavior, mark the scope
            // cancelled and let the application observe it through its token.
            _handler = (_, e) =>
            {
                e.Cancel = true;
                _cancelled = true;
                _ctrlC.Cancel();
            };

            Console.CancelKeyPress += _handler;
        }

        /// <summary>
        /// A token that is cancelled when the user presses Ctrl+C. Combine it
        /// with your own cancellation sources if you need both.
        /// </summary>
        public CancellationToken CtrlC => _ctrlC.Token;

        /// <summary>Whether Ctrl+C has been pressed while this scope was active.</summary>
        public bool IsCtrlCPressed => _cancelled;

        /// <summary>Writes an SGR sequence directly to the terminal.</summary>
        public void WriteStyle(UiStyle style, ColorMode mode)
        {
            if (!TerminalDetection.IsOutputInteractive()) return;
            StyleSequence seq = StyleSequence.For(style, mode);
            using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
            output.Write(seq.Utf8);
            output.Flush();
        }

        private void ApplyCursor()
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    Console.CursorVisible = false;
                }
                catch (IOException)
                {
                    // Output redirected: nothing to do.
                }
            }
            else
            {
                // POSIX: write the escape code directly.
                WriteEscape("\x1b[?25l");
            }
        }

        private void ApplyColorReset()
        {
            try
            {
                Console.ResetColor();
            }
            catch (IOException)
            {
            }
        }

        private static bool SafeGetCursorVisible()
        {
            if (!OperatingSystem.IsWindows()) return true; // unknown on POSIX; assume visible
            try
            {
                return Console.CursorVisible;
            }
            catch (IOException)
            {
                return true;
            }
        }

        private static void WriteEscape(string sequence)
        {
            try
            {
                using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
                output.Write(Encoding.UTF8.GetBytes(sequence));
                output.Flush();
            }
            catch (IOException)
            {
            }
        }

        private void ApplyInputMode()
        {
            if (!_savedWasInteractive) return;

            if (OperatingSystem.IsWindows())
            {
                NativeWindows.SetConsoleMode(NativeWindows.STD_INPUT_HANDLE,
                    NativeWindows.ENABLE_WINDOW_INPUT | NativeWindows.ENABLE_MOUSE_INPUT |
                    NativeWindows.ENABLE_PROCESSED_INPUT);
            }
            else
            {
                NativePosix.MakeRaw();
            }
        }

        private void RestoreInputMode()
        {
            if (!_savedWasInteractive) return;

            if (OperatingSystem.IsWindows())
            {
                NativeWindows.SetConsoleMode(NativeWindows.STD_INPUT_HANDLE, _savedWindowsMode);
            }
            else
            {
                NativePosix.RestoreLflag(_savedLflag);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_handler is not null)
            {
                Console.CancelKeyPress -= _handler;
            }

            RestoreInputMode();
            RestoreColors();
            RestoreCursor();
            _ctrlC.Dispose();
            Restore(this);
        }

        private void RestoreColors()
        {
            try
            {
                Console.ResetColor();
            }
            catch (IOException)
            {
            }
        }

        private void RestoreCursor()
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    Console.CursorVisible = _cursorVisible;
                }
                catch (IOException)
                {
                }
            }
            else
            {
                // POSIX: restore cursor visibility via escape code.
                WriteEscape(_cursorVisible ? "\x1b[?25h" : "\x1b[?25l");
            }
        }
    }

    private static partial class NativeWindows
    {
        public const int STD_INPUT_HANDLE = -10;
        public const uint ENABLE_PROCESSED_INPUT = 0x0001;
        public const uint ENABLE_WINDOW_INPUT = 0x0008;
        public const uint ENABLE_MOUSE_INPUT = 0x0010;

        [LibraryImport("kernel32.dll", SetLastError = true)]
        private static partial IntPtr GetStdHandle(int nConsoleHandle);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

        public static bool TryGetConsoleMode(out int mode)
        {
            mode = 0;
            IntPtr handle = GetStdHandle(STD_INPUT_HANDLE);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return false;
            if (!GetConsoleMode(handle, out uint m)) return false;
            mode = (int)m;
            return true;
        }

        public static void SetConsoleMode(int handle, uint mode)
        {
            IntPtr h = GetStdHandle(handle);
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return;
            SetConsoleMode(h, mode);
        }
    }

    private static partial class NativePosix
    {
        // c_lflag bits we clear for raw mode.
        private const int ECHO = 0x8;
        private const int ICANON = 0x2;
        private const int ISIG = 0x1;
        private const int IEXTEN = 0x40;
        private const int NOFLUSH = 0x10;

        // c_iflag bits we clear.
        private const int ICRNL = 0x100;
        private const int IGNCR = 0x40;
        private const int INLCR = 0x80;

        // c_oflag bits we clear.
        private const int OPOST = 0x1;

        // struct termios layout differs between platforms:
        //   - macOS: tcflag_t is 8 bytes (unsigned long); the four flag fields
        //     occupy offsets 0/8/16/24; the struct is 72 bytes.
        //   - Linux: tcflag_t is 4 bytes (unsigned int); the four flag fields
        //     occupy offsets 0/4/8/12; the struct is 60 bytes.
        // We therefore never use a typed struct for termios — we pass a byte
        // buffer and touch only the flag fields at platform-correct offsets.
        // (A `fixed byte` buffer inside a LibraryImport struct also crashes the
        // runtime at process exit on macOS, so a plain byte[] is doubly safe.)
        private static readonly bool _flagsAreWide = OperatingSystem.IsMacCatalyst() || OperatingSystem.IsMacOS();
        private static readonly int _iflagOffset = 0;
        private static readonly int _oflagOffset = _flagsAreWide ? 8 : 4;
        private static readonly int _cflagOffset = _flagsAreWide ? 16 : 8;
        private static readonly int _lflagOffset = _flagsAreWide ? 24 : 12;

        [LibraryImport("libc")]
        private static partial int tcgetattr(int fd, byte[] termios);

        [LibraryImport("libc")]
        private static partial int tcsetattr(int fd, int optional_actions, byte[] termios);

        private const int STDIN_FILENO = 0;
        private const int TCSETS = 0;
        private const int BUF_SIZE = 72; // large enough for any termios

        private static byte[] GetTermios()
        {
            byte[] buf = new byte[BUF_SIZE];
            if (tcgetattr(STDIN_FILENO, buf) != 0) return [];
            return buf;
        }

        private static ulong ReadFlag(byte[] buf, int offset)
        {
            if (_flagsAreWide)
            {
                return BitConverter.ToUInt64(buf, offset);
            }

            return BitConverter.ToUInt32(buf, offset);
        }

        private static void WriteFlag(byte[] buf, int offset, ulong value)
        {
            if (_flagsAreWide)
            {
                BitConverter.TryWriteBytes(buf.AsSpan(offset, 8), value);
            }
            else
            {
                BitConverter.TryWriteBytes(buf.AsSpan(offset, 4), (uint)value);
            }
        }

        /// <summary>Returns the current c_lflag, or -1 when it cannot be read.</summary>
        public static int GetLflag()
        {
            byte[] buf = GetTermios();
            if (buf.Length == 0) return -1;
            return (int)ReadFlag(buf, _lflagOffset);
        }

        public static void MakeRaw()
        {
            byte[] buf = GetTermios();
            if (buf.Length == 0) return;

            ulong iflag = ReadFlag(buf, _iflagOffset);
            ulong oflag = ReadFlag(buf, _oflagOffset);
            ulong lflag = ReadFlag(buf, _lflagOffset);

            iflag &= ~(ulong)(ICRNL | IGNCR | INLCR);
            oflag &= ~(ulong)OPOST;
            lflag &= ~(ulong)(ECHO | ICANON | IEXTEN | NOFLUSH);
            // Keep ISIG so Ctrl+C still generates SIGINT (we handle it via CancelKeyPress).

            WriteFlag(buf, _iflagOffset, iflag);
            WriteFlag(buf, _oflagOffset, oflag);
            WriteFlag(buf, _lflagOffset, lflag);

            tcsetattr(STDIN_FILENO, TCSETS, buf);
        }

        public static void RestoreLflag(int savedLflag)
        {
            byte[] buf = GetTermios();
            if (buf.Length == 0) return;

            WriteFlag(buf, _lflagOffset, (ulong)(uint)savedLflag);
            tcsetattr(STDIN_FILENO, TCSETS, buf);
        }
    }
}