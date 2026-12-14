using System.Runtime.InteropServices;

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
        if (Environment.GetEnvironmentVariable("NO_COLOR") is { Length: > 0 }) return ColorMode.None;

        // Colors in a pipe or a file, because the user asked for them: "FORCE_COLOR=3 program | less -R".
        if (Environment.GetEnvironmentVariable("FORCE_COLOR") is { Length: > 0 } fc)
        {
            if (fc is "0" or "false") return ColorMode.None;
            if (int.TryParse(fc, out int forced) && forced > 0)
                return forced >= 3 ? ColorMode.TrueColor : forced == 2 ? ColorMode.Ansi256 : ColorMode.Ansi16;
            return ColorMode.TrueColor;
        }

        bool always = Environment.GetEnvironmentVariable("CLICOLOR_FORCE") is { Length: > 0 } force && force != "0";
        if (!always && (!outputIsInteractive || Environment.GetEnvironmentVariable("CLICOLOR") == "0")) return ColorMode.None;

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
    /// Whether pictures may move in the terminal. A build server often gives the program a terminal too (the variable
    /// CI is set), but its log keeps every picture, so it gets short lines like a pipe.
    /// </summary>
    internal static bool CanMove { get; } =
        Environment.GetEnvironmentVariable("TERM") != "dumb" &&
        Environment.GetEnvironmentVariable("CI") is null or "" or "0" or "false";

    /// <summary>
    /// Whether this terminal shows a progress in its tab or in the taskbar. Others are not asked, because some of them
    /// show the same code as a message on the desktop.
    /// </summary>
    internal static bool HasTabProgress()
    {
        static string? Env(string name) => Environment.GetEnvironmentVariable(name);
        if (Env("WT_SESSION") is { Length: > 0 } || Env("ConEmuANSI") == "ON") return true;
        return Env("TERM_PROGRAM") switch
        {
            "ghostty" or "WezTerm" or "vscode" => true,
            "iTerm.app" => System.Version.TryParse(Env("TERM_PROGRAM_VERSION")?.Split('b', 'd', '-')[0], out Version? version)
                           && version >= new Version(3, 6, 6),
            _ => false,
        };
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

        if (width <= 0 && int.TryParse(Environment.GetEnvironmentVariable("COLUMNS"), out int columns)) width = columns;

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
