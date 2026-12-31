namespace Consolette.Rendering;

/// <summary>
/// The rules that say how many colors a terminal shows, and what kind of terminal it is. All of them look only at
/// variables, so they cost nothing and work through SSH too.
/// </summary>
public static partial class TerminalDetection
{
    // Terminals that show every color. Many of them say it with COLORTERM, but SSH and sudo do not pass that one on.
    private static readonly string[] FullColorTerms = ["kitty", "ghostty", "alacritty", "foot", "wezterm", "contour", "iterm", "rio", "warp", "truecolor", "direct"];
    private static readonly string[] FullColorPrograms = ["iTerm.app", "WezTerm", "ghostty", "vscode", "WarpTerminal", "Hyper", "Tabby", "mintty", "rio", "zed"];
    private static readonly string[] NoColorTerms = ["dumb", "vt52", "vt100", "vt102", "vt220", "vt320", "unknown", "cons25-m", "xterm-mono", "linux-m", "ansi-m"];

    // What the log of a build server can show. Most of them set the variable CI too, the others are marked.
    private static readonly (string Variable, string Name, ColorMode Colors, bool WithoutCi)[] BuildServers =
    [
        ("GITHUB_ACTIONS", "GitHub Actions", ColorMode.TrueColor, false),
        ("GITEA_ACTIONS", "Gitea Actions", ColorMode.TrueColor, false),
        ("FORGEJO_ACTIONS", "Forgejo Actions", ColorMode.TrueColor, false),
        ("GITLAB_CI", "GitLab CI", ColorMode.TrueColor, false),
        ("CIRCLECI", "CircleCI", ColorMode.TrueColor, false),
        ("BUILDKITE", "Buildkite", ColorMode.TrueColor, false),
        ("TRAVIS", "Travis CI", ColorMode.Ansi256, false),
        ("DRONE", "Drone", ColorMode.Ansi256, false),
        ("WOODPECKER", "Woodpecker", ColorMode.Ansi256, false),
        ("BITBUCKET_BUILD_NUMBER", "Bitbucket Pipelines", ColorMode.Ansi16, false),
        ("APPVEYOR", "AppVeyor", ColorMode.Ansi16, false),
        ("TF_BUILD", "Azure Pipelines", ColorMode.Ansi16, true),
        ("TEAMCITY_VERSION", "TeamCity", ColorMode.Ansi256, true),
        ("JENKINS_URL", "Jenkins", ColorMode.Ansi16, true),
        ("CODEBUILD_BUILD_ID", "AWS CodeBuild", ColorMode.Ansi16, true),
    ];

    internal static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

    /// <summary>
    /// The program that shows the terminal, or null when it does not say its name. SSH does not pass TERM_PROGRAM on. iTerm2 has a second variable for
    /// that, and most servers let the ones that begin with LC_ in.
    /// </summary>
    internal static string? ProgramName => Env("TERM_PROGRAM") ?? (IsSentByITerm ? "iTerm.app" : null);

    private static string? ProgramVersion => Env("TERM_PROGRAM") is not null ? Env("TERM_PROGRAM_VERSION") : IsSentByITerm ? Env("LC_TERMINAL_VERSION") : null;

    private static bool IsSentByITerm => Env("LC_TERMINAL") == "iTerm2";

    internal static bool IsOn(string? value) => value is not (null or "0" or "false" or "False" or "no" or "off");

    /// <summary>
    /// The build server that runs the program and the colors of its log, or null. A plain CI=true is one without a name.
    /// Who removes the variable CI says that somebody sits in front of the terminal.
    /// </summary>
    internal static (string Name, ColorMode? Colors)? BuildServer()
    {
        bool ci = IsOn(Env("CI"));
        foreach (var (variable, name, colors, without) in BuildServers)
        {
            if ((ci || without) && IsOn(Env(variable))) return (name, colors);
        }

        return ci ? ("Build server", null) : null;
    }

    /// <summary>
    /// The colors of a terminal, from its variables. <paramref name="windowsBuild"/> is the build number of Windows,
    /// or 0 on other systems.
    /// </summary>
    internal static ColorMode ColorsOf(bool terminal, int windowsBuild)
    {
        // Who asks for no colors gets none, also when another program in the chain forces them.
        if (Env("NO_COLOR") is not null) return ColorMode.None;

        // Colors in a pipe or a file, because the user asked for them: "FORCE_COLOR=3 program | less -R".
        if (Env("FORCE_COLOR") is { } wanted)
        {
            if (!IsOn(wanted)) return ColorMode.None;
            if (!int.TryParse(wanted, out int level)) return ColorMode.TrueColor;
            return level >= 3 ? ColorMode.TrueColor : level == 2 ? ColorMode.Ansi256 : ColorMode.Ansi16;
        }

        bool always = IsOn(Env("CLICOLOR_FORCE"));
        if (!always && (!terminal || Env("CLICOLOR") == "0")) return ColorMode.None;
        ColorMode found = Found(windowsBuild);
        return found == ColorMode.None && always ? ColorMode.Ansi16 : found;
    }

    private static ColorMode Found(int windowsBuild)
    {
        string term = Env("TERM") ?? "", program = ProgramName ?? "";

        // A build server shows the log on a web page, which has more colors than its terminal says.
        if (BuildServer()?.Colors is { } log) return log;

        if (NoColorTerms.Contains(term) && !(windowsBuild > 0 && term == "unknown")) return ColorMode.None;

        // "screen" does not understand the codes of all colors, and its variables come from the terminal around it.
        // tmux turns them into the ones that the terminal has.
        if (Env("STY") is not null && Env("TMUX") is null) return term.Contains("256color", StringComparison.Ordinal) ? ColorMode.Ansi256 : ColorMode.Ansi16;

        if (Env("COLORTERM") is { } more && (more.Equals("truecolor", StringComparison.OrdinalIgnoreCase) || more.Equals("24bit", StringComparison.OrdinalIgnoreCase)))
            return ColorMode.TrueColor;

        foreach (string name in FullColorTerms)
        {
            if (term.Contains(name, StringComparison.OrdinalIgnoreCase)) return ColorMode.TrueColor;
        }

        if (FullColorPrograms.Contains(program, StringComparer.OrdinalIgnoreCase)) return ColorMode.TrueColor;
        if (Env("WT_SESSION") is not null || Env("ConEmuANSI") == "ON" || Env("KONSOLE_VERSION") is not null) return ColorMode.TrueColor;
        if (Env("TERMINAL_EMULATOR")?.StartsWith("JetBrains", StringComparison.Ordinal) == true) return ColorMode.TrueColor;
        if (int.TryParse(Env("VTE_VERSION"), out int vte) && vte >= 3600) return ColorMode.TrueColor;

        if (term.Contains("256color", StringComparison.Ordinal)) return ColorMode.Ansi256;
        if (term.Length > 0 || windowsBuild == 0) return ColorMode.Ansi16;

        // The window of Windows itself: codes came with 10586, all colors with 15063.
        return windowsBuild >= 15063 ? ColorMode.TrueColor : windowsBuild >= 10586 ? ColorMode.Ansi16 : ColorMode.None;
    }

    private static readonly int WindowsBuild = OperatingSystem.IsWindows() ? Math.Max(1, Environment.OSVersion.Version.Build) : 0;
}
