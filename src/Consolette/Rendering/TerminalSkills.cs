namespace Consolette.Rendering;

/// <summary>How a terminal gets a message for the desktop.</summary>
internal enum MessageCode : byte
{
    /// <summary>It does not know messages, or it shows the code as text.</summary>
    None,

    /// <summary>OSC 9: only a text.</summary>
    Text,

    /// <summary>OSC 777: a title and a text.</summary>
    TitleAndText,

    /// <summary>The same, but the user has to allow it first, and nobody hears whether they have.</summary>
    Allowed,

    /// <summary>OSC 99: a title and a text, and only for somebody who does not look at the window.</summary>
    Kitty,
}

/// <summary>What the known terminals can do besides text. A terminal with an unknown name gets nothing that it could show wrongly.</summary>
public static partial class TerminalDetection
{
    /// <summary>The name of the terminal, for people.</summary>
    internal static string NameOfTerminal()
    {
        string term = Env("TERM") ?? "";
        string name = Env("TERM_PROGRAM") switch
        {
            "Apple_Terminal" => "Terminal",
            "iTerm.app" => "iTerm2",
            "vscode" => "Visual Studio Code",
            "WarpTerminal" => "Warp",
            "ghostty" => "Ghostty",
            "rex" => "Rex",
            { } other => other,
            _ when Env("KITTY_WINDOW_ID") is not null || term.Contains("kitty", StringComparison.Ordinal) => "kitty",
            _ when term.Contains("ghostty", StringComparison.Ordinal) => "Ghostty",
            _ when Env("WT_SESSION") is not null => "Windows Terminal",
            _ when Env("ConEmuANSI") is not null => "ConEmu",
            _ when Env("KONSOLE_VERSION") is not null => "Konsole",
            _ when Env("TERMINAL_EMULATOR")?.StartsWith("JetBrains", StringComparison.Ordinal) == true => "JetBrains",
            _ when Env("VTE_VERSION") is not null => "VTE, for example GNOME Terminal",
            _ when term.StartsWith("foot", StringComparison.Ordinal) => "foot",
            _ when term.StartsWith("alacritty", StringComparison.Ordinal) => "Alacritty",
            _ when WindowsBuild > 0 => "Windows Console",
            _ => term.Length > 0 ? term : "Unknown",
        };
        string? version = Env("TERM_PROGRAM_VERSION");
        if (Env("TERM_PROGRAM") is not null && version is not null) name += " " + version;
        if (Env("TMUX") is not null && Env("TERM_PROGRAM") != "tmux") name += " in tmux";
        return Env("SSH_CONNECTION") is not null || Env("SSH_TTY") is not null ? name + " through SSH" : name;
    }

    /// <summary>What is known about the terminal at the other end of a connection. The variables of this computer say nothing about it.</summary>
    private static TerminalInfo? Theirs => RemoteTerminal.Now is { } remote ? remote.Info ?? Unknown.Info : null;

    /// <summary>A terminal about which nobody knows anything can take a text for the clipboard, because others ignore the code.</summary>
    private static class Unknown
    {
        public static readonly TerminalInfo Info = new() { CanCopy = true };
    }

    private static bool IsTerm(string name) => Env("TERM")?.Contains(name, StringComparison.Ordinal) == true;

    /// <summary>Whether a click on a text can open an address.</summary>
    internal static bool HasLinks() => Theirs is { } theirs ? theirs.HasLinks :
        Env("TERM_PROGRAM") is "iTerm.app" or "WezTerm" or "ghostty" or "vscode" or "WarpTerminal" or "Hyper" or "Tabby" or "mintty" or "rio" or "zed" ||
        Env("WT_SESSION") is not null || Env("KITTY_WINDOW_ID") is not null || Env("KONSOLE_VERSION") is not null ||
        IsTerm("kitty") || IsTerm("ghostty") || IsTerm("foot") || IsTerm("alacritty") || IsTerm("contour") ||
        (int.TryParse(Env("VTE_VERSION"), out int vte) && vte >= 5000);

    /// <summary>
    /// Whether the terminal can say that Shift was held with Enter. Only those where nobody has to switch it on first, because the question
    /// shows the key. The other ones could take the code for it as text.
    /// </summary>
    internal static bool TellsShiftEnter() => Theirs is { } theirs ? theirs.TellsShiftEnter :
        Env("TMUX") is null && Env("STY") is null && (Env("TERM_PROGRAM") is "iTerm.app" or "ghostty" || Env("KITTY_WINDOW_ID") is not null ||
        IsTerm("kitty") || IsTerm("ghostty") || IsTerm("foot") || IsTerm("alacritty"));

    /// <summary>
    /// Whether the terminal can take a text for the clipboard. The ones that are known to ignore it are not asked;
    /// the others can still refuse, and nobody hears of that.
    /// </summary>
    internal static bool CanCopy() =>
        Theirs is { } theirs ? theirs.CanCopy : Env("TERM") is not (null or "dumb" or "linux") || WindowsBuild > 0 && Env("WT_SESSION") is not null
            ? Env("TERM_PROGRAM") != "Apple_Terminal" && Env("VTE_VERSION") is null && Env("TERMINAL_EMULATOR") is null && BuildServer() is null
            : false;

    /// <summary>
    /// Whether the terminal is known to want to hear what the program does. This is only for the places where it cannot be asked, for example at the
    /// other end of SSH. Inside tmux and screen the code does not reach it.
    /// </summary>
    internal static bool WantsState() =>
        Env("TMUX") is null && Env("STY") is null && BuildServer() is null &&
        (Env("TERM_PROGRAM") is "iTerm.app" or "ghostty" || Env("LC_TERMINAL") == "iTerm2" || Env("KITTY_WINDOW_ID") is not null || IsTerm("kitty") || IsTerm("ghostty"));

    /// <summary>Whether the window has a title that the program can change. The ones that are known to show the code as text get none.</summary>
    internal static bool HasTitle() => CanMove && (WindowsBuild > 0 || (Env("TERM") is { Length: > 0 } term && term is not ("linux" or "vt100" or "vt102" or "vt220") && !term.StartsWith("eterm", StringComparison.Ordinal)));

    /// <summary>
    /// How this terminal shows a message on the desktop. Inside tmux and screen the code does not reach the terminal, and an AI agent has no desktop.
    /// </summary>
    internal static MessageCode Messages()
    {
        if (Theirs is { } theirs) return theirs.CanNotify ? MessageCode.TitleAndText : MessageCode.None;
        if (Env("TMUX") is not null || Env("STY") is not null || BuildServer() is not null || Agent() is not null) return MessageCode.None;
        return Env("TERM_PROGRAM") switch
        {
            "iTerm.app" => MessageCode.Text,
            "ghostty" or "WezTerm" or "WarpTerminal" or "rex" => MessageCode.TitleAndText,
            _ when Env("KITTY_WINDOW_ID") is not null || IsTerm("kitty") => MessageCode.Kitty,
            _ when IsTerm("ghostty") || IsTerm("foot") || IsTerm("rxvt-unicode") => MessageCode.TitleAndText,
            _ when Env("WT_SESSION") is not null => MessageCode.Allowed,
            _ => MessageCode.None,
        };
    }

    /// <summary>The terminals that show a message also to somebody who looks at the window. The others look for themselves.</summary>
    internal static bool ShowsEveryMessage() => Theirs is null && (Env("TERM_PROGRAM") is "WezTerm" or "WarpTerminal" || IsTerm("rxvt-unicode"));
}
