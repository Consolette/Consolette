using System.Text;

namespace Consolette.Tests;

/// <summary>What the terminal can do for a program: the clipboard, messages and what it says about itself.</summary>
public sealed class TerminalTests
{
    private static (T Result, string Codes) In<T>(Func<T> work, bool terminal = true, params (string, string?)[] variables)
    {
        using var _ = new Variables(variables);
        MemoryScreen screen = terminal ? new MemoryScreen(60, 20) : MemoryScreen.Pipe();
        T result = default!;
        screen.Run(() => result = work());
        return (result, screen.Codes);
    }

    [Fact]
    public void A_text_goes_into_the_clipboard()
    {
        (bool sent, string codes) = In(() => UI.Copy("Hello café"));
        Assert.True(sent);
        Assert.Equal($"\e]52;c;{Convert.ToBase64String(Encoding.UTF8.GetBytes("Hello café"))}\e\\", codes);
    }

    [Fact]
    public void Nothing_is_sent_when_it_cannot_work()
    {
        Assert.Equal((false, ""), In(() => UI.Copy("a"), terminal: false));
        Assert.Equal((false, ""), In(() => UI.Copy("a"), variables: ("TERM_PROGRAM", "Apple_Terminal")));
        Assert.Equal((false, ""), In(() => UI.Copy("a"), variables: ("TERM", "dumb")));
        Assert.Equal((false, ""), In(() => UI.Copy("a"), variables: [("CI", "true"), ("GITHUB_ACTIONS", "true")]));
        Assert.Equal((false, ""), In(() => UI.Copy(new string('a', 80_000))));
        Assert.True(In(() => UI.Copy(new string('a', 70_000))).Result);
    }

    [Fact]
    public void In_a_test_a_window_copies_like_the_rest_of_the_program()
    {
        var copied = new List<bool>();
        UI.Test(() =>
        {
            copied.Add(UI.Copy("a"));
            UI.FullScreen(screen => copied.Add(UI.Copy("b")));
        }, _ => { });
        Assert.Equal([true, true], copied);
    }

    [Theory]
    [InlineData("TERM_PROGRAM", "iTerm.app", "\e]9;Backup: Done, 3 files\a")]
    [InlineData("TERM_PROGRAM", "WezTerm", "\e]777;notify;Backup;Done, 3 files\e\\")]
    [InlineData("TERM_PROGRAM", "rex", "\e]777;notify;Backup;Done, 3 files\e\\")]
    [InlineData("TERM", "foot", "\e]777;notify;Backup;Done, 3 files\e\\")]
    [InlineData("TERM", "xterm-256color", "")]
    [InlineData("TERM_PROGRAM", "vscode", "")]
    public void A_message_goes_only_to_known_terminals(string variable, string value, string expected) =>
        Assert.Equal((expected.Length > 0, expected), In(() => UI.Notify("Backup", "Done, 3 files"), variables: (variable, value)));

    [Fact]
    public void A_message_cannot_break_out_of_its_code()
    {
        string codes = In(() => UI.Notify("x;\ay", "a\e\\\nb;c"), variables: ("TERM", "foot")).Codes;
        Assert.Equal("\e]777;notify;x, y;a b;c\e\\", codes);
        Assert.Equal((false, ""), In(() => UI.Notify("a"), terminal: false, ("TERM", "xterm-kitty")));
        Assert.Equal((false, ""), In(() => UI.Notify("a"), variables: [("TERM", "xterm-kitty"), ("TMUX", "x")]));
    }

    [Fact]
    public void The_terminal_is_a_component()
    {
        var info = new TerminalInfo
        {
            Name = "kitty",
            Size = (120, 34),
            Colors = ColorMode.TrueColor,
            IsLight = false,
            Background = "#1e1e2e",
            Pictures = PictureMode.Kitty,
            HasLinks = true,
            CanCopy = true,
            CanNotify = true,
            CanMove = true,
        };
        Shown.Is("""
            Terminal       kitty
            Window         120 × 34
            Colors         16 million
            Background     dark  #1e1e2e
            Pictures       real pixels  kitty
            Movement       yes
            Links          yes
            Clipboard      yes  if the user allows it
            Messages       yes
            Tab progress   no
            Tab state      no
            """, info);
        Shown.Is("""
            Terminal   none, a pipe or a file
            Window     80 × 24
            Colors     none
            """, new TerminalInfo { IsInteractive = false });
        Shown.Is("""
            Terminal   none, a pipe or a file
            Agent      robot
            Window     80 × 24
            Colors     none
            """, new TerminalInfo { IsInteractive = false, Agent = "robot" });
        for (int width = 1; width < 40; width++) Assert.InRange(info.Measure(width).Width, 1, width);
    }

    [Theory]
    [InlineData("TERM_PROGRAM", "iTerm.app", "iTerm2")]
    [InlineData("TERM", "xterm-ghostty", "Ghostty")]
    [InlineData("TERM_PROGRAM", "rex", "Rex")]
    [InlineData("TERM", "xterm-kitty", "kitty")]
    [InlineData("WT_SESSION", "1", "Windows Terminal")]
    [InlineData("SSH_TTY", "/dev/x", "xterm-256color through SSH")]
    public void The_name_of_the_terminal_is_one_that_people_know(string variable, string value, string expected)
    {
        if (OperatingSystem.IsWindows() && variable == "SSH_TTY") return; // there it is the Windows Console
        Assert.Equal(expected, In(() => UI.Terminal, variables: (variable, value)).Result.Name);
    }
}
