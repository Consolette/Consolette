using System.Diagnostics;
using System.Text.RegularExpressions;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class TaskListTests
{
    [Fact]
    public void Steps_run_one_after_the_other()
    {
        var screen = new MemoryScreen(50, 12);
        screen.Run(() =>
        {
            bool good = new TaskList()
                .Add("Restore", step =>
                {
                    step.Text("first line\n184 packages\n");
                    screen.Wait(1.2);
                    Film.Shows("⠴ Restore    1 s  184 packages\n○ Build\n○ Sign", screen);
                })
                .Add("Build", step =>
                {
                    UI.Say("hello");
                    screen.Wait(2);
                    step.Warn("2 warnings");
                })
                .Add("Sign", () => { }).SkipIf(true, "no key")
                .Run();
            Assert.True(good);
        });
        Film.Shows("""
            hello
            ✓ Restore  1.2 s  184 packages
            ! Build    2.0 s  2 warnings
            – Sign            skipped: no key
            """, screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void After_an_error_the_rest_does_not_run()
    {
        var screen = new MemoryScreen(40, 12);
        bool ran = false;
        var list = new TaskList()
            .Add("Upload", () => throw new IOException("the server closed the connection"))
            .Add("Restart", () => ran = true);
        screen.Run(() => Assert.False(list.Run()));
        Film.Shows("✗ Upload   0 ms\n  the server closed the connection\n– Restart", screen);
        Assert.False(ran);
        Assert.IsType<IOException>(list.Error);
        Assert.Equal([WorkState.Failed, WorkState.Stopped], list.Steps.Select(s => s.State));
    }

    [Fact]
    public void It_can_go_on_after_an_error_and_try_again()
    {
        int tries = 0;
        var list = new TaskList()
            .KeepGoing()
            .Add("Upload", step =>
            {
                tries++;
                if (tries < 3) throw new IOException("no answer");
                step.Text("fine");
            }).Retry(2)
            .Add("Check", step => step.Fail("wrong number"))
            .Add("Restart", () => { });
        new MemoryScreen().Run(() => Assert.False(list.Run()));
        Assert.Equal(3, tries);
        Assert.Equal([WorkState.Done, WorkState.Failed, WorkState.Done], list.Steps.Select(s => s.State));
        Assert.Null(list.Error);
    }

    [Fact]
    public async Task Steps_can_run_at_the_same_time_but_not_more_than_allowed()
    {
        int now = 0, most = 0;
        async Task Work()
        {
            int running = Interlocked.Increment(ref now);
            InterlockedMax(ref most, running);
            await Task.Delay(5);
            Interlocked.Decrement(ref now);
        }

        var list = new TaskList().Group("Test", g =>
        {
            g.Together(3);
            for (int i = 0; i < 9; i++) g.Add($"part {i}", Work);
        });
        Task<bool>? run = null;
        await new MemoryScreen().Run(() => run = list.RunAsync());
        Assert.True(await run!);
        Assert.InRange(most, 1, 3);

        // Both have to be inside at the same time, else neither of them ends.
        using var both = new Barrier(2);
        list = new TaskList().Together().Add("a", () => Assert.True(both.SignalAndWait(10_000))).Add("b", () => Assert.True(both.SignalAndWait(10_000)));
        await new MemoryScreen().Run(() => run = list.RunAsync());
        Assert.True(await run!);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        while ((seen = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, seen) != seen)
        {
        }
    }

    [Fact]
    public async Task It_can_be_cancelled()
    {
        using var stop = new CancellationTokenSource();
        var list = new TaskList()
            .Add("Wait", async step =>
            {
                stop.Cancel();
                await Task.Delay(Timeout.Infinite, step.Token);
            })
            .Add("Next", () => { });
        var screen = new MemoryScreen(40, 8);
        Task<bool>? run = null;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => screen.Run(() => run = list.RunAsync(stop.Token)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run!);
        Film.Shows("– Wait  stopped\n– Next", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_step_that_fails_shows_its_last_text_and_the_error()
    {
        var screen = new MemoryScreen(40, 12);
        screen.Run(() => new TaskList().Add("Build\nall", step =>
        {
            step.Text("a.cs(1): error CS1002");
            throw new InvalidOperationException("exit code 1");
        }).Run());
        Film.Shows("✗ Build all  0 ms\n  exit code 1\n  a.cs(1): error CS1002", screen);
    }

    [Fact]
    public void The_same_text_is_not_shown_twice()
    {
        var screen = new MemoryScreen(40, 12);
        screen.Run(() => new TaskList().Add("Build", step =>
        {
            step.Text("no space");
            throw new IOException("no space");
        }).Run());
        Film.Shows("✗ Build  0 ms\n  no space", screen);
    }

    [Theory]
    [InlineData(1, null, "2nd try")]
    [InlineData(2, null, "3rd try")]
    [InlineData(3, "12 files", "12 files, 4th try")]
    [InlineData(11, null, "12th try")]
    [InlineData(20, null, "21st try")]
    [InlineData(21, null, "22nd try")]
    public void A_step_says_how_many_tries_it_took(int errors, string? text, string expected)
    {
        int tries = 0;
        var screen = new MemoryScreen(50, 12);
        screen.Run(() => new TaskList().Add("Upload", step =>
        {
            if (++tries <= errors) throw new IOException("timeout");
            if (text is not null) step.Text(text);
        }).Retry(30).Run());
        Film.Shows("✓ Upload  0 ms  " + expected, screen);
    }

    [Theory]
    [InlineData(9.94, "9.9 s")]
    [InlineData(9.96, "10 s")]
    [InlineData(10.4, "10 s")]
    [InlineData(99 * 3600, "99:00:00 h")]
    [InlineData(400_000, "4 days 15 h")]
    public void Long_times_can_be_read(double seconds, string expected) => Assert.Equal(expected, WorkText.Took(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public async Task A_step_waits_before_the_next_try()
    {
        int tries = 0;
        var screen = new MemoryScreen(60, 12);
        Task work = Task.Run(() => screen.Run(() => new TaskList()
            .Add("Upload", () =>
            {
                if (++tries < 2) throw new IOException("timeout");
            })
            .Retry(3, wait: TimeSpan.FromSeconds(2)).Run()));
        Film.WaitsFor("next try", screen);
        Assert.EndsWith("next try in 2 s: timeout", screen.Text);
        for (int i = 0; i < 1000 && !work.IsCompleted; i++)
        {
            screen.Wait(0.05);
            await Task.Delay(1);
        }

        await work.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.EndsWith("2nd try", screen.Text);
    }

    /// <summary>
    /// Whoever has a clock of their own lets the time pass and looks, again and again. When the time of the wait began before the step says that it waits,
    /// it could be over before anybody has seen it. And whoever has seen it lets that time pass at once, so then it must have begun.
    /// </summary>
    [Fact]
    public void The_time_until_the_next_try_begins_together_with_its_text()
    {
        int tries = 0;
        bool early = true;
        string shown = string.Empty;
        TaskList list = null!;
        list = new TaskList(new TellingClock(() =>
        {
            var other = new Thread(() => list.ToText(60));
            other.Start();
            early = other.Join(100); // whoever draws now has to wait until the time has begun
            shown = list.ToText(60);
        })).Add("Upload", () =>
        {
            if (++tries < 2) throw new IOException("timeout");
        }).Retry(3, wait: TimeSpan.FromSeconds(2));
        new MemoryScreen().Run(() => Assert.True(list.Run()));
        Assert.EndsWith("next try in 2 s: timeout", shown);
        Assert.False(early);
    }

    /// <summary>Calls somebody whenever a timer is made. The timer itself rings at once.</summary>
    private sealed class TellingClock(Action makes) : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            makes();
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    /// <summary>A picture is drawn at any moment. Between two tries it could show that the step has failed, or the error without the words before it.</summary>
    [Theory]
    [InlineData(0, "Running ", "Running try: no answer")]
    [InlineData(1, "Running ", "Running next try in 0 s: no answer", "Running next try in 1 s: no answer", "Running try: no answer")]
    public async Task Between_two_tries_nothing_else_can_be_seen(int seconds, params string[] expected)
    {
        int tries = 0;
        bool isEnough = false;
        var clock = new HandClock();
        TaskList list = new TaskList(clock).Add("Upload", () =>
        {
            Interlocked.Increment(ref tries);
            if (!Volatile.Read(ref isEnough)) throw new IOException("no answer");
        }).Retry(int.MaxValue - 1, wait: TimeSpan.FromSeconds(seconds));
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        Task work = Task.Run(() => new MemoryScreen().Run(() => list.Run()));
        var passed = Stopwatch.StartNew();
        // On a busy computer all tries can be over before this thread looks a second time. So they go on until it has seen the last picture too.
        while ((Volatile.Read(ref tries) < 2000 || !seen.Contains(expected[^1])) && passed.Elapsed < TimeSpan.FromSeconds(60) && !work.IsCompleted)
        {
            TaskStep.Moment now = list.Steps[0].Now();
            if (now.State != WorkState.Waiting) seen.Add($"{now.State} {Regex.Replace(now.Text, @"^try \d+ of \d+", "try")}");
            if (now.Text.StartsWith("next try", StringComparison.Ordinal)) clock.Pass(TimeSpan.FromSeconds(1));
        }

        Volatile.Write(ref isEnough, true);
        while (!work.IsCompleted && passed.Elapsed < TimeSpan.FromSeconds(80))
        {
            clock.Pass(TimeSpan.FromSeconds(1));
            await Task.Delay(1);
        }

        await work.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Empty(seen.Except(expected));
        Assert.Contains(expected[^1], seen);
    }

    [Fact]
    public void Finished_steps_are_taken_back_in_reverse_order()
    {
        var said = new List<string>();
        var screen = new MemoryScreen(50, 12);
        screen.Run(() => Assert.False(new TaskList()
            .Add("Copy", () => said.Add("copy")).Undo(() => said.Add("no copy"))
            .Add("Check", () => { })
            .Add("Migrate", () => said.Add("migrate")).Undo(async () =>
            {
                await Task.Yield();
                said.Add("restore");
            })
            .Add("Upload", () => throw new IOException("no server")).Undo(() => said.Add("never"))
            .Run()));
        Assert.Equal(["copy", "migrate", "restore", "no copy"], said);
        Film.Shows("""
            – Copy           taken back
            ✓ Check    0 ms
            – Migrate        taken back
            ✗ Upload   0 ms
              no server
            """, screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void What_a_step_has_said_goes_away_when_it_is_taken_back()
    {
        var screen = new MemoryScreen(60, 12);
        string seen = "";
        screen.Run(() => new TaskList()
            .Add("Switch over", step => step.Log("new becomes live")).Undo(() =>
            {
                screen.Wait(0.2);
                seen = screen.Text;
            })
            .Add("Migrate", step => step.Log("4 tables")).Undo(() => throw new IOException("locked"))
            .Add("Upload", () => throw new IOException("no server")).Run());
        Assert.Contains("taking back", seen);
        Assert.DoesNotContain("new becomes live", seen);
        Assert.Contains("could not be taken back: locked", screen.Text);
        Assert.DoesNotContain("4 tables", screen.Text);
    }

    [Fact]
    public void A_step_that_cannot_be_taken_back_says_so()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => new TaskList()
            .Add("Migrate", () => { }).Undo(() => throw new IOException("locked"))
            .Add("Upload", () => throw new IOException("no server")).Run());
        Film.Shows("""
            ▸ Migrate
            ✓ Migrate in 0 ms
            ▸ Upload
            ✗ Upload: no server in 0 ms
            ✗ Migrate: could not be taken back: locked in 0 ms
            """, pipe);
    }

    [Fact]
    public void With_KeepGoing_nothing_is_taken_back()
    {
        bool undone = false;
        new MemoryScreen().Run(() => new TaskList().KeepGoing()
            .Add("Migrate", () => { }).Undo(() => undone = true)
            .Add("Upload", () => throw new IOException("no server")).Run());
        Assert.False(undone);
    }

    [Fact]
    public void A_list_that_is_too_high_folds_what_is_done()
    {
        var screen = new MemoryScreen(50, 6);
        screen.Run(() => new TaskList()
            .Group("One", g => g.Add("a", () => { }).Add("b", () => { }).Add("c", () => { }))
            .Group("Two", g => g.Add("d", () => { }).Add("e", () =>
            {
                screen.Wait(0.1);
                Film.Shows("✓ One   0 ms\n⠙ Two\n  ✓ d   0 ms\n  ⠙ e\n○ Last", screen);
            }))
            .Add("Last", () => { })
            .Run());
    }

    [Fact]
    public void A_pipe_gets_a_line_for_every_start_and_end()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => new TaskList()
            .Add("Restore", step => step.Text("184 packages"))
            .Group("Test", g => g.Add("Unit", () => pipe.Wait(1.5)).Add("Load", () => throw new InvalidOperationException("too slow")))
            .Add("Publish", () => { })
            .Run());
        Film.Shows("""
            ▸ Restore
            ✓ Restore: 184 packages in 0 ms
            ▸ Test
            ▸ Test / Unit
            ✓ Test / Unit in 1.5 s
            ▸ Test / Load
            ✗ Test / Load: too slow in 0 ms
            ✗ Test in 1.5 s
            – Publish: did not run
            """, pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    private static TaskList Still() => new TaskList()
        .Add("Restore", WorkState.Done, 1.2, "184 packages")
        .Group("Test", WorkState.Running, 14, g => g
            .Add("Unit", WorkState.Done, 3.1, "421 passed")
            .Add("Browser", WorkState.Running, 14, "12 of 40"))
        .Add("Upload", WorkState.Failed, 65, "the server closed the connection")
        .Add("Publish", WorkState.Waiting);

    [Fact]
    public void A_still_list()
    {
        Shown.Is("""
            ✓ Restore       1.2 s  184 packages
            ⠋ Test           14 s
              ✓ Unit        3.1 s  421 passed
              ⠋ Browser      14 s  12 of 40
            ✗ Upload     1:05 min
              the server closed the connection
            ○ Publish
            """, Still());
        Shown.Is("""
            ✓ Restore
            ⠋ Test
              ✓ Unit
              ⠋ Browser
            ✗ Upload
              the server
              closed the
              connection
            ○ Publish
            """, Still(), 12);
        Shown.Is("""
            1/2 ✓ Order ··········· Monday
            2/2 ○ Delivery 語
            """, new TaskList().Style(TaskListStyles.Ledger).Add("Order", WorkState.Done, 0, "Monday").Add("Delivery 語", WorkState.Waiting), 30);
        Shown.Is("(no data)", new TaskList());
    }

    [Fact]
    public void Every_look_is_different_and_fits() => Shown.Presets<TaskListStyle>(typeof(TaskListStyles), style => Still().Style(style));
}
