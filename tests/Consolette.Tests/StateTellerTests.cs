using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>What the terminal hears about the program: it works, it waits, it is done. The real terminal is in tests/terminal/state_check.py.</summary>
public sealed class StateTellerTests : IDisposable
{
    private readonly bool _tab = UI.TabProgress;
    private readonly HandClock _clock = new();
    private readonly List<string> _said = [];

    public StateTellerTests() => UI.TabProgress = true;

    public void Dispose() => UI.TabProgress = _tab;

    private static StateReport Work(int? percent = null, string? text = "Copy") => new(ProgramState.Working, percent, text);

    private static StateReport Question(string text) => new(ProgramState.Blocked, Text: text, Kind: "question");

    /// <summary>What is new for the terminal, and nothing when it knows all of it.</summary>
    private static string New(string codes) => string.Join(", ", StateMessages.In(codes));

    // ------------------------------------------------------------------ who is right

    [Fact]
    public void Only_what_is_new_is_said()
    {
        var teller = new StateTeller(_clock);
        Assert.Equal("working 40% Copy", New(teller.Say(this, Work(40))));
        Assert.Equal("", teller.Say(this, Work(40)));
        Assert.Equal("working 41% Copy", New(teller.Say(this, Work(41))));
        Assert.Equal("clear", New(teller.Leave(this)));
        Assert.Equal("", teller.Leave(this));
    }

    [Fact]
    public void The_last_one_is_right_and_the_one_before_comes_back()
    {
        var teller = new StateTeller(_clock);
        object question = new(), pause = new();
        teller.Say(this, Work(40));
        Assert.Equal("blocked question Name", New(teller.Say(question, Question("Name"))));
        Assert.Equal("", teller.Say(this, Work(60))); // it goes on below the question
        Assert.Equal("clear", New(teller.Say(pause, default)));
        Assert.Equal("", teller.Leave(question));
        Assert.Equal("working 60% Copy", New(teller.Leave(pause)));
    }

    [Fact]
    public void A_program_that_says_nothing_writes_nothing()
    {
        var teller = new StateTeller(_clock);
        Assert.Equal("", teller.Say(this, default));
        Assert.Equal("", teller.Leave(this) + teller.Sleep() + teller.Interrupt() + teller.End(0, isTyped: true));
    }

    [Fact]
    public void A_text_that_changes_all_the_time_is_said_once_a_second()
    {
        var teller = new StateTeller(_clock);
        for (int file = 1; file <= 40; file++)
        {
            _said.AddRange(StateMessages.In(teller.Say(this, Work(text: $"File {file}"))));
            _clock.Move(TimeSpan.TicksPerMillisecond * 50);
        }

        Assert.Equal(["working File 1", "working File 21"], _said);
        Assert.Equal("working 7% File 41", New(teller.Say(this, Work(7, "File 41")))); // together with something else it goes at once
    }

    // ------------------------------------------------------------------ the end

    [Theory]
    [InlineData(0, false, true, "done Copy")]
    [InlineData(0, true, true, "error Copy")]
    [InlineData(3, false, true, "error Copy")]
    [InlineData(130, false, true, "idle")]
    [InlineData(143, false, true, "idle")]
    [InlineData(0, false, false, "")] // the script goes on after it
    [InlineData(3, true, false, "")]
    public void At_the_end_it_says_how_the_work_went(int code, bool failed, bool isTyped, string expected)
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work(100));
        teller.Ended(failed);
        teller.Leave(this);
        Assert.Equal(expected, New(teller.End(code, isTyped)));
        Assert.Equal("", teller.Say(this, Work()) + teller.Leave(this) + teller.End(0, isTyped: true)); // that was the last word
    }

    [Theory]
    [InlineData(true, "done Copy")]
    [InlineData(false, "clear")]
    public void A_program_can_end_in_the_middle_of_its_work(bool isTyped, string expected)
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work(40));
        Assert.Equal(expected, New(teller.End(0, isTyped)));
    }

    [Fact]
    public void The_last_word_of_the_work_counts()
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work());
        teller.Ended(failed: true, "No connection");
        teller.Say(this, Work(text: "Copy again"));
        teller.Ended(failed: false, "3 files copied");
        teller.Leave(this);
        Assert.Equal("done 3 files copied", New(teller.End(0, isTyped: true)));
    }

    [Fact]
    public void Who_has_answered_knows_how_the_work_before_went()
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work());
        teller.Leave(this);
        object question = new();
        teller.Say(question, Question("Go on?"));
        Assert.Equal("clear", New(teller.Answered(question, isHere: true)));
        Assert.Equal("", teller.End(0, isTyped: true));
    }

    [Fact]
    public void A_question_that_nobody_answers_in_time_does_not_count()
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work());
        teller.Leave(this);
        object question = new();
        teller.Say(question, Question("Go on?"));
        Assert.Equal("clear", New(teller.Answered(question, isHere: false)));
        Assert.Equal("done Copy", New(teller.End(0, isTyped: true)));
    }

    // ------------------------------------------------------------------ Ctrl+C and Ctrl+Z

    [Fact]
    public void After_Ctrl_C_it_rests_until_it_goes_on()
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work(40));
        Assert.Equal("idle", New(teller.Interrupt()));
        Assert.Equal("", teller.Say(this, Work(41)) + teller.Interrupt());
        teller.GoOn();
        Assert.Equal("working 42% Copy", New(teller.Say(this, Work(42))));
        teller.Interrupt();
        Assert.Equal("", teller.Leave(this) + teller.End(0, isTyped: true)); // it was stopped, so it is not done
    }

    [Fact]
    public void After_Ctrl_Z_the_tab_belongs_to_the_shell()
    {
        var teller = new StateTeller(_clock);
        teller.Say(this, Work(40));
        Assert.Equal("clear", New(teller.Sleep()));
        teller.GoOn(); // something new begins in this moment
        Assert.Equal("", teller.Say(this, Work(41)) + teller.Sleep());
        teller.Wake();
        Assert.Equal("working 41% Copy", New(teller.Say(this, Work(41))));
    }

    // ------------------------------------------------------------------ the message

    [Theory]
    [InlineData("two\nlines\tand a tab", "two lines and a tab")]
    [InlineData("\e[31mred\e[0m \e]0;title\a\u0007text", "red  text")]
    [InlineData("a: b; c=d", "a: b; c=d")]
    [InlineData("caf\u00e9 \U0001F469\u200D\U0001F4BB", "caf\u00e9 \U0001F469\u200D\U0001F4BB")]
    public void A_text_cannot_break_the_message(string text, string expected) =>
        Assert.Equal("working " + expected, New(new StateTeller(_clock).Say(this, Work(text: text))));

    [Theory]
    [InlineData(" \n ")]
    [InlineData("")]
    [InlineData(null)]
    public void Without_a_text_there_is_none(string? text) => Assert.Equal("working", New(new StateTeller(_clock).Say(this, Work(text: text))));

    [Fact]
    public void A_long_text_ends_with_a_whole_sign()
    {
        const string sign = "\U0001F469\u200D\U0001F4BB"; // 11 bytes
        string said = New(new StateTeller(_clock).Say(this, Work(text: string.Concat(Enumerable.Repeat(sign, 400)))));
        Assert.Equal("working " + string.Concat(Enumerable.Repeat(sign, 2048 / 11)), said);
    }

    [Theory]
    [InlineData("shop", "shop")]
    [InlineData("My Shop: 2", "My-Shop--2")]
    [InlineData("  ", "program")]
    [InlineData("a-very-long-name-that-no-terminal-would-take", "a-very-long-name-that-no-termina")]
    public void The_name_of_the_program_has_only_simple_signs(string name, string expected)
    {
        string before = StateTeller.App;
        StateTeller.App = name;
        string codes = new StateTeller(_clock).Say(this, Work());
        StateTeller.App = before;
        Assert.StartsWith($"\e]7501;state=working:app={expected}:msg=", codes);
        Assert.Single(StateMessages.In(codes));
    }

    // ------------------------------------------------------------------ in a program

    /// <summary>What a terminal hears while this runs in it.</summary>
    private static List<string> Heard(Action<MemoryScreen> work)
    {
        var screen = MemoryScreen.WithState();
        screen.Run(() => work(screen));
        Film.IsGivenBack(screen);
        return StateMessages.In(screen.Codes);
    }

    [Fact]
    public void A_progress_says_how_far_it_is() => Assert.Equal(["working 0% Copy", "working 40% Copy", "working 100% Copy", "clear"], Heard(screen => UI.Progress("Copy", 10, task =>
    {
        screen.Wait(0.1);
        task.Advance(4);
        screen.Wait(3);
        task.Advance(6);
        screen.Wait(0.1);
    })));

    [Fact]
    public void A_status_says_its_text() => Assert.Equal(["working Loading", "working Writing", "clear"], Heard(screen => UI.Status("Loading", status =>
    {
        screen.Wait(2);
        status.Text($"<b>Writing</>");
        screen.Wait(2);
    })));

    [Fact]
    public void A_list_of_steps_says_the_step() => Assert.Equal(["working 0% Restore", "working 50% Build", "clear"], Heard(screen => new TaskList()
        .Add("Restore", _ => screen.Wait(2))
        .Add("Build", _ => screen.Wait(2))
        .Run()));

    [Fact]
    public void An_answer_that_comes_piece_by_piece_is_work()
    {
        static async IAsyncEnumerable<string> Pieces(MemoryScreen screen)
        {
            yield return "Hello ";
            screen.Wait(2);
            yield return "Ann";
            await Task.CompletedTask;
        }

        Assert.Equal(["working", "clear"], Heard(screen => UI.Markdown(Pieces(screen)).GetAwaiter().GetResult()));
    }

    [Fact]
    public void A_picture_that_only_moves_says_nothing() => Assert.Empty(Heard(screen => UI.Live("a clock", () => screen.Wait(1))));

    [Fact]
    public void A_progress_that_stands_still_rests() => Assert.Equal(["working 40% Copy", "idle Copy", "working 40% Copy", "clear"], Heard(screen => UI.Progress("Copy", 10, task =>
    {
        task.Advance(4);
        screen.Wait(0.1);
        task.Pause();
        screen.Wait(0.1);
        task.Start();
        screen.Wait(0.1);
    })));

    [Fact]
    public void Of_two_at_once_the_first_one_says_it() => Assert.Equal(["working Load", "working 50% Copy", "clear"], Heard(screen =>
    {
        LiveStatus load = UI.Status("Load");
        UI.Progress("Copy", 2, copy =>
        {
            copy.Advance();
            screen.Wait(2);
            load.Ok();
            screen.Wait(2);
        });
    }));

    // ------------------------------------------------------------------ questions

    private static TestInputReader Keys(string text)
    {
        var keys = new TestInputReader();
        keys.SendText(text);
        keys.SendEnter();
        return keys;
    }

    [Fact]
    public void A_question_waits_and_then_the_work_goes_on() =>
        Assert.Equal(["working 40% Copy", "blocked question Name", "working 40% Copy", "clear"], Heard(screen => UI.Progress("Copy", 10, task =>
        {
            task.Advance(4);
            screen.Wait(0.1);
            Assert.Equal("Ann", new TextBox("Name", Keys("Ann")).Ask());
            screen.Wait(1);
        })));

    [Fact]
    public void A_password_and_something_dangerous_are_more_than_a_question()
    {
        Assert.Equal(["blocked auth Token", "clear"], Heard(_ => new PasswordBox("Token", Keys("secret")).Ask()));
        Assert.Equal(["blocked permission Delete all?", "clear"], Heard(_ => new Confirm("Delete all?", Keys("y")).Style(ConfirmStyles.Danger).Ask()));
        Assert.Equal(["blocked question Go on?", "clear"], Heard(_ => new Confirm("Go on?", Keys("y")).Ask()));
    }

    [Fact]
    public void A_form_is_one_question()
    {
        TestInputReader keys = Keys("Ann");
        keys.SendText("Leeds");
        keys.SendEnter();
        keys.SendEnter();
        Assert.Equal(["blocked question Order", "clear"], Heard(_ => new Form("Order", keys).Text("name", "Name").Text("town", "Town").Ask()));
    }

    [Fact]
    public void A_question_that_is_cancelled_waits_no_more()
    {
        var keys = new TestInputReader();
        keys.SendEscape();
        Assert.Equal(["blocked question Name", "clear"], Heard(_ => Assert.False(new TextBox("Name", keys).TryAsk(out string? _))));
    }

    [Fact]
    public void A_question_in_a_question_waits_first()
    {
        var keys = new TestInputReader();
        keys.SendKey(ConsoleKey.F2);
        keys.SendEnter();
        Assert.Equal(["blocked question Town", "clear", "blocked question Sure?", "clear", "blocked question Town", "clear"], Heard(_ =>
            new Select<string>("Town", keys).Items("London", "Leeds").On("f2", "Ask", _ => new Confirm("Sure?", Keys("y")).Ask()).Ask()));
    }

    // ------------------------------------------------------------------ who else has the terminal

    [Fact]
    public void Another_program_has_the_tab_for_itself() =>
        Assert.Equal(["working Load", "clear", "working In the pause", "clear", "working Load", "clear"], Heard(screen => UI.Status("Load", () =>
        {
            screen.Wait(2);
            using (UI.Pause()) UI.Status("In the pause", () => screen.Wait(2));
            screen.Wait(2);
        })));

    [Fact]
    public void A_window_says_only_what_it_asks() =>
        Assert.Equal(["working Load", "clear", "blocked question Name", "clear", "working Load", "clear"], Heard(screen => UI.Status("Load", () =>
        {
            screen.Wait(2);
            UI.FullScreen(window =>
            {
                window.Show("a window");
                new TextBox("Name", Keys("Ann")).Ask();
            });
            screen.Wait(2);
        })));

    [Fact]
    public void Ctrl_C_and_Ctrl_Z_in_the_middle_of_the_work() =>
        Assert.Equal(["working Load", "idle", "working Load", "clear", "working Load", "clear"], Heard(screen => UI.Status("Load", () =>
        {
            screen.Wait(2);
            screen.Stage!.Rescue();
            UI.Say("The files are safe");
            screen.Wait(2); // it goes on
            screen.Stage.Stop();
            screen.Wait(2);
            screen.Stage.Continue(stopped: true);
            screen.Wait(2);
        })));

    [Fact]
    public void Ctrl_C_before_the_first_picture_says_nothing_more() => Assert.Equal(["working Clean up", "clear"], Heard(screen =>
    {
        LiveStatus load = UI.Status("Load");
        screen.Stage!.Rescue();
        load.Dispose();
        UI.Status("Clean up", () => screen.Wait(0.1)); // something new, so it goes on
    }));

    // ------------------------------------------------------------------ how it went

    [Fact]
    public void An_error_of_one_part_is_an_error_of_all()
    {
        var screen = MemoryScreen.WithState();
        StateTeller teller = screen.Stage!.Teller!;
        screen.Run(() => UI.Status("Load", other =>
        {
            screen.Wait(0.1);
            UI.Progress("Copy", 10, copy =>
            {
                copy.Advance(4);
                screen.Wait(0.1);
                copy.Fail("no room");
            });
            other.Ok("Loaded");
        }));
        Assert.Equal(["working Load", "clear"], StateMessages.In(screen.Codes));
        Assert.Equal("error Copy: no room", New(teller.End(0, isTyped: true)));
    }

    [Theory]
    [InlineData(false, "done Saved 3 files")]
    [InlineData(true, "error No room")]
    public void The_line_at_the_end_is_the_last_word(bool fails, string expected)
    {
        var screen = MemoryScreen.WithState();
        StateTeller teller = screen.Stage!.Teller!;
        screen.Run(() => UI.Status("Save", status =>
        {
            screen.Wait(0.1);
            if (fails) status.Error("No room");
            else status.Ok("Saved 3 files");
        }));
        Assert.Equal(expected, New(teller.End(0, isTyped: true)));
    }

    /// <summary>The name of the last work says nothing about a mistake. What the program has said about it does.</summary>
    [Theory]
    [InlineData("message", 3, "error The disk is full")]
    [InlineData("message", 0, "done Clean up")]
    [InlineData("exception", 1, "error it broke")]
    [InlineData("before", 3, "error The disk is full")]
    [InlineData("nothing", 3, "error Clean up")]
    [InlineData("good end", 3, "error Save")]
    [InlineData("good end", 0, "done 3 files saved")]
    [InlineData("status", 1, "error Load: it broke")]
    [InlineData("time", 1, "error Count: it broke")]
    [InlineData("progress", 1, "error Copy: it broke")]
    [InlineData("two tasks", 0, "error Upload: no answer")]
    [InlineData("steps", 0, "error Build: it broke")]
    [InlineData("group", 0, "error Compile: exit code 1")]
    [InlineData("again", 3, "error No answer")]
    [InlineData("again", 0, "done Try again")]
    [InlineData("seen", 0, "")]
    [InlineData("stopped", 3, "error Clean up")]
    public void An_error_says_why(string kind, int code, string expected)
    {
        var screen = MemoryScreen.WithState();
        StateTeller teller = screen.Stage!.Teller!;
        void Do(string text, Action? work = null) => UI.Status(text, () =>
        {
            screen.Wait(0.1);
            work?.Invoke();
        });
        // Work that is over before its first picture is nothing that somebody has waited for.
        void Break()
        {
            screen.Wait(0.1);
            throw new InvalidOperationException("it broke");
        }

        // As a program does it: it shows the error that comes out of its work, and that one says less than the work.
        void Caught(Action work) => UI.Error(Assert.Throws<InvalidOperationException>(work));
        screen.Run(() =>
        {
            switch (kind)
            {
                case "message": Do("Clean up"); UI.Error($"The <b>disk</> is full"); break;
                case "exception": Do("Clean up"); Caught(Break); break;
                case "before": UI.Error("The disk is full"); Do("Clean up"); break;
                case "nothing": Do("Clean up"); break;
                case "good end": UI.Status("Save", status => { screen.Wait(0.1); status.Ok("3 files saved"); }); break;
                case "status": Caught(() => Do("Load", Break)); break;
                case "time": Caught(() => UI.Time("Count", Break)); break;
                case "progress": Caught(() => UI.Progress("Copy", 10, _ => Break())); break;
                case "two tasks":
                    UI.Progress(progress =>
                    {
                        progress.Add("Download", 10).Advance(10);
                        screen.Wait(0.1);
                        progress.Add("Upload", 10).Fail("no answer");
                    });
                    break;
                case "steps": Assert.False(new TaskList().Add("Restore", () => { }).Add("Build", Break).Run()); break;
                case "group": Assert.False(new TaskList().Group("Build", g => g.Add("Compile", step => { screen.Wait(0.1); step.Fail("exit code 1"); })).Run()); break;
                case "again": UI.Status("Load", status => { screen.Wait(0.1); status.Error("No answer"); }); Do("Try again"); break;
                case "seen":
                    UI.Error("The disk is full");
                    Do("Clean up");
                    teller.Say(this, Question("Go on?"));
                    teller.Answered(this, isHere: true);
                    break;
                case "stopped": UI.Error("The disk is full"); teller.Interrupt(); teller.GoOn(); Do("Clean up"); break;
            }
        });
        Assert.Equal(expected, New(teller.End(code, isTyped: true)));
    }

    // ------------------------------------------------------------------ where nothing is said

    [Fact]
    public void A_program_can_switch_it_off()
    {
        UI.TabProgress = false;
        Assert.Empty(Heard(screen => UI.Status("Load", () =>
        {
            screen.Wait(2);
            new TextBox("Name", Keys("Ann")).Ask();
        })));
        UI.TabProgress = true;
        Assert.Equal(["working Load", "clear"], Heard(screen => UI.Status("Load", () =>
        {
            screen.Wait(2);
            UI.TabProgress = false;
            screen.Wait(2);
        })));
    }

    [Fact]
    public void Without_movement_nothing_is_said()
    {
        bool plain = UI.Plain;
        UI.Plain = true;
        List<string> heard = Heard(screen => UI.Status("Load", () => screen.Wait(2)));
        UI.Plain = plain;
        Assert.Empty(heard);
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.Status("Load", () => pipe.Wait(2)));
        Assert.DoesNotContain("\e", pipe.Codes);
        var other = new MemoryScreen(40, 8); // it does not want to know it
        other.Run(() => UI.Status("Load", () => other.Wait(2)));
        Assert.Contains("\e]9;4;3", other.Codes);
        Assert.Empty(StateMessages.In(other.Codes));
    }

    // ------------------------------------------------------------------ the own shell of a program

    [Fact]
    public void A_shell_rests_and_says_how_the_last_command_went()
    {
        UiCommandBase app = UI.App("shop", "Manages a small shop")
            .Command("load", "Loads all", c => c.Do(() => UI.Status("Load", () => UI.Output.Clock.GetTimestamp())))
            .Command("work", "Works", c => c.Option("code", "The exit code", 0).Do(code =>
            {
                UI.Status("Work", () => ((MemoryScreen)UI.Output).Wait(0.1));
                return code;
            }))
            .Command("fail", "Fails", c => c.Do(() =>
            {
                UI.Status("Look for the town", () => ((MemoryScreen)UI.Output).Wait(0.1));
                throw new UiAppException("There is no such town.");
            }))
            .Shell();
        UiKeys keys = new UiKeys(new MemoryOutput(60, 12, interactive: true), null)
            .Type("work").Enter().Type("work --code 3").Enter().Type("fail").Enter().Type("load").Enter().Type("exit").Enter();
        Assert.Equal([
            "idle", "clear",
            "working Work", "clear", "done Work", "clear",
            "working Work", "clear", "error Work", "clear",
            "working Look for the town", "clear", "error There is no such town.", "clear",
            "idle", "clear"], Heard(screen => UI.RunIn(screen, screen, keys, () => app.Run([]))));
    }

    // ------------------------------------------------------------------ which terminals

    [Theory]
    [InlineData("TERM_PROGRAM", "iTerm.app", true)]
    [InlineData("TERM_PROGRAM", "ghostty", true)]
    [InlineData("LC_TERMINAL", "iTerm2", true)]
    [InlineData("KITTY_WINDOW_ID", "1", true)]
    [InlineData("TERM", "xterm-kitty", true)]
    [InlineData("TERM", "xterm-ghostty", true)]
    [InlineData("TERM_PROGRAM", "Apple_Terminal", false)]
    [InlineData("TERM_PROGRAM", "vscode", false)]
    [InlineData("TERM", "dumb", false)]
    public void These_terminals_are_known(string variable, string value, bool expected)
    {
        using (new Variables((variable, value))) Assert.Equal(expected, TerminalDetection.WantsState());
        using (new Variables((variable, value), ("TMUX", "/tmp/tmux"))) Assert.False(TerminalDetection.WantsState());
        using (new Variables((variable, value), ("CI", "true"), ("GITHUB_ACTIONS", "true"))) Assert.False(TerminalDetection.WantsState());
    }

    [Theory]
    [InlineData("\e]11;rgb:1e1e/1e1e/2e2e\e\\\e]7501;?\e\\\e[?62;c", true, true)]
    [InlineData("\e]7501;?:states=idle,working,done:kinds=question\a\e[?62;c", true, true)]
    [InlineData("\e]11;rgb:1e1e/1e1e/2e2e\e\\\e[?62;c", false, true)]
    [InlineData("\e]75010;?\e\\\e[?62;c", false, true)]
    [InlineData("", false, false)]
    public void The_terminal_says_whether_it_wants_to_know_it(string answer, bool wants, bool complete)
    {
        TerminalAnswers answers = TerminalAnswers.Read(System.Text.Encoding.ASCII.GetBytes(answer), out byte[] typed);
        Assert.Equal((wants, complete), (answers.State, answers.Complete));
        Assert.Empty(typed);
    }
}
