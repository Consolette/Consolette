using Consolette.Rendering;

namespace Consolette.Tests;

public class TerminalDetectionTests
{
    /// <summary>Runs a check with exactly these variables and puts the old ones back.</summary>
    private static ColorMode Detect(bool terminal, params (string Name, string? Value)[] variables)
    {
        using var _ = new Variables(variables);
        return TerminalDetection.DetectColorMode(outputIsInteractive: terminal);
    }

    /// <summary>The colors in a terminal on Windows with this build number, without the variable TERM.</summary>
    private static ColorMode Windows(int build, params (string Name, string? Value)[] variables)
    {
        using var _ = new Variables([("TERM", null), .. variables]);
        return TerminalDetection.ColorsOf(terminal: true, build);
    }

    [Fact]
    public void GetSize_never_returns_zero()
    {
        var (w, h) = TerminalDetection.GetSize();
        Assert.True(w > 0);
        Assert.True(h > 0);
    }

    [Fact]
    public void NoColor_disables_colors() => Assert.Equal(ColorMode.None, Detect(true, ("NO_COLOR", "1"), ("COLORTERM", "truecolor")));

    [Fact]
    public void Redirected_output_has_no_color() => Assert.Equal(ColorMode.None, Detect(false, ("COLORTERM", "truecolor")));

    [Fact]
    public void Colorterm_truecolor_enables_true_color() => Assert.Equal(ColorMode.TrueColor, Detect(true, ("COLORTERM", "truecolor")));

    [Fact]
    public void Colors_can_be_forced_and_switched_off()
    {
        Assert.Equal(ColorMode.TrueColor, Detect(false, ("FORCE_COLOR", "3")));
        Assert.Equal(ColorMode.Ansi256, Detect(false, ("FORCE_COLOR", "2")));
        Assert.NotEqual(ColorMode.None, Detect(false, ("CLICOLOR_FORCE", "1")));
        Assert.Equal(ColorMode.None, Detect(true, ("FORCE_COLOR", "0"), ("COLORTERM", "truecolor")));
        Assert.Equal(ColorMode.None, Detect(true, ("CLICOLOR", "0"), ("COLORTERM", "truecolor")));
    }

    [Fact]
    public void No_color_is_stronger_than_a_forced_color()
    {
        Assert.Equal(ColorMode.None, Detect(true, ("NO_COLOR", "1"), ("FORCE_COLOR", "3")));
        Assert.Equal(ColorMode.TrueColor, Detect(true, ("NO_COLOR", ""), ("COLORTERM", "truecolor"))); // an empty variable is not set
    }

    [Theory]
    [InlineData("0", ColorMode.None)]
    [InlineData("false", ColorMode.None)]
    [InlineData("1", ColorMode.Ansi16)]
    [InlineData("2", ColorMode.Ansi256)]
    [InlineData("3", ColorMode.TrueColor)]
    [InlineData("true", ColorMode.TrueColor)]
    public void Force_color_says_how_many_colors_also_in_a_pipe(string value, ColorMode expected) =>
        Assert.Equal(expected, Detect(false, ("FORCE_COLOR", value)));

    [Theory]
    [InlineData("xterm-kitty", ColorMode.TrueColor)]
    [InlineData("xterm-ghostty", ColorMode.TrueColor)]
    [InlineData("alacritty", ColorMode.TrueColor)]
    [InlineData("foot", ColorMode.TrueColor)]
    [InlineData("xterm-direct", ColorMode.TrueColor)]
    [InlineData("xterm-256color", ColorMode.Ansi256)]
    [InlineData("tmux-256color", ColorMode.Ansi256)]
    [InlineData("xterm", ColorMode.Ansi16)]
    [InlineData("linux", ColorMode.Ansi16)]
    [InlineData("vt100", ColorMode.None)]
    [InlineData("dumb", ColorMode.None)]
    public void The_name_in_term_says_how_many_colors(string term, ColorMode expected)
    {
        using var _ = new Variables(("TERM", term));
        Assert.Equal(expected, TerminalDetection.ColorsOf(terminal: true, windowsBuild: 0));
    }

    [Theory]
    [InlineData("TERM_PROGRAM", "iTerm.app", ColorMode.TrueColor)]
    [InlineData("TERM_PROGRAM", "vscode", ColorMode.TrueColor)]
    [InlineData("TERM_PROGRAM", "Apple_Terminal", ColorMode.Ansi256)]
    [InlineData("WT_SESSION", "1-2-3", ColorMode.TrueColor)]
    [InlineData("KONSOLE_VERSION", "230800", ColorMode.TrueColor)]
    [InlineData("TERMINAL_EMULATOR", "JetBrains-JediTerm", ColorMode.TrueColor)]
    [InlineData("VTE_VERSION", "7600", ColorMode.TrueColor)]
    [InlineData("VTE_VERSION", "3400", ColorMode.Ansi256)]
    [InlineData("COLORTERM", "24bit", ColorMode.TrueColor)]
    [InlineData("COLORTERM", "yes", ColorMode.Ansi256)]
    public void Terminals_that_do_not_say_it_in_term_are_known(string name, string value, ColorMode expected) =>
        Assert.Equal(expected, Detect(true, (name, value)));

    /// <summary>SSH passes on TERM, and most servers take what begins with LC_. A terminal that was started out of iTerm2 has a name of its own.</summary>
    [Fact]
    public void ITerm2_says_its_name_through_ssh_too()
    {
        using var _ = new Variables(("TERM", "xterm-256color"), ("SSH_TTY", "/dev/x"), ("LC_TERMINAL", "iTerm2"), ("LC_TERMINAL_VERSION", "3.7.11"));
        Assert.Equal((ColorMode.TrueColor, true, true, true, MessageCode.Text), Known());
        Assert.Equal("iTerm2 3.7.11 through SSH", TerminalDetection.NameOfTerminal());
        Environment.SetEnvironmentVariable("TERM_PROGRAM", "Apple_Terminal");
        Assert.Equal((ColorMode.Ansi256, false, false, false, MessageCode.None), Known());
        Assert.Equal("Terminal through SSH", TerminalDetection.NameOfTerminal());
        Environment.SetEnvironmentVariable("TERM_PROGRAM", null);
        Environment.SetEnvironmentVariable("LC_TERMINAL", "something else");
        Assert.Equal((ColorMode.Ansi256, false, false, false, MessageCode.None), Known());

        static (ColorMode, bool, bool, bool, MessageCode) Known() => (TerminalDetection.ColorsOf(terminal: true, windowsBuild: 0), TerminalDetection.HasLinks(),
            TerminalDetection.HasTabProgress(), TerminalDetection.TellsShiftEnter(), TerminalDetection.Messages());
    }

    [Fact]
    public void Screen_gets_only_the_colors_it_understands_and_tmux_gets_all()
    {
        Assert.Equal(ColorMode.Ansi256, Detect(true, ("STY", "1.x"), ("TERM", "screen.xterm-256color"), ("COLORTERM", "truecolor")));
        Assert.Equal(ColorMode.Ansi16, Detect(true, ("STY", "1.x"), ("TERM", "screen"), ("COLORTERM", "truecolor")));
        Assert.Equal(ColorMode.TrueColor, Detect(true, ("TMUX", "/tmp/x"), ("TERM", "tmux-256color"), ("COLORTERM", "truecolor")));
    }

    [Theory]
    [InlineData("GITHUB_ACTIONS", true, ColorMode.TrueColor)]
    [InlineData("GITLAB_CI", true, ColorMode.TrueColor)]
    [InlineData("TRAVIS", true, ColorMode.Ansi256)]
    [InlineData("APPVEYOR", true, ColorMode.Ansi16)]
    [InlineData("TF_BUILD", false, ColorMode.Ansi16)]
    [InlineData("TEAMCITY_VERSION", false, ColorMode.Ansi256)]
    public void Build_servers_get_the_colors_of_their_log(string variable, bool ci, ColorMode expected)
    {
        (string, string?)[] variables = [("TERM", "dumb"), (variable, "true"), ("CI", ci ? "true" : null)];
        Assert.Equal(expected, Detect(true, variables));
        Assert.Equal(ColorMode.None, Detect(false, variables)); // a log in a file stays clean
        Assert.Equal(expected, Detect(false, [.. variables, ("CLICOLOR_FORCE", "1")]));
    }

    [Fact]
    public void Without_ci_the_variable_of_a_build_server_means_nothing()
    {
        using var _ = new Variables(("GITHUB_ACTIONS", "true"));
        Assert.Null(TerminalDetection.BuildServer());
        Environment.SetEnvironmentVariable("CI", "true");
        Assert.Equal("GitHub Actions", TerminalDetection.BuildServer()?.Name);
        Environment.SetEnvironmentVariable("GITHUB_ACTIONS", null);
        Assert.Equal("Build server", TerminalDetection.BuildServer()?.Name);
        Environment.SetEnvironmentVariable("CI", "false");
        Assert.Null(TerminalDetection.BuildServer());
    }

    /// <summary>All agents agree on AI_AGENT more and more, so it has the last word.</summary>
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("robot_2-1", null, "robot_2-1")]
    [InlineData("robot", "CLAUDECODE", "robot")]
    [InlineData("1", null, "an AI agent")]
    [InlineData("true", "CODEX_CI", "an AI agent")]
    [InlineData("0", "CLAUDECODE", null)]
    [InlineData("", "CLAUDECODE", "claude-code")]
    [InlineData(null, "GEMINI_CLI", "gemini-cli")]
    [InlineData(null, "CODEX_THREAD_ID", "codex")]
    public void An_agent_says_that_it_has_started_the_program(string? common, string? own, string? expected)
    {
        using var _ = new Variables(("AI_AGENT", common), (own ?? "OPENCODE", own is null ? null : "1"));
        Assert.Equal(expected, TerminalDetection.Agent());
        Assert.Equal(expected, UI.Terminal.Agent);
    }

    [Fact]
    public void Windows_shows_what_its_build_number_can()
    {
        Assert.Equal(ColorMode.None, Windows(9600));
        Assert.Equal(ColorMode.Ansi16, Windows(10586));
        Assert.Equal(ColorMode.TrueColor, Windows(15063));
        Assert.Equal(ColorMode.TrueColor, Windows(9600, ("ConEmuANSI", "ON")));
        Assert.Equal(ColorMode.Ansi256, Windows(26100, ("TERM", "xterm-256color"))); // Git Bash and SSH
    }
}

/// <summary>Sets exactly these variables, takes away all others that say something about the terminal, and puts the old ones back.</summary>
internal sealed class Variables : IDisposable
{
    private static readonly string[] Names =
    [
        "NO_COLOR", "FORCE_COLOR", "CLICOLOR", "CLICOLOR_FORCE", "COLORTERM", "TERM", "TERM_PROGRAM", "TERM_PROGRAM_VERSION", "TERMINAL_EMULATOR", "LC_TERMINAL", "LC_TERMINAL_VERSION",
        "WT_SESSION", "ConEmuANSI", "KONSOLE_VERSION", "VTE_VERSION", "KITTY_WINDOW_ID", "TMUX", "STY", "SSH_CONNECTION", "SSH_TTY", "INSIDE_EMACS",
        "COLORFGBG", "CONSOLETTE_BACKGROUND", "CONSOLETTE_PICTURES",
        "CI", "GITHUB_ACTIONS", "GITEA_ACTIONS", "FORGEJO_ACTIONS", "GITLAB_CI", "CIRCLECI", "BUILDKITE", "TRAVIS", "DRONE", "WOODPECKER",
        "BITBUCKET_BUILD_NUMBER", "APPVEYOR", "TF_BUILD", "TEAMCITY_VERSION", "JENKINS_URL", "CODEBUILD_BUILD_ID",
        "AI_AGENT", "CLAUDECODE", "GEMINI_CLI", "CURSOR_AGENT", "CODEX_SANDBOX", "CODEX_CI", "CODEX_THREAD_ID", "COPILOT_CLI", "AUGMENT_AGENT", "OPENCODE",
    ];

    private readonly Dictionary<string, string?> _before = Names.ToDictionary(name => name, Environment.GetEnvironmentVariable);

    public Variables(params (string Name, string? Value)[] variables)
    {
        foreach (string name in Names) Environment.SetEnvironmentVariable(name, name == "TERM" ? "xterm-256color" : null);
        foreach (var (name, value) in variables) Environment.SetEnvironmentVariable(name, value);
    }

    public void Dispose()
    {
        foreach (var (name, value) in _before) Environment.SetEnvironmentVariable(name, value);
    }
}
