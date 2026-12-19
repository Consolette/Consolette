using Xunit;

namespace Consolette.Tests;

public sealed class TableThreadTests
{
    [Fact]
    public async Task Many_threads_can_change_a_table_that_is_shown()
    {
        var table = new Table("Name", "State");
        for (int i = 0; i < 8; i++) table.Row($"job {i}", "waits");
        var screen = new MemoryScreen(40, 30);
        await screen.Run(() => UI.Live(table, async () =>
        {
            Task[] jobs = [.. Enumerable.Range(0, 8).Select(i => Task.Run(() =>
            {
                for (int k = 0; k < 300; k++)
                {
                    table.Set(i, 1, $"step {k}");
                    if (k % 50 == 0) table.Row("extra", i).Highlight(Tone.Warning);
                    if (k % 97 == 0) _ = table.Count;
                }

                table.Set(i, 1, "done");
            }))];
            Task all = Task.WhenAll(jobs);
            while (!all.IsCompleted) screen.Wait(0.05);
            await all;
        }));
        Assert.Equal(8 + 8 * 6, table.Count);
        string text = table.ToText(40);
        for (int i = 0; i < 8; i++) Assert.Matches($"job {i} +│? *done", text);
    }

    [Fact]
    public void A_cell_beside_the_last_one_makes_the_row_longer()
    {
        var table = new Table("A", "B", "C").Row("1").Section("more").Row("2").Highlight(Tone.Error);
        table.Set(1, 2, "x");
        Assert.Contains("x", table.ToText(40));
        table.Remove(0);
        Assert.Equal(1, table.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Remove(1));
    }
}
