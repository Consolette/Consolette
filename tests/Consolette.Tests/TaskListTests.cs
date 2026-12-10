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
        new MemoryScreen().Run(() => run = list.RunAsync());
        Assert.True(await run!);
        Assert.InRange(most, 1, 3);

        // Both have to be inside at the same time, else neither of them ends.
        using var both = new Barrier(2);
        list = new TaskList().Together().Add("a", () => Assert.True(both.SignalAndWait(10_000))).Add("b", () => Assert.True(both.SignalAndWait(10_000)));
        new MemoryScreen().Run(() => run = list.RunAsync());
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
        screen.Run(() => run = list.RunAsync(stop.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run!);
        Film.Shows("– Wait  stopped\n– Next", screen);
        Film.IsGivenBack(screen);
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
            ✓ Restore in 0 ms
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
