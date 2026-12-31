using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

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

    [Fact]
    public void A_command_that_has_just_begun_gets_a_signal_that_waits_long_for_its_turn()
    {
        if (OperatingSystem.IsWindows()) return; // there the system tells every program of the window

        // A program that begins in the background, as here in tools/check.sh, knows no Ctrl+C. So this looks at who gets it.
        var got = new List<int>();
        using var stop = new CtrlC(() => { }) { GiveTo = got.Add };
        using var busy = new ManualResetEventSlim();
        using Process command = stop.Begin(() => Process.Start("/bin/sleep", "30"), begun => begun);
        try
        {
            var other = new Thread(() => stop.Begin(() =>
            {
                busy.Set();
                Thread.Sleep(900);
                return 0;
            }));
            other.Start();
            busy.Wait();
            stop.Came(PosixSignal.SIGINT, () => Assert.Equal([command.Id], got)); // before the last line is there
            other.Join();
            Assert.Equal([command.Id], got);
        }
        finally
        {
            command.Kill();
        }
    }
}
