using System.Runtime.InteropServices;
using Consolette.Style;

namespace Consolette.Rendering;

/// <summary>
/// Detects what the current terminal supports: color mode, interactivity and size.
/// Detection follows the environment: <c>NO_COLOR</c>, <c>FORCE_COLOR</c>, <c>COLORTERM</c>,
/// <c>TERM</c> and whether output is redirected. The size falls back to 80x24 when it
/// cannot be read (including the common 0x0 case in non-tty contexts).
/// </summary>
public static class TerminalDetection
{
    /// <summary>Detects the color mode from the environment.</summary>
    public static ColorMode DetectColorMode(bool outputIsInteractive)
    {
        if (!outputIsInteractive) return ColorMode.None;
        if (Environment.GetEnvironmentVariable("NO_COLOR") is { Length: > 0 }) return ColorMode.None;

        if (Environment.GetEnvironmentVariable("FORCE_COLOR") is { Length: > 0 } fc && fc != "0")
        {
            if (int.TryParse(fc, out int forced) && forced > 0)
                return forced >= 3 ? ColorMode.TrueColor : forced == 2 ? ColorMode.Ansi256 : ColorMode.Ansi16;
            return ColorMode.TrueColor;
        }

        string? colorterm = Environment.GetEnvironmentVariable("COLORTERM");
        if (colorterm is "truecolor" or "24bit") return ColorMode.TrueColor;

        string? term = Environment.GetEnvironmentVariable("TERM");
        if (string.IsNullOrEmpty(term) || term == "dumb") return ColorMode.Ansi16;

        if (term.Contains("256color", StringComparison.Ordinal)) return ColorMode.Ansi256;
        if (term.Contains("truecolor", StringComparison.Ordinal) || term.Contains("direct", StringComparison.Ordinal))
            return ColorMode.TrueColor;

        return ColorMode.Ansi16;
    }

    /// <summary>
    /// Whether standard output is an interactive terminal (not redirected to a file or pipe).
    /// </summary>
    public static bool IsOutputInteractive() => !Console.IsOutputRedirected;

    /// <summary>
    /// Whether standard input is an interactive terminal that can deliver key presses.
    /// </summary>
    public static bool IsInputInteractive() => !Console.IsInputRedirected;

    /// <summary>
    /// Returns the terminal size in columns and rows, or 80x24 when it cannot be determined.
    /// Never returns 0 for either dimension.
    /// </summary>
    public static (int Width, int Height) GetSize()
    {
        int width = 0, height = 0;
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

        return (width > 0 ? width : 80, height > 0 ? height : 24);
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

        int fd = OperatingSystem.IsWindows() ? 1 : 1; // stdout
        return TIOCGWINSZCall(fd, out cols, out rows);
    }

    private const uint TIOCGWINSZ = 0x5413; // Linux; macOS uses the same number

    [LibraryImport("libc", SetLastError = true)]
    private static partial int ioctl(int fd, uint request, WinSize* winSize);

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
        if (ioctl(fd, TIOCGWINSZ, &ws) != 0) { cols = 0; rows = 0; return false; }
        if (ws.ws_col == 0 || ws.ws_row == 0) { cols = 0; rows = 0; return false; }
        cols = ws.ws_col;
        rows = ws.ws_row;
        return true;
    }
}