// ThemeManager.Current is one global value. Tests that switch it must not run at the same
// time as tests that read colors, or a correct build fails now and then.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace Consolette.Tests;

internal static class Speed
{
    private const int MostWaiting = 10;

    /// <summary>
    /// The work must need less than this time of the processor, once in three tries. A clock at the wall would also count the time in which a busy
    /// computer lets the test wait for other programs, and then a correct build fails now and then. Work that only waits is found by the wall too.
    /// </summary>
    public static void AssertFast(int milliseconds, Action work)
    {
        double best = double.MaxValue, wall = double.MaxValue;
        for (int i = 0; i < 3 && (best >= milliseconds || wall >= milliseconds * MostWaiting); i++)
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            TimeSpan before = Environment.CpuUsage.TotalTime;
            work();
            double passed = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            wall = Math.Min(wall, passed);
            best = Math.Min(best, Math.Min(passed, (Environment.CpuUsage.TotalTime - before).TotalMilliseconds)); // two threads need less at the wall
        }

        Assert.True(best < milliseconds, $"{best:0} ms of the processor");
        Assert.True(wall < milliseconds * MostWaiting, $"{wall:0} ms");
    }
}
