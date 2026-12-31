namespace Consolette.Tests;

/// <summary>The thread that reads the keys while something moves.</summary>
public sealed class KeyWatchTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(20);

    /// <summary>A program that is started right after a progress needs the terminal for itself, also when a busy computer has stopped the thread in a look.</summary>
    [Fact]
    public void After_the_end_nobody_looks_for_a_key_any_more()
    {
        using var begun = new ManualResetEventSlim();
        int looking = 0, looks = 0;
        var watch = new KeyWatch(() => true, (out ConsoleKeyInfo key) =>
        {
            key = default;
            Interlocked.Exchange(ref looking, 1);
            begun.Set();
            Thread.Sleep(100);
            Interlocked.Increment(ref looks);
            Interlocked.Exchange(ref looking, 0);
            return false;
        }, _ => { });
        Assert.True(begun.Wait(Long));
        watch.Dispose();
        int before = Volatile.Read(ref looks);
        Assert.Equal(0, Volatile.Read(ref looking));
        Thread.Sleep(150);
        Assert.Equal((0, before), (Volatile.Read(ref looking), Volatile.Read(ref looks)));
    }

    [Fact]
    public void The_end_does_not_wait_for_the_work_of_a_key()
    {
        using ManualResetEventSlim pressed = new(), goOn = new(), done = new();
        var watch = new KeyWatch(() => true, (out ConsoleKeyInfo key) =>
        {
            key = new ConsoleKeyInfo('s', ConsoleKey.S, false, false, false);
            return true;
        }, _ =>
        {
            pressed.Set();
            goOn.Wait(Long);
            done.Set();
        });
        Assert.True(pressed.Wait(Long));
        watch.Dispose();
        Assert.False(done.IsSet);
        goOn.Set();
        Assert.True(done.Wait(Long));
    }

    /// <summary>A server goes on after the program of a person, so the thread must not stay there for something that this program has never ended.</summary>
    [Fact]
    public void It_ends_with_the_connection()
    {
        Thread? reader = null;
        using var begun = new ManualResetEventSlim();
        var keys = new StreamKeys();
        _ = new KeyWatch(() =>
        {
            reader = Thread.CurrentThread;
            begun.Set();
            return true;
        }, keys.TryReadNow, _ => { }, keys);
        Assert.True(begun.Wait(Long));
        Assert.False(reader!.Join(100));
        keys.End();
        Assert.True(reader.Join(Long));
    }

    [Fact]
    public void Nobody_looks_while_nobody_wants_a_key()
    {
        int looks = 0;
        using (new KeyWatch(() => false, (out ConsoleKeyInfo key) => { key = default; looks++; return false; }, _ => { })) Thread.Sleep(100);
        Assert.Equal(0, looks);
    }
}
