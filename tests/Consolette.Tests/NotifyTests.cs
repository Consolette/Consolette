using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Messages on the desktop. They call somebody who looks at another window. The end of a real program is in tests/terminal/state_check.py.</summary>
public sealed class NotifyTests : IDisposable
{
    private const string Knows = "\e[?65;4;22c"; // what every terminal answers
    private static readonly (string, string?) Ghostty = ("TERM_PROGRAM", "ghostty");

    private readonly string _app = StateTeller.App;
    private readonly List<string> _asked = [];
    private readonly bool _tab = UI.TabProgress;

    public NotifyTests()
    {
        StateTeller.App = "shop";
        UI.TabProgress = true;
    }

    public void Dispose()
    {
        (StateTeller.App, UI.TabProgress, UI.NotifyAfter, TerminalQuestion.Test) = (_app, _tab, null, null);
    }

    /// <summary>A terminal that answers this when it is asked. Null: it cannot be asked.</summary>
    private void Answers(string? text) => TerminalQuestion.Test = question =>
    {
        _asked.Add(question);
        return text is null ? null : System.Text.Encoding.ASCII.GetBytes(text);
    };

    /// <summary>The messages in all that a terminal gets.</summary>
    private static List<string> Messages(string codes)
    {
        var all = new List<string>();
        for (int at = 0; (at = codes.IndexOf("\e]777;notify;", at, StringComparison.Ordinal)) >= 0;)
        {
            int end = codes.IndexOf("\e\\", at, StringComparison.Ordinal);
            all.Add(codes[(at + 13)..end]);
            at = end;
        }

        return all;
    }

    private static List<string> Called(Action<MemoryScreen> work, UiKeys? keys = null)
    {
        using var _ = new Variables(Ghostty);
        MemoryScreen screen = MemoryScreen.WithState();
        UI.RunIn(screen, screen, keys, () => work(screen));
        return Messages(screen.Codes);
    }

    private static UiKeys Keys() => new(new MemoryOutput(60, 12, interactive: true), null);

    // ------------------------------------------------------------------ only when nobody looks

    [Fact]
    public void Kitty_sees_by_itself_whether_somebody_looks()
    {
        using var _ = new Variables(("TERM", "xterm-kitty"));
        var screen = new MemoryScreen();
        screen.Run(() =>
        {
            Assert.True(UI.Notify("Backup", "1,204 files; all are safe"));
            Assert.True(UI.Notify("Backup", "Again"));
        });
        string[] names = [.. System.Text.RegularExpressions.Regex.Matches(screen.Codes, "i=([a-zA-Z0-9-]+):").Select(match => match.Groups[1].Value)];
        Assert.Equal((4, 2), (names.Length, names.Distinct().Count())); // the second message does not take the place of the first one
        Assert.Equal(
            $"\e]99;i={names[0]}:o=unfocused:d=0;Backup\e\\\e]99;i={names[0]}:o=unfocused:p=body;1,204 files; all are safe\e\\" +
            $"\e]99;i={names[2]}:o=unfocused:d=0;Backup\e\\\e]99;i={names[2]}:o=unfocused:p=body;Again\e\\", screen.Codes);
    }

    [Theory]
    [InlineData("\e[O" + Knows, true)] // the person looks at another window
    [InlineData("\e[I" + Knows, false)]
    [InlineData(Knows, true)] // it does not say it
    [InlineData(null, true)]
    public void A_terminal_that_shows_every_message_is_asked_before(string? answer, bool shows)
    {
        using var _ = new Variables(("TERM_PROGRAM", "WezTerm"));
        Answers(answer);
        var screen = new MemoryScreen();
        screen.Run(() => Assert.True(UI.Notify("Backup", "Done")));
        Assert.Equal(["\e[?1004h\e[c\e[?1004l"], _asked);
        Assert.Equal(shows ? "\e]777;notify;Backup;Done\e\\" : "", screen.Codes);
    }

    [Theory]
    [InlineData("TERM_PROGRAM", "iTerm.app")]
    [InlineData("TERM_PROGRAM", "ghostty")]
    [InlineData("TERM_PROGRAM", "rex")]
    [InlineData("TERM", "foot")]
    [InlineData("TERM", "xterm-kitty")]
    public void The_others_look_for_themselves(string variable, string value)
    {
        using var _ = new Variables((variable, value));
        Answers("\e[I" + Knows);
        var screen = new MemoryScreen();
        screen.Run(() => Assert.True(UI.Notify("Backup", "Done")));
        Assert.Empty(_asked);
        Assert.Contains("Done", screen.Codes);
    }

    [Fact]
    public void While_something_moves_nobody_is_asked()
    {
        using var _ = new Variables(("TERM_PROGRAM", "WezTerm"));
        var screen = new MemoryScreen();
        screen.Run(() => UI.Status("Copy", () =>
        {
            screen.Wait(1);
            Answers("\e[I" + Knows);
            Assert.True(UI.Notify("Backup", "Done"));
        }));
        Assert.Empty(_asked);
        Assert.Equal(["Backup;Done"], Messages(screen.Codes));
    }

    [Fact]
    public void In_Windows_Terminal_nobody_knows_whether_it_is_allowed()
    {
        using var _ = new Variables(("WT_SESSION", "1"));
        var screen = new MemoryScreen();
        screen.Run(() => Assert.False(UI.Notify("Backup", "Done")));
        Assert.Equal(["Backup;Done"], Messages(screen.Codes));
    }

    [Fact]
    public void An_agent_has_no_desktop()
    {
        using var _ = new Variables(Ghostty, ("AI_AGENT", "robot"));
        var screen = new MemoryScreen();
        screen.Run(() => Assert.False(UI.Notify("Backup", "Done")));
        Assert.Equal("", screen.Codes);
    }

    // ------------------------------------------------------------------ after a long time

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(500, true)]
    public void A_question_after_a_long_time_calls_the_person(int seconds, bool calls)
    {
        UI.NotifyAfter = TimeSpan.FromSeconds(30);
        Assert.Equal(calls ? ["shop;Delete the old ones?"] : [], Called(screen =>
        {
            UI.Status("Copy", () => screen.Wait(seconds));
            Assert.True(UI.Confirm("Delete the old ones?"));
        }, Keys().Type("y")));
    }

    [Fact]
    public void Normally_nobody_is_called() => Assert.Empty(Called(screen =>
    {
        Assert.Null(UI.NotifyAfter);
        UI.Status("Copy", () => screen.Wait(5000));
        UI.Confirm("Delete the old ones?");
    }, Keys().Type("y")));

    [Fact]
    public void Who_has_just_pressed_a_key_is_there()
    {
        UI.NotifyAfter = TimeSpan.FromSeconds(30);
        Assert.Equal(["shop;Third"], Called(screen =>
        {
            screen.Wait(20);
            UI.Ask("First");
            screen.Wait(20); // 40 seconds since the start, but only 20 since the answer
            UI.Ask("Second");
            screen.Wait(31);
            UI.Ask("Third");
        }, Keys().Type("a").Enter().Type("b").Enter().Type("c").Enter()));
    }

    [Fact]
    public void Who_presses_a_key_while_it_works_is_there()
    {
        UI.NotifyAfter = TimeSpan.FromSeconds(30);
        Assert.Empty(Called(screen =>
        {
            UI.Progress(p =>
            {
                p.On("p", "pause", () => { }).Add("Copy", 10).Value(4);
                screen.Wait(40);
                screen.Stage!.Press(new ConsoleKeyInfo('p', ConsoleKey.P, false, false, false));
                screen.Wait(20);
            });
            UI.Ask("First");
        }, Keys().Type("a").Enter()));
    }

    [Fact]
    public void Two_questions_are_one_message()
    {
        UI.NotifyAfter = TimeSpan.FromSeconds(30);
        Assert.Equal(["shop;First"], Called(screen =>
        {
            screen.Wait(40);
            UI.Ask("First");
            UI.Ask("Second");
        }, Keys().Type("a").Enter().Type("b").Enter()));
    }

    [Fact]
    public void A_shell_calls_when_the_command_is_over()
    {
        UI.NotifyAfter = TimeSpan.FromSeconds(30);
        UiCommandBase app = UI.App("shop", "Manages a small shop")
            .Command("backup", "Saves all", c => c.Option("seconds", "How long", 0).Do(seconds => UI.Status("Backup", () => ((MemoryScreen)UI.Output).Wait(seconds))))
            .Command("fail", "Fails", c => c.Do(() =>
            {
                ((MemoryScreen)UI.Output).Wait(40);
                throw new UiAppException("There is no such town.");
            }))
            .Shell();
        UiKeys keys = Keys().Type("backup --seconds 5").Enter().Type("backup --seconds 92").Enter().Type("fail").Enter().Type("exit").Enter();
        Assert.Equal(["shop;✓ Backup · 1:32 min", "shop;✗ There is no such town. · 40 s"], Called(_ => app.Run([]), keys));
    }

    [Fact]
    public void Its_time_is_never_less_than_nothing()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UI.NotifyAfter = TimeSpan.FromSeconds(-1));
        UI.NotifyAfter = TimeSpan.Zero;
        Assert.Equal(["shop;Name"], Called(_ => UI.Ask("Name"), Keys().Type("a").Enter()));
    }

    // ------------------------------------------------------------------ what it says

    [Theory]
    [InlineData((int)ProgramState.Done, "Copy", "✓ Copy · 1:05 min")]
    [InlineData((int)ProgramState.Done, null, "✓ 1:05 min")]
    [InlineData((int)ProgramState.Error, "Load: no answer", "✗ Load: no answer · 1:05 min")]
    [InlineData((int)ProgramState.Blocked, "Password", "Password")]
    [InlineData((int)ProgramState.Idle, null, "✓ 1:05 min")]
    [InlineData((int)ProgramState.Working, "Copy", null)]
    [InlineData((int)ProgramState.None, null, null)]
    public void A_message_says_what_has_happened(int state, string? text, string? expected)
    {
        UI.NotifyAfter = TimeSpan.FromMinutes(1);
        var clock = new HandClock();
        var teller = new StateTeller(clock);
        clock.Move(TimeSpan.TicksPerSecond * 65);
        Assert.Equal(expected, teller.Call(new StateReport((ProgramState)state, Text: text)));
        Assert.Equal(expected is null, teller.Call(new StateReport(ProgramState.Done)) is not null); // who was called knows it now
    }
}
