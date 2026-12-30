using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>At any time exactly one question or window has the keys, whoever asks from whichever thread.</summary>
public sealed class KeyTurnTests
{
    private const string Right = "\e[C", Down = "\e[B", Escape = "\e", CtrlD = "\x04";

    // ------------------------------------------------------------------ two questions

    [Fact]
    public async Task Two_questions_at_the_same_time_come_one_after_the_other()
    {
        using var person = new RemotePerson();
        string first = "", second = "";
        Task program = person.Runs(() =>
        {
            Task one = Task.Run(() => first = UI.Ask("First"));
            person.Sees("? First");
            Task two = Task.Run(() => second = UI.Ask("Second"));
            Task.WaitAll(one, two);
        });
        person.Sees("? First").Types("a");
        await Task.Delay(150);
        Assert.DoesNotContain("Second", person.Text);
        person.Types("bc\r").Sees("? Second").Types("def\r");
        await program;
        Assert.Equal(("abc", "def"), (first, second));
        Assert.Equal("✓ First  abc\n✓ Second  def", person.End());
    }

    [Fact]
    public async Task Many_questions_at_the_same_time_all_get_their_own_answer()
    {
        using var person = new RemotePerson(60, 20);
        string[] answers = new string[5];
        Task program = person.Runs(() => Task.WaitAll([.. Enumerable.Range(0, 5).Select(async i => answers[i] = await new TextBox($"Question {i}").AskAsync())]));
        for (int i = 0; i < 5; i++)
        {
            person.Sees("? Question");
            string open = person.Rows.First(row => row.StartsWith("? Question", StringComparison.Ordinal))[11..12];
            person.Types($"answer {open}\r").Sees($"✓ Question {open}  answer {open}");
        }

        await program;
        Assert.Equal(["answer 0", "answer 1", "answer 2", "answer 3", "answer 4"], answers);
    }

    [Fact]
    public async Task Steps_that_run_together_ask_one_after_the_other()
    {
        using var person = new RemotePerson(60, 14);
        bool files = false, server = false;
        using var one = new ManualResetEventSlim();
        Task program = person.Runs(() => new TaskList().Together()
            .Add("one", () => files = UI.Confirm("Delete the old files?"))
            .Add("two", () =>
            {
                one.Wait();
                server = UI.Confirm("Restart the server?");
            }).Run());
        person.Sees("? Delete the old files?");
        one.Set();
        await Task.Delay(100);
        person.Types("y").Sees("✓ Delete the old files?  Yes").Sees("? Restart the server?").Types("n");
        await program;
        Assert.Equal((true, false), (files, server));
        string text = person.End();
        Assert.Contains("✓ Restart the server?  No", text);
        Assert.DoesNotContain("? Restart the server? [", text);
    }

    [Fact]
    public async Task Ctrl_C_also_ends_what_waits_for_the_keys()
    {
        using var person = new RemotePerson();
        Task program = person.Runs(() =>
        {
            Task first = Task.Run(() => UI.Ask("First"));
            person.Sees("? First");
            using KeyTurn second = KeyTurn.AskForWindow(UiScreen.KeysOf(UI.Output));
            Assert.False(second.Enter());
            person.Types("\x03");
            Assert.Throws<OperationCanceledException>(() => first.GetAwaiter().GetResult());
            Assert.Throws<OperationCanceledException>(() => second.Enter());
        });
        await program;
        Assert.Equal("✗ First  cancelled", person.End());
    }

    [Fact]
    public async Task A_question_that_waits_can_be_stopped()
    {
        using var person = new RemotePerson();
        using var stop = new CancellationTokenSource();
        Task program = person.Runs(() =>
        {
            Task one = Task.Run(() => UI.Ask("First"));
            person.Sees("? First");
            Task two = Task.Run(() => new TextBox("Second").Ask(stop.Token));
            stop.CancelAfter(50);
            Assert.ThrowsAny<OperationCanceledException>(() => two.GetAwaiter().GetResult());
            person.Types("x\r");
            one.Wait();
            Assert.Equal("y", UI.Ask("Third"));
        });
        person.Sees("? Third").Types("y\r");
        await program;
        Assert.Equal("✓ First  x\n✓ Third  y", person.End());
    }

    // ------------------------------------------------------------------ one inside the other

    [Fact]
    public async Task A_check_can_ask_and_the_question_around_it_comes_back()
    {
        using var person = new RemotePerson(60);
        string name = "";
        Task program = person.Runs(() => name = new TextBox("Name").Validate(typed => UI.Confirm($"Is {typed} right?") ? null : "Then again").Ask());
        person.Sees("? Name").Types("Ann\r").Sees("? Is Ann right?").Misses("? Name").Types("n").Sees("Then again").Sees("? Name");
        person.Types("!").Sees("? Is Ann! right?").Types("y").Misses("Then again").Sees("? Name"); // after a mistake every key is checked
        person.Types("\r").Sees("? Is Ann! right?").Types("y");
        await program;
        Assert.Equal("Ann!", name);
        Assert.Equal("✓ Is Ann right?  No\n✓ Is Ann! right?  Yes\n✓ Is Ann! right?  Yes\n✓ Name  Ann!", person.End());
    }

    [Fact]
    public async Task A_slow_check_can_ask_and_Esc_goes_back_to_the_question()
    {
        using var person = new RemotePerson(60);
        string name = "";
        Task program = person.Runs(() => name = new TextBox("Name").ValidateAsync(async typed =>
        {
            await Task.Delay(20);
            return UI.Confirm($"Is {typed} right?") ? null : "Then again";
        }).Ask());
        person.Sees("? Name").Types("Ann\r").Sees("? Is Ann right?").Misses("? Name").Types(Escape).Sees("The check was cancelled").Sees("? Name");
        person.Types("!\r").Sees("? Is Ann! right?").Types("y");
        await program;
        Assert.Equal("Ann!", name);
        Assert.EndsWith("✓ Is Ann! right?  Yes\n✓ Name  Ann!", person.End());
    }

    [Fact]
    public async Task Work_that_a_key_starts_can_ask_later()
    {
        using var person = new RemotePerson(60);
        string taken = "", dropped = "";
        Task late = Task.CompletedTask;
        Task program = person.Runs(() => taken = new Select<string>("City").Items("London", "Leeds").On("Ctrl+D", "drop", (_, city) => late = Task.Run(() =>
        {
            Thread.Sleep(100);
            dropped = UI.Confirm($"Drop {city}?") ? city : "nothing";
        })).Ask());
        person.Sees("Leeds").Types(CtrlD).Sees("? Drop London?").Misses("? City").Types("y").Sees("? City").Types(Down + "\r");
        await program;
        await late;
        Assert.Equal(("Leeds", "London"), (taken, dropped));
        Assert.Equal("✓ Drop London?  Yes\n✓ City  Leeds", person.End());
    }

    // ------------------------------------------------------------------ Esc goes one step back

    [Fact]
    public async Task Esc_in_a_question_of_an_own_key_goes_back_to_the_list()
    {
        using var person = new RemotePerson(60);
        string taken = "";
        Task program = person.Runs(() => taken = new Select<string>("Todo").Items("a", "b").On("Ctrl+N", "new", list => { _ = UI.Ask("Text"); }).Ask());
        person.Sees("? Todo").Types("\x0e").Sees("? Text").Types(Escape).Sees("✗ Text  cancelled").Sees("? Todo").Types(Down + "\r");
        await program;
        Assert.Equal("b", taken);
    }

    [Fact]
    public async Task Ctrl_C_in_a_question_of_an_own_key_ends_the_list_too()
    {
        using var person = new RemotePerson(60);
        Task program = person.Runs(() => new Select<string>("Todo").Items("a", "b").On("Ctrl+N", "new", list => { _ = UI.Ask("Text"); }).Ask());
        person.Sees("? Todo").Types("\x0e").Sees("? Text").Types("\x03");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => program);
    }

    [Fact]
    public async Task Esc_in_a_question_of_a_window_goes_back_to_the_window()
    {
        using var person = new RemotePerson(60);
        var items = new List<string>();
        Task program = person.Runs(() => UI.FullScreen(() => new Pane($"{items.Count} items").Title("Shop").Expand(), keys => keys
            .On("a", "add", () => items.Add(UI.Ask("Text")))
            .On("l", "add later", async () =>
            {
                await Task.Delay(20);
                items.Add(await new TextBox("Late").AskAsync());
            })));
        person.Sees("0 items").Types("a").Sees("? Text").Types(Escape).Misses("Text").Types("a").Sees("? Text").Types("x\r").Sees("1 items");
        person.Types("l").Sees("? Late").Types(Escape).Misses("Late").Sees("l add later").Types("l").Sees("? Late").Types("y\r").Sees("2 items").Types("q");
        await program;
        Assert.Equal(["x", "y"], items);
    }

    // ------------------------------------------------------------------ on a window

    [Fact]
    public async Task A_question_of_another_thread_gets_all_keys_of_a_window()
    {
        using var person = new RemotePerson(60, 14);
        var got = new List<ConsoleKey>();
        string answer = "";
        Task asks = Task.CompletedTask;
        Task program = person.Runs(() => UI.FullScreen(screen =>
        {
            ConsoleKeyInfo key;
            do
            {
                screen.Show(new Pane("The picture").Expand());
                key = screen.ReadKey();
                got.Add(key.Key);
                if (key.Key == ConsoleKey.D) asks = Task.Run(() => answer = new Dialog("Which one?").Button("One").Button("Two").Button("Three").Button("Four").Button("Five").Ask());
            }
            while (key.Key != ConsoleKey.Q);
        }));
        person.Sees("The picture").Types("d").Sees("Which one?");
        foreach (string key in Enumerable.Repeat(Right, 4)) person.Types(key);
        person.Types("\r").Misses("Which one?").Types("q");
        await program;
        await asks;
        Assert.Equal("Five", answer);
        Assert.Equal([ConsoleKey.D, ConsoleKey.Q], got);
    }

    [Fact]
    public async Task A_question_after_the_first_await_of_a_key_gets_all_keys()
    {
        using var person = new RemotePerson(60, 14);
        string answer = "-";
        Task program = person.Runs(() => UI.FullScreen(new Pane("Servers").Expand(), keys => keys.On("d", "deploy", async () =>
        {
            await Task.Delay(30);
            answer = new Dialog("Which one?").Button("One").Button("Two").Button("Three").Button("Four").Ask() ?? "";
        })));
        person.Sees("Servers").Types("d").Sees("Which one?").Types(Right).Types(Right).Types(Right).Types("\r").Misses("Which one?").Sees("d deploy");
        Assert.Equal("Four", answer);
        person.Types("d").Sees("Which one?").Types(Escape).Misses("Which one?").Sees("Servers").Types("q");
        await program;
    }

    [Fact]
    public async Task A_thread_from_before_the_window_can_ask_on_it()
    {
        using var person = new RemotePerson(60, 14);
        using var go = new ManualResetEventSlim();
        string name = "";
        Task program = person.Runs(() =>
        {
            Task early = Task.Run(() =>
            {
                go.Wait();
                name = UI.Ask("Name");
                UI.Toast("Saved " + name);
            });
            UI.FullScreen(new Pane("Servers").Title("Shop").Expand(), keys => keys.On("d", "deploy", static () => { }));
            early.Wait();
        });
        person.Sees("Servers").Sees("d deploy");
        go.Set();
        person.Sees("? Name").Types("dq\r").Misses("? Name").Sees("Saved dq").Sees("Shop").Types("q");
        await program;
        Assert.Equal("dq", name);
    }

    [Fact]
    public async Task A_question_of_a_key_lies_on_the_last_rows_and_the_picture_is_whole_again()
    {
        using var person = new RemotePerson(60, 12);
        int deleted = 0;
        Task program = person.Runs(() => UI.FullScreen(() => new Pane("Items").Title("Shop").Expand(), keys => keys.On("c", "confirm", () => deleted += UI.Confirm("Delete it?") ? 1 : 0)));
        string before = person.Sees("q close").Text;
        person.Types("c").Sees("? Delete it?");
        string[] rows = person.Rows;
        Assert.StartsWith("╭─ Shop ─", rows[0]);
        Assert.Contains("Items", rows[1]);
        Assert.Equal(new string('─', 60), rows[10]);
        Assert.Equal(" ? Delete it? [y/N]", rows[11]);
        person.Types("y").Sees("q close");
        Assert.Equal(before, person.Text);
        person.Types("q");
        await program;
        Assert.Equal(1, deleted);
    }

    [Fact]
    public async Task A_question_of_a_key_of_a_grid_keeps_the_picture_whole()
    {
        using var person = new RemotePerson(60, 12);
        string taken = "";
        Task program = person.Runs(() => taken = new DataGrid<string>("Which", ["a", "b"]).On("Ctrl+D", "delete", (grid, item) =>
        {
            if (UI.Confirm($"Really delete {item}?")) grid.Remove(item);
        }).Ask());
        person.Sees("Ctrl+D delete").Types(CtrlD).Sees("? Really delete a?");
        string[] rows = person.Rows;
        Assert.StartsWith("? Which", rows[0]);
        Assert.Equal(" ? Really delete a? [y/N]", rows[11]);
        person.Types("y").Sees("Ctrl+D delete").Misses("❯ a").Sees("❯ b").Types("\r");
        await program;
        Assert.Equal("b", taken);
    }

    [Fact]
    public async Task Work_of_a_key_of_a_grid_can_ask_after_an_await()
    {
        using var person = new RemotePerson(60, 12);
        bool sure = false;
        Task program = person.Runs(() => new DataGrid<string>("Which", ["a", "b"]).On("Ctrl+R", "restart", async (_, item) =>
        {
            await Task.Delay(20);
            sure = UI.Confirm($"Restart {item}?");
        }).Ask());
        person.Sees("Ctrl+R restart").Types("\x12").Sees("? Restart a?").Types("y").Misses("? Restart a?").Types("\r");
        await program;
        Assert.True(sure);
    }

    [Fact]
    public async Task A_list_in_a_window_can_ask_after_an_await()
    {
        using var person = new RemotePerson(60, 12);
        bool sure = false;
        Select<string> list = new Select<string>("Which").Items("a", "b").On("Ctrl+R", "restart", async (_, item) =>
        {
            await Task.Delay(20);
            sure = UI.Confirm($"Restart {item}?");
        });
        Task program = person.Runs(() => UI.FullScreen(list, keys => keys.On("F5", "reload", static () => { })));
        person.Sees("F5 reload").Types("\x12").Sees("? Restart a?").Types("y").Misses("? Restart a?").Types("q");
        person.Types(Escape);
        await program;
        Assert.True(sure);
    }

    [Fact]
    public async Task A_second_window_lies_on_the_first_one()
    {
        using var person = new RemotePerson(60, 12);
        Task program = person.Runs(() =>
        {
            using var go = new ManualResetEventSlim();
            Task early = Task.Run(() =>
            {
                go.Wait();
                UI.FullScreen(new Pane("The upper one").Expand());
            });
            UI.FullScreen(new Pane("The lower one").Expand(), keys => keys.On("o", "open", go.Set));
            early.Wait();
        });
        person.Sees("The lower one").Types("o").Sees("The upper one").Types("o").Types("q").Sees("The lower one").Types("q");
        await program;
        Assert.Equal("", person.End());
    }

    [Fact]
    public async Task The_lower_window_is_there_at_once_also_when_the_code_of_its_key_goes_on()
    {
        using var person = new RemotePerson(60, 12);
        using var go = new ManualResetEventSlim();
        Task program = person.Runs(() => UI.FullScreen(new Pane("The lower one").Expand(), keys => keys.On("o", "open", () =>
        {
            UI.FullScreen(new Pane("The upper one").Expand());
            go.Wait();
        })));
        person.Sees("The lower one").Types("o").Sees("The upper one").Types("q").Sees("The lower one");
        go.Set();
        person.Types("q");
        await program;
        Assert.Equal("", person.End());
    }

    // ------------------------------------------------------------------ text of others

    [Fact]
    public async Task Text_of_other_threads_waits_for_the_end_of_a_window()
    {
        using var person = new RemotePerson(60, 12);
        using ManualResetEventSlim go = new(), done = new();
        Task program = person.Runs(() =>
        {
            UI.Ok("start");
            Task early = Task.Run(() =>
            {
                go.Wait();
                for (int i = 1; i <= 3; i++) UI.Ok($"tick {i}");
                UI.Say("plain text");
                done.Set();
            });
            UI.FullScreen(new Pane("Hello").Expand());
            early.Wait();
            UI.Ok("end");
        });
        string before = person.Sees("Hello").Sees("╰").Text;
        go.Set();
        done.Wait();
        await Task.Delay(150);
        Assert.Equal(before, person.Text);
        person.Types("q");
        await program;
        Assert.Equal("✓ start\n✓ tick 1\n✓ tick 2\n✓ tick 3\nplain text\n✓ end", person.End());
    }

    [Fact]
    public async Task What_moves_behind_a_window_does_not_touch_it()
    {
        using var person = new RemotePerson(60, 12);
        using ManualResetEventSlim go = new(), done = new();
        Task program = person.Runs(() =>
        {
            Task early = Task.Run(() =>
            {
                go.Wait();
                UI.Progress("Copying", 4, task =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Thread.Sleep(80);
                        task.Advance();
                    }
                });
                done.Set();
            });
            UI.FullScreen(new Pane("Hello").Expand());
            early.Wait();
        });
        string before = person.Sees("Hello").Sees("╰").Text;
        go.Set();
        while (!done.Wait(20)) Assert.Equal(before, person.Text);
        Assert.Equal(before, person.Text);
        person.Types("q");
        await program;
        Assert.StartsWith("✓ Copying", person.End());
    }

    [Fact]
    public async Task Text_of_a_window_on_a_window_is_not_lost()
    {
        using var person = new RemotePerson(60, 12);
        Task program = person.Runs(() => UI.FullScreen(new Pane("The lower one").Expand(), keys => keys.On("o", "open", () =>
        {
            UI.FullScreen(new Pane("The upper one").Expand(), inner => inner.On("s", "say", () => UI.Ok("said")));
        })));
        person.Sees("The lower one").Types("o").Sees("The upper one").Types("s").Types("q").Sees("The lower one");
        Assert.DoesNotContain("said", person.Text);
        person.Types("q");
        await program;
        Assert.Equal("✓ said", person.End());
    }

    [Fact]
    public void Text_before_the_first_picture_comes_once()
    {
        Recording shown = UI.Test(() => UI.FullScreen(screen =>
        {
            UI.Say("early");
            UI.Ok("a line");
            screen.Show("picture");
            screen.ReadKey();
        }), keys => keys.Type("x"));
        Assert.Equal("early\n✓ a line", shown.Text);
    }

    [Fact]
    public async Task A_guide_of_a_key_does_not_write_into_the_picture()
    {
        using var person = new RemotePerson(60, 12);
        string name = "";
        Task program = person.Runs(() => UI.FullScreen(() => new Pane("Items").Title("Shop").Expand(), keys => keys.On("n", "new", () => UI.Guide("Create", guide => name = guide.Ask("Name")))));
        string before = person.Sees("q close").Text;
        person.Types("n").Sees("Name");
        Assert.StartsWith("╭─ Shop ─", person.Rows[0]);
        person.Types("Ann\r").Sees("q close");
        Assert.Equal(before, person.Text);
        person.Types("q");
        await program;
        Assert.Equal("Ann", name);
        Assert.Contains("Create", person.End());
    }

    // ------------------------------------------------------------------ the end

    [Fact]
    public async Task Ctrl_C_over_a_connection_stops_long_work()
    {
        using var person = new RemotePerson();
        bool ended = true, stopped = false;
        Task program = person.Runs(() =>
        {
            ended = UI.FullScreen(async screen =>
            {
                screen.Show("Loading");
                stopped = !await Slept(screen.Stopped);
            }).GetAwaiter().GetResult();
            Assert.Equal("Ann", UI.Ask("Name")); // the Ctrl+C is not for this one
        });
        person.Sees("Loading").Types("x\x03").Sees("? Name").Types("Ann\r");
        await program;
        Assert.Equal((false, true), (ended, stopped));
    }

    [Fact]
    public async Task The_end_of_a_connection_stops_long_work()
    {
        using var person = new RemotePerson();
        bool stopped = false;
        Task program = person.Runs(() => UI.FullScreen(async screen =>
        {
            screen.Show("Loading");
            stopped = !await Slept(screen.Stopped);
        }).GetAwaiter().GetResult());
        person.Sees("Loading").HangsUp();
        await program;
        Assert.True(stopped);
    }

    /// <summary>False when the token has ended the sleep.</summary>
    private static async Task<bool> Slept(CancellationToken stop)
    {
        try
        {
            await Task.Delay(20_000, stop);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(Timeout.Infinite)]
    public async Task A_pager_ends_after_q_also_when_its_source_knows_no_token(int pause)
    {
        using var person = new RemotePerson();
        bool closed = false;
        var ended = new TaskCompletionSource();
        async IAsyncEnumerable<string> Lines()
        {
            try
            {
                for (int i = 0; ; i++)
                {
                    yield return $"line {i}";
                    await Task.Delay(pause);
                }
            }
            finally
            {
                ended.SetResult();
            }
        }

        Task program = person.Runs(() =>
        {
            UI.Pager("Log", Lines()).GetAwaiter().GetResult();
            closed = true;
        });
        person.Sees("line 0").Types("q");
        await program.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(closed);
        if (pause > 0) await ended.Task.WaitAsync(TimeSpan.FromSeconds(10)); // the source is closed too
    }
}
