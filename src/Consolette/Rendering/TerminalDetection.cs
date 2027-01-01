using System.Runtime.InteropServices;

namespace Consolette.Rendering;

/// <summary>
/// Detects what the current terminal supports: color mode, interactivity and size.
/// Detection follows the environment, see <see cref="DetectColorMode"/>, and whether output is redirected. The size
/// falls back to 80x24 when it cannot be read (including the common 0x0 case in non-tty contexts).
/// </summary>
public static partial class TerminalDetection
{
    /// <summary>
    /// Detects the color mode from the environment. <c>NO_COLOR</c> wins over everything, then come <c>FORCE_COLOR</c>
    /// and <c>CLICOLOR_FORCE</c>. A pipe and a file get no colors.
    /// </summary>
    public static ColorMode DetectColorMode(bool outputIsInteractive) =>
        outputIsInteractive && RemoteTerminal.Now is { } remote ? remote.Colors : ColorsOf(outputIsInteractive, WindowsBuild);

    /// <summary>
    /// Whether pictures may move in the terminal. A build server often gives the program a terminal too, but its log
    /// keeps every picture, so it gets short lines like a pipe.
    /// </summary>
    internal static bool CanMove => Moves && !UI.Plain;

    private static readonly bool Moves = Env("TERM") != "dumb" && BuildServer() is null;

    /// <summary>
    /// Whether this terminal shows a progress in its tab or in the taskbar. Others are not asked, because some of them
    /// show the same code as a message on the desktop.
    /// </summary>
    internal static bool HasTabProgress()
    {
        if (Env("WT_SESSION") is not null || Env("ConEmuANSI") == "ON") return true;
        return ProgramName switch
        {
            "ghostty" or "WezTerm" or "vscode" => true,
            "iTerm.app" => System.Version.TryParse(ProgramVersion?.Split('b', 'd', '-')[0], out Version? version)
                           && version >= new Version(3, 6, 6),
            _ => false,
        };
    }

    /// <summary>
    /// Whether standard output is an interactive terminal (not redirected to a file or pipe).
    /// </summary>
    public static bool IsOutputInteractive() => RemoteTerminal.Now is not null || !Console.IsOutputRedirected;

    /// <summary>
    /// Whether standard input is an interactive terminal that can deliver key presses, and somebody sits there. In a test of a command line nobody does.
    /// </summary>
    public static bool IsInputInteractive() => (RemoteTerminal.Now is not null || !Console.IsInputRedirected) && !UI.IsTestWithoutKeys;

    /// <summary>
    /// Returns the terminal size in columns and rows, or 80x24 when it cannot be determined.
    /// Never returns 0 for either dimension.
    /// </summary>
    public static (int Width, int Height) GetSize()
    {
        if (RemoteTerminal.Now is { } remote) return remote.Size;
        (int width, int height) = FindSize();
        // A pipe belongs to no window, so there it counts what somebody asks for. "less" and "grep" have no use for the 80 columns either.
        if ((width <= 0 || Console.IsOutputRedirected) && int.TryParse(Environment.GetEnvironmentVariable("COLUMNS"), out int columns) && columns > 0) width = columns;
        return (width > 0 ? width : 80, height > 0 ? height : 24);
    }

    private static (int Width, int Height) FindSize()
    {
        // When the output is a pipe, the console only knows what is usual for this terminal: 80 columns. The error stream knows the real size.
        (int width, int height) = Console.IsOutputRedirected && !OperatingSystem.IsWindows() ? TryIoctlSize() : (0, 0);
        if (width > 0 && height > 0) return (width, height);
        try
        {
            width = Console.WindowWidth;
            height = Console.WindowHeight;
        }
        catch (IOException)
        {
            // Thrown when output is redirected.
        }
        catch (ArgumentOutOfRangeException)
        {
        }

        if ((width <= 0 || height <= 0) && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            (width, height) = TryIoctlSize();
        }

        return (width, height);
    }

    private static (int Width, int Height) TryIoctlSize()
    {
        try
        {
            if (!NativeTerminal.TryGetWindowSize(out int cols, out int rows)) return (0, 0);
            return (cols, rows);
        }
        catch (Exception e) when (e is PlatformNotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            return (0, 0);
        }
    }
}

internal static unsafe partial class NativeTerminal
{
    public static bool TryGetWindowSize(out int cols, out int rows)
    {
        cols = 0;
        rows = 0;
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS() && !OperatingSystem.IsFreeBSD()) return false;

        // Output, error and input: one of them is usually the terminal, also when another one is a pipe.
        for (int fd = 1; fd <= 3; fd++)
        {
            if (TIOCGWINSZCall(fd % 3, out cols, out rows)) return true;
        }

        return false;
    }

    // The number is another one on every system.
    private static nuint TIOCGWINSZ => OperatingSystem.IsLinux() ? 0x5413u : 0x40087468u;

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int fd, nuint request, WinSize* winSize);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int fd, nuint request, nint a, nint b, nint c, nint d, nint e, nint f, WinSize* winSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct WinSize
    {
        public ushort ws_row;
        public ushort ws_col;
        public ushort ws_xpixel;
        public ushort ws_ypixel;
    }

    private static unsafe bool TIOCGWINSZCall(int fd, out int cols, out int rows)
    {
        WinSize ws = default;
        // ioctl takes "...", and Macs with Apple chips look for such arguments behind the first eight ones.
        bool behind = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        if ((behind ? ioctl(fd, TIOCGWINSZ, 0, 0, 0, 0, 0, 0, &ws) : ioctl(fd, TIOCGWINSZ, &ws)) != 0) { cols = 0; rows = 0; return false; }
        if (ws.ws_col == 0 || ws.ws_row == 0) { cols = 0; rows = 0; return false; }
        cols = ws.ws_col;
        rows = ws.ws_row;
        return true;
    }
}
