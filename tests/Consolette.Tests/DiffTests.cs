namespace Consolette.Tests;

/// <summary>The search for changes: it is right, it is short and it is fast.</summary>
public class DiffTests
{
    /// <summary>Reads one side back from the picture with the signs + and -.</summary>
    private static string[] Side(string shown, char without) =>
        [.. shown.Split('\n').Where(row => row.Length > 0 && row[0] != without).Select(row => row[2..])];

    /// <summary>The number of common lines, found the slow and simple way.</summary>
    private static int Common(string[] a, string[] b)
    {
        var best = new int[a.Length + 1, b.Length + 1];
        for (int i = a.Length - 1; i >= 0; i--)
            for (int j = b.Length - 1; j >= 0; j--)
                best[i, j] = a[i] == b[j] ? best[i + 1, j + 1] + 1 : Math.Max(best[i + 1, j], best[i, j + 1]);
        return best[0, 0];
    }

    private static string[] Some(Random random, int kinds, int most) => [.. Enumerable.Range(0, random.Next(0, most)).Select(_ => "line " + random.Next(kinds))];

    [Fact]
    public void Both_texts_can_be_read_back_from_the_changes()
    {
        var random = new Random(7);
        for (int i = 0; i < 10_000; i++)
        {
            int kinds = random.Next(1, 9);
            string[] old = Some(random, kinds, 14), now = Some(random, kinds, 14);
            DiffView view = DiffView.Of(string.Join('\n', old), string.Join('\n', now)).Full().Style(DiffStyles.Signs);
            if (view.Added + view.Removed == 0)
            {
                Assert.Equal(old, now);
                continue;
            }

            string shown = Shown.Text(view);
            Assert.Equal(old, Side(shown, '+'));
            Assert.Equal(now, Side(shown, '-'));
        }
    }

    [Fact]
    public void The_number_of_changes_is_never_smaller_than_possible_and_mostly_the_smallest()
    {
        var random = new Random(8);
        int smallest = 0, all = 0;
        for (int i = 0; i < 10_000; i++)
        {
            string[] old = Some(random, 5, 16), now = Some(random, 5, 16);
            int same = old.Length - DiffView.Of(string.Join('\n', old), string.Join('\n', now)).Removed, most = Common(old, now);
            Assert.InRange(same, 0, most);
            all++;
            if (same == most) smallest++;
        }

        Assert.True(smallest > all * 0.9, $"only {smallest} of {all}"); // lines that stand once are matched first, that can cost a line
    }

    [Fact]
    public void Two_long_and_different_texts_are_fast()
    {
        string old = string.Join('\n', Enumerable.Range(0, 20_000).Select(i => "a" + i % 700)), now = string.Join('\n', Enumerable.Range(0, 20_000).Select(i => "b" + i % 900));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        DiffView view = DiffView.Of(old, now);
        Assert.Equal((20_000, 20_000), (view.Added, view.Removed));
        Assert.True(watch.ElapsedMilliseconds < 5000, $"{watch.ElapsedMilliseconds} ms");
    }
}
