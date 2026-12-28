using System.Collections.Concurrent;

namespace Consolette.Cli.Tests;

public class CtrlCTests
{
    /// <summary>Before, a spinner stayed on the screen as if it still moved when Ctrl+C came while it began.</summary>
    [Fact]
    public void Ctrl_c_while_the_spinner_begins_is_said_after_it()
    {
        var order = new ConcurrentQueue<string>();
        using var begins = new ManualResetEventSlim();
        using var stop = new CtrlC(() => { });
        var signal = new Thread(() =>
        {
            begins.Wait();
            stop.Once(() => order.Enqueue("cancelled"));
        });
        signal.Start();
        int value = stop.Begin(() =>
        {
            begins.Set();
            Thread.Sleep(100);
            order.Enqueue("the spinner");
            return 3;
        });
        signal.Join();
        Assert.Equal(["the spinner", "cancelled"], order);
        Assert.Equal(3, value);

        stop.Once(() => order.Enqueue("done"));
        Assert.Equal(2, order.Count); // the end is said once
    }
}
