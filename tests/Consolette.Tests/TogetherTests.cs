using Xunit;

namespace Consolette.Tests;

public sealed class TogetherTests
{
    [Fact]
    public async Task Results_come_in_the_order_of_the_items()
    {
        var screen = new MemoryScreen(60, 10);
        IReadOnlyList<int> squares = [];
        await screen.Run(async () => squares = await UI.Together(Enumerable.Range(1, 20), "Counting", async (i, stop) =>
        {
            await Task.Delay(20 - i, stop);
            return i * i;
        }));
        Assert.Equal(Enumerable.Range(1, 20).Select(i => i * i), squares);
        Assert.StartsWith("✓ Counting", screen.Text);
        Assert.Contains("20 of 20", screen.Text);
        Assert.DoesNotContain("\n", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task Not_more_than_allowed_run_at_the_same_time()
    {
        int now = 0, most = 0;
        Lock gate = new();
        await new MemoryScreen().Run(() => UI.Together(Enumerable.Range(0, 30), "Working", async (_, stop) =>
        {
            lock (gate) most = Math.Max(most, ++now);
            await Task.Delay(2, stop);
            lock (gate) now--;
        }, most: 3));
        Assert.InRange(most, 1, 3);
    }

    [Fact]
    public async Task What_runs_and_what_failed_stands_below_the_bar()
    {
        var screen = new MemoryScreen(70, 12);
        using var go = new SemaphoreSlim(0);
        using var ready = new CountdownEvent(3);
        Task work = screen.Run(() => UI.Together(["a", "b", "c", "d"], "Uploading", async (file, task, stop) =>
        {
            if (file == "b") throw new IOException("no connection\nsecond line");
            if (file == "c") task.Max(10).Advance(5);
            ready.Signal();
            await go.WaitAsync(stop);
        }, most: 4, name: file => file + ".txt"));
        Assert.True(ready.Wait(TimeSpan.FromSeconds(20)));
        while (!screen.Text.Contains("1 failed")) screen.Wait(0.05);
        string[] rows = screen.Text.Split('\n');
        Assert.Equal(5, rows.Length);
        Assert.Contains("1 of 4", rows[0]);
        Assert.Contains("1 failed", rows[0]);
        Assert.Contains(rows, row => row.StartsWith("✗   b.txt", StringComparison.Ordinal) && row.EndsWith("no connection", StringComparison.Ordinal));
        Assert.Contains(rows, row => row.Contains("c.txt") && row.Contains("5 of 10"));
        go.Release(3);
        AggregateException error = await Assert.ThrowsAsync<AggregateException>(() => work);
        Assert.IsType<IOException>(Assert.Single(error.InnerExceptions));
        Assert.StartsWith("! Uploading", screen.Text);
        Assert.EndsWith("  no connection", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task It_can_be_cancelled()
    {
        using var stop = new CancellationTokenSource();
        var screen = new MemoryScreen(60, 10);
        Task work = screen.Run(() => UI.Together([1, 2, 3], "Working", (_, token) => Task.Delay(Timeout.Infinite, token), cancellationToken: stop.Token));
        stop.CancelAfter(50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
        Assert.StartsWith("– Working", screen.Text);
        Assert.DoesNotContain("\n", screen.Text);
    }

    [Fact]
    public async Task A_pipe_gets_the_errors_and_the_sum()
    {
        var pipe = MemoryScreen.Pipe();
        await Assert.ThrowsAsync<AggregateException>(() => pipe.Run(() => UI.Together([1, 2, 3], "Working",
            (i, _) => i == 2 ? throw new IOException("no") : Task.CompletedTask, most: 1)));
        Film.Shows("▸ Working\n✗ 2: no in 0 ms\n! Working: 3 of 3, 1 failed in 0 ms", pipe);
    }

    [Fact]
    public async Task Nothing_to_do_is_done()
    {
        var pipe = MemoryScreen.Pipe();
        await pipe.Run(() => UI.Together(Array.Empty<int>(), "Working", (_, _) => Task.CompletedTask));
        Assert.StartsWith("✓ Working", pipe.Text.Split('\n')[^1]);
    }
}
