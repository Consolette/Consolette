using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Another program gets the terminal for a while: <c>using (UI.Pause())</c>. The real terminal is in tests/terminal/pause_check.py.</summary>
public sealed class PauseTests
{
    /// <summary>A program with a window, in a terminal whose clock the test moves.</summary>
    private static MemoryScreen Window(Action<MemoryScreen, UiScreen> work)
    {
        var memory = new MemoryScreen(40, 8);
        memory.Run(() =>
        {
            UI.Say("before");
            UI.FullScreen(screen =>
            {
                screen.Show("the window");
                work(memory, screen);
            });
            UI.Say("after");
        });
        return memory;
    }

    // ------------------------------------------------------------------ a window

    [Fact]
    public void A_window_goes_away_and_comes_back()
    {
        MemoryScreen memory = Window((memory, _) =>
        {
            UI.Say("printed in the window");
            Film.Shows("the window", memory);
            using (UI.Pause())
            {
                Film.Shows("before\nprinted in the window", memory);
                Assert.True(memory.CursorVisible);
                UI.Say("printed in the pause");
                Film.Shows("before\nprinted in the window\nprinted in the pause", memory);
            }

            Film.Shows("the window", memory);
            Assert.False(memory.CursorVisible);
            UI.Say("printed later");
            Film.Shows("the window", memory);
        });
        Film.Shows("before\nprinted in the window\nprinted in the pause\nprinted later\nafter", memory);
    }

    [Fact]
    public void For_the_code_in_a_pause_there_is_no_window()
    {
        MemoryScreen memory = Window((memory, screen) =>
        {
            using (screen.Pause())
            {
                UI.Status("Working", () =>
                {
                    memory.Wait(0.2);
                    Assert.Matches("^before\n[⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏] Working$", memory.Text);
                    UI.Say("above the work");
                    memory.Wait(0.2);
                    Assert.Matches("^before\nabove the work\n[⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏] Working$", memory.Text);
                });
                Film.Shows("before\nabove the work\n✓ Working  0.4 s", memory);
                UI.FullScreen(other =>
                {
                    other.Show("a window in the pause");
                    Film.Shows("a window in the pause", memory);
                });
                Film.Shows("before\nabove the work\n✓ Working  0.4 s", memory);
                UI.Toast("a message is one line");
            }

            Film.Shows("the window", memory);
        });
        Film.Shows("before\nabove the work\n✓ Working  0.4 s\n✓ a message is one line\nafter", memory);
    }

    [Fact]
    public void Windows_that_lie_on_each_other_all_go_away_and_come_back()
    {
        MemoryScreen memory = Window((memory, _) =>
        {
            UI.FullScreen(inner =>
            {
                inner.Show("the inner window");
                using (UI.Pause()) Film.Shows("before", memory);
                Film.Shows("the inner window", memory);
            });
            Film.Shows("the window", memory);
        });
        Film.Shows("before\nafter", memory);
    }

    [Fact]
    public void A_pause_in_a_pause_ends_with_the_first_one()
    {
        MemoryScreen memory = Window((memory, screen) =>
        {
            using (UI.Pause())
            {
                using (UI.Pause()) UI.Say("inner");
                using (screen.Pause()) UI.Say("again");
                Film.Shows("before\ninner\nagain", memory);
                UI.Status("Working", () =>
                {
                    memory.Wait(0.1);
                    using (UI.Pause()) Film.Shows("before\ninner\nagain", memory);
                    memory.Wait(0.1);
                    Assert.Contains("Working", memory.Text);
                });
            }

            Film.Shows("the window", memory);
        });
        Film.Shows("before\ninner\nagain\n✓ Working  0.2 s\nafter", memory);
    }

    [Fact]
    public void After_an_exception_in_the_pause_everything_is_there()
    {
        MemoryScreen memory = Window((memory, _) =>
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                using (UI.Pause()) Fail();
            });
            Film.Shows("the window", memory);
        });
        Film.Shows("before\nafter", memory);

        static void Fail() => throw new InvalidOperationException();
    }

    [Fact]
    public void The_result_can_be_disposed_twice() => Window((memory, _) =>
    {
        IDisposable first = UI.Pause();
        first.Dispose();
        using (UI.Pause())
        {
            first.Dispose();
            Film.Shows("before", memory);
        }

        Film.Shows("the window", memory);
    });

    // ------------------------------------------------------------------ what moves

    [Fact]
    public void What_moves_goes_away_and_comes_back()
    {
        var memory = new MemoryScreen(40, 8);
        memory.Run(() => UI.Progress(progress =>
        {
            ProgressTask copy = progress.Add("Copy", 4);
            copy.Advance();
            memory.Wait(0.1);
            Assert.Contains("Copy", memory.Text);
            using (UI.Pause())
            {
                Film.Shows("", memory);
                Assert.True(memory.CursorVisible);
                copy.Advance();
                UI.Say("from another program");
                UI.Status("Another work", () =>
                {
                    memory.Wait(0.2);
                    Assert.Contains("Another work", memory.Text);
                    Assert.DoesNotContain("Copy", memory.Text);
                });
                Film.Shows("from another program\n✓ Another work  0.2 s", memory);
            }

            memory.Wait(0.1);
            Assert.StartsWith("from another program\n✓ Another work  0.2 s\n", memory.Text);
            Assert.Contains("Copy", memory.Text);
            Assert.Contains("50%", memory.Text);
        }));
    }

    [Fact]
    public void Without_a_terminal_nothing_happens() => Assert.Equal("one\ntwo\nthree\n", UI.Capture(() =>
    {
        UI.Say("one");
        using (UI.Pause()) UI.Say("two");
        UI.Say("three");
    }));

    [Fact]
    public void A_guide_goes_on_after_it()
    {
        var memory = new MemoryScreen(40, 8);
        memory.Run(() => UI.Guide("Create", guide =>
        {
            guide.Say("one");
            using (UI.Pause()) UI.Say("two");
            guide.End("three");
        }));
        Film.Shows("╭ Create\n│\n│ one\n│ two\n│\n╰ three", memory);
    }

    // ------------------------------------------------------------------ short messages

    [Fact]
    public void The_time_of_a_message_stands_still_while_a_window_is_away() => Window((memory, screen) =>
    {
        screen.Toast(new Toast("Saved").Stays(TimeSpan.FromSeconds(3)));
        memory.Wait(2);
        using (UI.Pause())
        {
            memory.Wait(60);
            Task.Run(() => screen.Toast(new Toast("Sent").Stays(TimeSpan.FromSeconds(3)))).Wait();
            memory.Wait(60);
            Film.Shows("before", memory);
        }

        Assert.Contains("Saved", memory.Text);
        Assert.Contains("Sent", memory.Text);
        memory.Wait(1.5);
        Assert.DoesNotContain("Saved", memory.Text);
        Assert.Contains("Sent", memory.Text);
        memory.Wait(2);
        Film.Shows("the window", memory);
    });

    [Fact]
    public void The_time_of_a_message_stands_still_while_a_moving_picture_is_away()
    {
        var memory = new MemoryScreen(40, 8);
        memory.Run(() => UI.Live("picture", () =>
        {
            UI.Toast(new Toast("Saved").Stays(TimeSpan.FromSeconds(3)));
            memory.Wait(2);
            using (UI.Pause()) memory.Wait(60);
            memory.Wait(0.2);
            Assert.Contains("Saved", memory.Text);
            memory.Wait(1.5);
            Film.Shows("picture", memory);
        }));
    }

    // ------------------------------------------------------------------ others

    [Fact]
    public async Task What_others_write_and_ask_waits_for_the_end_of_the_pause()
    {
        using var person = new RemotePerson();
        using ManualResetEventSlim go = new(), done = new(), end = new();
        string name = "";
        Task program = person.Runs(() =>
        {
            Task other = Task.Run(() =>
            {
                go.Wait();
                UI.Ok("written by another thread");
                done.Set();
                name = UI.Ask("Name");
            });
            UI.FullScreen(() => "the window", keys => keys.On("p", "pause", () =>
            {
                using (UI.Pause())
                {
                    UI.Say("in the pause");
                    go.Set();
                    end.Wait();
                }
            }));
            other.Wait();
        });
        person.Sees("the window").Types("p").Sees("in the pause");
        done.Wait();
        await Task.Delay(150);
        Assert.Equal("in the pause", person.Text);
        end.Set();
        person.Sees("the window").Sees("? Name").Types("Ann\r").Misses("? Name").Types("q");
        await program;
        Assert.Equal("Ann", name);
        Assert.Equal("in the pause\n✓ written by another thread", person.End());
    }

    [Fact]
    public async Task A_question_in_the_pause_gets_its_answer_on_the_normal_screen()
    {
        using var person = new RemotePerson();
        string name = "";
        Task program = person.Runs(() => UI.FullScreen(() => $"the window of {name}", keys => keys.On("a", "ask", () =>
        {
            using (UI.Pause()) name = UI.Ask("Name");
        })));
        person.Sees("the window of").Types("a").Sees("? Name");
        Assert.DoesNotContain("the window", person.Text);
        person.Types("Ann\r").Sees("the window of Ann").Types("q");
        await program;
        Assert.Equal("✓ Name  Ann", person.End());
    }

    [Fact]
    public async Task A_pause_that_nobody_ends_is_over_with_the_key_that_began_it()
    {
        using var person = new RemotePerson();
        int pressed = 0;
        Task program = person.Runs(() => UI.FullScreen(() => $"pressed {pressed} times", keys => keys.On("p", "pause", () =>
        {
            UI.Pause();
            pressed++;
            UI.Say($"pause {pressed}");
        })));
        person.Sees("pressed 0").Types("p").Sees("pressed 1").Types("p").Sees("pressed 2").Types("q");
        await program;
        Assert.Equal("pause 1\npause 2", person.End());
    }

    [Fact]
    public async Task A_window_with_await_gives_the_terminal_away_too()
    {
        using var person = new RemotePerson();
        using var end = new SemaphoreSlim(0);
        Task program = person.Runs(() => UI.FullScreen(async screen =>
        {
            screen.Show("the window");
            await screen.ReadKeyAsync();
            using (screen.Pause())
            {
                UI.Say("in the pause");
                await end.WaitAsync();
                UI.Say("still in the pause");
            }

            screen.Show("the window is back");
            await screen.ReadKeyAsync();
        }).Wait());
        person.Sees("the window").Types("p").Sees("in the pause");
        Assert.Equal("in the pause", person.Text);
        end.Release();
        person.Sees("the window is back").Types("q");
        await program;
        Assert.Equal("in the pause\nstill in the pause", person.End());
    }

    [Fact]
    public void In_a_test_the_picture_is_there_again()
    {
        Recording shown = UI.Test(() => UI.FullScreen(() => "the window", keys => keys.On("p", "pause", () =>
        {
            using (UI.Pause()) UI.Say("in the pause");
        })), keys => keys.See("the window").Type("p").See("the window").Type("q"), 40, 6);
        Assert.Equal("in the pause", shown.Text);
        Assert.Contains("the window", shown.FullScreen!.Text);
    }
}
