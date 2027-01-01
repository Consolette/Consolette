using System.Diagnostics;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>The time in a test and in a film. In a test it only passes where the test waits, and at once.</summary>
public sealed class PassingTimeTests
{
    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    private static void Hides(Recording window, string text) => Assert.DoesNotContain(text, window.Text);

    [Fact]
    public void A_clock_goes_on_while_the_test_waits() => UI.Test(() =>
    {
        var clock = new TimeCounter("Work");
        UI.FullScreen(() => clock);
    }, keys => keys.See("0.0 s").Wait(3).See("3.0 s").Wait(60).See("1:03").Type("q"));

    [Fact]
    public void A_short_message_goes_away_when_its_time_is_over() => UI.Test(
        () => UI.FullScreen(() => "Page", own => own.On("s", "save", () => UI.Toast(new Toast("Saved").Stays(Seconds(3))))),
        keys => keys.Type("s").See("Saved").Wait(2).See("Saved").Wait(2).Look(window => Hides(window, "Saved")).See("Page").Type("q"));

    [Fact]
    public void Without_a_wait_no_time_passes_however_slow_the_computer_is() => UI.Test(
        () => UI.FullScreen(() => "Page", own => own.On("s", "save", () => UI.Toast(new Toast("Saved").Stays(Seconds(0.05))))),
        keys => keys.Type("s").Look(_ => Thread.Sleep(400)).See("Saved").Wait(0.1).Look(window => Hides(window, "Saved")).Type("q"));

    [Fact]
    public void A_time_limit_ends_and_the_rest_of_the_time_is_for_the_next_question()
    {
        var answers = new List<string>();
        UI.Test(() =>
        {
            answers.Add(new TextBox("Name").Default("Ann").Timeout(Seconds(5)).Ask());
            answers.Add(new TextBox("Town").Default("Leeds").Timeout(Seconds(10)).Ask());
            answers.Add(new TextBox("Note").Ask());
        }, keys => keys.See("5 s").Wait(2).See("3 s").Wait(6).See("Town").See("7 s").Type("London").Wait(9).Enter().Type("fine").Enter());
        Assert.Equal(["Ann", "London", "fine"], answers); // a letter begins the time of the second question again
    }

    [Fact]
    public void Nobody_presses_a_key_in_time()
    {
        bool? pressed = null;
        UI.Test(() => pressed = UI.WaitForKey("Restarting", Seconds(5)), keys => keys.See("5 s").Wait(1.5).See("4 s").Wait(4));
        Assert.False(pressed);
        UI.Test(() => pressed = UI.WaitForKey("Restarting", Seconds(5)), keys => keys.Wait(4).Type(" "));
        Assert.True(pressed);
    }

    [Fact]
    public void A_page_that_is_made_again_and_again_is_made_again()
    {
        int pages = 0;
        UI.Test(() => UI.FullScreen(() => $"Page {++pages}", every: Seconds(1)), keys => keys.See("Page 1").Wait(3).See("Page 4").Wait(2.5).See("Page 6").Type("q"));
    }

    [Theory, InlineData(2, 5), InlineData(0, 625), InlineData(-0.001, 0)]
    public void A_program_that_looks_for_a_key_itself_gets_none_as_long_as_the_test_waits(double seconds, int none)
    {
        int looks = 0;
        UI.Test(() => UI.FullScreen(screen =>
        {
            while (screen.ReadKey(seconds < 0 ? Timeout.InfiniteTimeSpan : Seconds(seconds)) is null) looks++;
        }), keys => keys.Wait(10).Type("x"));
        Assert.Equal(none, looks);
    }

    [Fact]
    public async Task Without_blocking_it_is_the_same()
    {
        int looks = 0;
        await UI.Test(() => UI.FullScreen(async screen =>
        {
            while (await screen.ReadKeyAsync(Seconds(1)) is null) looks++;
        }), keys => keys.Wait(2.5).Type("x"));
        Assert.Equal(2, looks);
    }

    [Fact]
    public void The_program_can_wait_too()
    {
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Show(new TimeCounter("Work"));
            screen.Toast(new Toast("Saved").Stays(Seconds(3)));
            screen.Wait(Seconds(2));
            screen.ReadKey();
            screen.Wait(Seconds(2));
            screen.ReadKey();
        }), keys => keys.See("Saved").See("2.0 s").Type("x").Look(window => Hides(window, "Saved")).See("4.0 s").Type("x"));
    }

    [Fact]
    public void What_is_below_a_question_goes_on() => UI.Test(() =>
    {
        var clock = new TimeCounter("Work");
        UI.FullScreen(() => clock, own => own.On("a", "ask", () => UI.Ask("Name")));
    }, keys => keys.Type("a").See("? Name").Wait(5).See("? Name").See("5.0 s").Type("Ann").Enter().See("5.0 s").Type("q"));

    [Fact]
    public void What_hides_behind_a_question_goes_on() => Shown.Is("""
        ✓ Name  Ann
        ▸ Work  5.0 s
        """, UI.Test(() =>
    {
        using (UI.Live(new TimeCounter("Work"))) UI.Ask("Name");
    }, keys => keys.Wait(5).Type("Ann").Enter()));

    [Fact]
    public void The_end_of_a_time_comes_at_its_moment()
    {
        UI.Test(() => UI.FullScreen(screen =>
        {
            TimeCounter tea = new TimeCounter("Tea").Down(Seconds(10)).OnEnd(() => screen.Toast(new Toast("Ready").Stays(Seconds(5))));
            screen.Run(() => tea);
        }), keys => keys.See("10").Wait(9).Look(window => Hides(window, "Ready")).Wait(4).See("Ready").Wait(4).Look(window => Hides(window, "Ready")).Type("q"));
    }

    [Fact]
    public void Two_slow_clicks_are_no_double_click()
    {
        var taken = new List<string>();
        Select<string> towns = new Select<string>("Town").Items("London", "Leeds").OnAnswer(taken.Add);
        void Run(Action<UiKeys> keys) => UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => new Pane(towns), own => own.On("F12", "leave", own.Close));
        }), keys);
        Run(keys => keys.Click("Leeds").Wait(1).Click("Leeds").Look(_ => Assert.Empty(taken)).Press(ConsoleKey.F12));
        Run(keys => keys.Click("Leeds").Wait(0.2).Click("Leeds").Look(_ => Assert.Equal(["Leeds"], taken)).Press(ConsoleKey.F12));
        Run(keys => keys.Click("London").Look(_ => Thread.Sleep(2100)).Click("London").Look(_ => Assert.Equal(["Leeds", "London"], taken)).Press(ConsoleKey.F12)); // only the computer is slow
    }

    [Fact]
    public void Days_pass_at_once()
    {
        long began = Stopwatch.GetTimestamp();
        int pages = 0;
        UI.Test(() =>
        {
            var clock = new TimeCounter("Work");
            UI.FullScreen(() =>
            {
                pages++;
                return clock;
            });
        }, keys => keys.Wait(3 * 86400).See("72:00").Type("q"));
        Assert.InRange(pages, 100, 1100);
        Assert.InRange(Stopwatch.GetElapsedTime(began).TotalSeconds, 0, 20);
    }

    [Fact]
    public void After_the_program_the_time_does_no_harm()
    {
        Assert.True(UI.Test(() => UI.Ok(UI.Ask("Name")), keys => keys.Type("Ann").Enter().Wait(5).See("Ann").Wait(5)).Contains("✓ Ann"));
        Assert.Contains("no more keys", Assert.Throws<InvalidOperationException>(() => UI.Test(() => UI.Ask("Name"), keys => keys.Type("Ann").Wait(5))).Message);
    }

    [Fact]
    public void What_the_program_has_wound_rings_at_its_time_and_in_its_order()
    {
        var rung = new List<(string Name, double At)>();
        UI.Test(() =>
        {
            TimeProvider clock = UI.Output.Clock;
            long began = clock.GetTimestamp();
            void Ring(object? name) => rung.Add(((string)name!, clock.GetElapsedTime(began).TotalSeconds));
            using ITimer often = clock.CreateTimer(Ring, "often", Seconds(2), Seconds(2));
            using ITimer once = clock.CreateTimer(Ring, "once", Seconds(3), Timeout.InfiniteTimeSpan);
            using ITimer never = clock.CreateTimer(Ring, "never", Timeout.InfiniteTimeSpan, Seconds(1));
            UI.Ask("Name", "Ann");
        }, keys => keys.Look(_ => Assert.Empty(rung)).Wait(5).Look(_ => Assert.Equal(3, rung.Count)).Wait(1).Enter());
        Assert.Equal([("often", 2), ("once", 3), ("often", 4), ("often", 6)], rung);
    }

    [Fact]
    public void What_a_timer_does_at_this_moment_is_done_before_the_time_goes_on()
    {
        // The computer has waited for the timer, so it rings on another thread. Who looks after the wait must see what it has done.
        using var begun = new ManualResetEventSlim();
        bool isDone = false;
        UI.Test(() =>
        {
            using ITimer timer = UI.Output.Clock.CreateTimer(_ =>
            {
                begun.Set();
                Thread.Sleep(300);
                isDone = true;
            }, null, Seconds(0.01), Timeout.InfiniteTimeSpan);
            UI.Ask("Name", "Ann");
        }, keys => keys.Look(_ => begun.Wait()).Wait(1).Look(_ => Assert.True(isDone)).Enter());
    }

    [Fact]
    public void A_timer_rings_once_for_every_time_also_when_the_computer_helps()
    {
        // Both are due at the same time, and the first one takes so long that the computer rings the second one meanwhile.
        int rung = 0;
        UI.Test(() =>
        {
            TimeProvider clock = UI.Output.Clock;
            var wound = new List<ITimer>();
            using ITimer begin = clock.CreateTimer(_ =>
            {
                wound.Add(clock.CreateTimer(_ => Thread.Sleep(200), null, Seconds(0.02), Timeout.InfiniteTimeSpan));
                wound.Add(clock.CreateTimer(_ => Interlocked.Increment(ref rung), null, Seconds(0.02), Seconds(1000)));
            }, null, Seconds(60), Timeout.InfiniteTimeSpan);
            UI.Ask("Name", "Ann");
            foreach (ITimer timer in wound) timer.Dispose();
        }, keys => keys.Wait(100).Look(_ => Assert.Equal(1, rung)).Enter());
    }

    [Fact]
    public void A_timer_that_waits_for_the_program_does_not_stop_the_time()
    {
        var clock = new HandClock(runs: false) { Patience = Seconds(0.05) };
        var isBusy = new Lock();
        using ManualResetEventSlim begun = new(), ended = new();
        using ITimer timer = clock.CreateTimer(_ =>
        {
            begun.Set();
            lock (isBusy) ended.Set();
        }, null, Seconds(0.01), Timeout.InfiniteTimeSpan);
        lock (isBusy)
        {
            begun.Wait();
            clock.Pass(Seconds(1));
            Assert.False(ended.IsSet);
        }

        ended.Wait();
    }

    [Fact]
    public async Task A_program_that_waits_for_a_time_goes_on()
    {
        // At once when the test waits, and else when the computer has waited: the program may have no question at all.
        Recording quick = await UI.Test(async () =>
        {
            Task later = Task.Delay(Seconds(3600), UI.Output.Clock);
            UI.Ask("Name", "Ann");
            await later;
            UI.Ok("Later");
        }, keys => keys.Wait(3600).Enter());
        Assert.True(quick.Contains("Later"));
        Assert.True((await UI.Test(async () =>
        {
            await Task.Delay(Seconds(0.05), UI.Output.Clock);
            UI.Ok("Later");
        })).Contains("Later"));
    }

    [Fact]
    public void An_error_of_a_timer_fails_the_test()
    {
        // A real program would end there, so the test must not go on as if nothing had happened.
        Exception error = Assert.Throws<InvalidOperationException>(() => UI.Test(() =>
        {
            using ITimer timer = UI.Output.Clock.CreateTimer(_ => throw new InvalidOperationException("No tea"), null, Seconds(1), Timeout.InfiniteTimeSpan);
            try
            {
                UI.Ask("Name");
            }
            catch (InvalidOperationException)
            {
                // Many programs catch every error and go on.
            }
        }, keys => keys.Wait(2).Enter()));
        Assert.Equal("No tea", error.Message);
    }

    [Fact]
    public void After_the_program_nothing_rings_any_more()
    {
        int rung = 0;
        UI.Test(() =>
        {
            _ = new TimeCounter("Tea").Down(Seconds(3)).OnEnd(() => rung++);
            UI.Ask("Name", "Ann");
        }, keys => keys.Enter().Wait(5));
        Assert.Equal(0, rung);
    }

    [Fact]
    public void A_test_has_no_time_of_its_own_but_a_recording_has()
    {
        TimeSpan passed = default;
        void Work()
        {
            TimeProvider clock = UI.Output.Clock;
            long began = clock.GetTimestamp();
            DateTimeOffset date = clock.GetLocalNow();
            Assert.InRange((date - DateTimeOffset.Now).Duration(), TimeSpan.Zero, Seconds(60)); // it is today
            Thread.Sleep(40);
            passed = clock.GetElapsedTime(began);
            Assert.InRange((clock.GetLocalNow() - date - passed).Duration(), TimeSpan.Zero, Seconds(20));
        }

        UI.Test(Work);
        Assert.Equal(TimeSpan.Zero, passed);
        UI.Record(Work); // a picture for a document tells how long the work has taken
        Assert.InRange(passed, Seconds(0.03), Seconds(60));
    }

    [Fact]
    public void The_longest_time_limit_ends_too()
    {
        DateTimeOffset end = default;
        Assert.True(UI.Test(() =>
        {
            UI.Ok(new TextBox("Name").Default("Ann").Timeout(TimeSpan.MaxValue).Ask());
            end = UI.Output.Clock.GetLocalNow();
        }).Contains("✓ Ann"));
        Assert.Equal(9999, end.Year); // and no later date exists
    }

    [Fact]
    public void A_film_shows_what_moves_while_it_waits()
    {
        var film = UI.Film(() =>
        {
            var clock = new TimeCounter("Work");
            UI.FullScreen(() => clock);
        }, keys => keys.Wait(2).Type("q"), width: 30, height: 4);
        Assert.InRange(film.Length.TotalSeconds, 2, 25);
        double[] shown = [.. Enumerable.Range(0, 40).Select(i => film.At(i * 0.05).Text.Split(' ').Select(word => double.TryParse(word, out double time) ? time : 0).Max())];
        Assert.InRange(shown.Distinct().Count(), 6, 25); // the clock has tenths of a second
        Assert.All(shown.Select((time, i) => i * 0.05 - time), late => Assert.InRange(late, -0.1, 1.5));
    }

    [Fact]
    public void A_film_shows_how_a_time_limit_ends_and_nobody_waits_for_it()
    {
        long began = Stopwatch.GetTimestamp();
        var film = UI.Film(() => UI.Ok(new TextBox("Name").Default("Ann").Timeout(Seconds(60)).Ask()), width: 40);
        Assert.InRange(Stopwatch.GetElapsedTime(began).TotalSeconds, 0, 20);
        Assert.InRange(film.Length.TotalSeconds, 60, 80);
        Assert.Contains("50 s", film.At(10.5).Text);
        Assert.Contains("✓ Ann", film.ToString());
    }

    [Fact]
    public void A_time_limit_begins_when_the_question_is_there()
    {
        bool isSlow = true;
        var film = UI.Film(() => new Slider("Volume").Show(Percent).Default(30).Timeout(Seconds(5)).Ask(), width: 40);
        Assert.InRange(film.Length.TotalSeconds, 5, 25);

        StyledLine Percent(int volume)
        {
            if (isSlow) Thread.Sleep(300); // the first picture takes long
            isSlow = false;
            return $"{volume} %";
        }
    }
}
