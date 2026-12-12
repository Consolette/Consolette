// ThemeManager.Current is one global value. Tests that switch it must not run at the same
// time as tests that read colors, or a correct build fails now and then.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace Consolette.Tests
{
    internal static class Speed
    {
        /// <summary>
        /// The work must be done in this time, once in three tries. Slow code is slow every time; a busy computer
        /// is not a mistake of the code.
        /// </summary>
        public static void AssertFast(int milliseconds, Action work)
        {
            double best = double.MaxValue;
            for (int i = 0; i < 3 && best >= milliseconds; i++)
            {
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                work();
                best = Math.Min(best, System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            }

            Assert.True(best < milliseconds, $"{best:0} ms");
        }
    }
}
