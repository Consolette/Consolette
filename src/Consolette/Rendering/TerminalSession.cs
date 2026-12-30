using System.Runtime.InteropServices;
using System.Text;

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
        private readonly uint _savedWindowsMode;
        private readonly bool _savedWasInteractive;
        private readonly CancellationTokenSource _ctrlC = new();
        private bool _disposed;
        private bool _cancelled;
        private readonly ConsoleCancelEventHandler? _handler;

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

            // On macOS/Linux we deliberately do NOT touch termios. .NET's
            // Console.ReadKey(intercept: true) already switches the terminal to
            // the input mode it needs and restores the exact state it found when
            // the console was first used — any termios changes we make here would
            // corrupt that saved state (the process would exit with OPOST off,
            // ICANON off and no echo, breaking the shell prompt).
            ApplyInputMode();
            ApplyCursor();
            ApplyColorReset();

            // Ctrl+C: swallow the default "process dies" behavior, mark the scope
            // cancelled and let the application observe it through its token.
            _handler = (_, e) =>
            {
                e.Cancel = true;
                if (KeyTurn.IsCtrlCForOthers || CopyKey.Takes(e)) return;
                Interrupt();
            };

            Console.CancelKeyPress += _handler;
        }

        /// <summary>
        /// A token that is cancelled when the user presses Ctrl+C. Combine it
        /// with your own cancellation sources if you need both.
        /// </summary>
        public CancellationToken CtrlC => _ctrlC.Token;

        /// <summary>Ctrl+C was pressed, as a signal or as a key.</summary>
        internal void Interrupt()
        {
            _cancelled = true;
            _ctrlC.Cancel();
        }

        /// <summary>Whether Ctrl+C has been pressed while this scope was active.</summary>
        public bool IsCtrlCPressed => _cancelled;

        /// <summary>Writes an SGR sequence directly to the terminal.</summary>
        public static void WriteStyle(UiStyle style, ColorMode mode)
        {
            UI.Output.WriteCodes(StyleSequence.For(style, mode).Sequence);
        }

        private static void ApplyCursor()
        {
            if (UI.Plain) return; // a screen reader follows the cursor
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

        private static void ApplyColorReset()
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
                UI.Output.WriteCodes(sequence);
            }
            catch (IOException)
            {
            }
        }

        private void ApplyInputMode()
        {
            // Windows: switch to processed input so Console.ReadKey works without
            // Enter. POSIX: nothing — Console.ReadKey(intercept: true) manages the
            // input mode itself and restores the original termios on exit.
            if (!_savedWasInteractive) return;

            if (OperatingSystem.IsWindows())
            {
                NativeWindows.SetConsoleMode(NativeWindows.STD_INPUT_HANDLE,
                    NativeWindows.ENABLE_WINDOW_INPUT | NativeWindows.ENABLE_PROCESSED_INPUT);
            }
        }

        private void RestoreInputMode()
        {
            if (!_savedWasInteractive) return;

            if (OperatingSystem.IsWindows())
            {
                NativeWindows.SetConsoleMode(NativeWindows.STD_INPUT_HANDLE, _savedWindowsMode);
            }
        }

        /// <summary>Another program gets the terminal as it was, until <see cref="TakeBack"/>. Meanwhile there can be another session.</summary>
        internal void Lend()
        {
            RestoreInputMode();
            Restore(this);
        }

        internal void TakeBack()
        {
            if (_disposed) return;
            lock (Gate) _active ??= this;
            ApplyInputMode();
        }

        /// <summary>Gives the terminal back as it was.</summary>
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

        private static void RestoreColors()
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
}
