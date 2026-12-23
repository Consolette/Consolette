using System.Diagnostics;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>What goes wrong around something that moves: a closed connection, a component with a fault, a lock of the program.</summary>
public sealed class MotionFaultTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    /// <summary>The other side of a connection. It can be closed in the middle.</summary>
    private sealed class Line : MemoryStream
    {
        private volatile Exception? _fault;
        private volatile bool _used;

        public void Breaks(Exception fault) => _fault = fault;

        /// <summary>Waits until something is written after this moment.</summary>
        public void Waits()
        {
            _used = false;
            Assert.True(SpinWait.SpinUntil(() => _used, Long), "nothing is written");
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _used = true;
            if (_fault is { } fault) throw fault;
            base.Write(buffer);
        }
    }

    public static TheoryData<Exception> Faults => [new ObjectDisposedException("stream"), new IOException("gone"), new InvalidOperationException("closed"), new NotSupportedException()];

    [Theory]
    [MemberData(nameof(Faults))]
    public void A_connection_that_is_closed_does_not_end_the_program(Exception fault)
    {
        using var line = new Line();
        bool ended = false;
        UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => (40, 10)), () => UI.Status("Working", () =>
        {
            line.Waits();
            line.Breaks(fault);
            line.Waits(); // an error in the thread of the pictures would end the test run
            UI.Ok("nobody sees it");
            ended = true;
        }));
        Assert.True(ended);
    }

    [Fact]
    public void After_a_closed_connection_every_write_says_the_same_error()
    {
        using var line = new Line();
        line.Breaks(new ObjectDisposedException("stream"));
        Assert.Throws<IOException>(() => UI.WriteTo(UiOutput.Terminal(line, Stream.Null), () => UI.Ok("hello")));
    }

    [Fact]
    public void A_size_that_fails_later_does_not_end_the_program()
    {
        using var line = new Line();
        bool fails = false;
        int asked = 0;
        UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => !Volatile.Read(ref fails) ? (40, 10) : throw new InvalidOperationException($"no window {asked++}")), () => UI.Status("Working", () =>
        {
            line.Waits();
            Volatile.Write(ref fails, true);
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref asked) > 1, Long));
        }));
        Assert.Contains("Working", System.Text.Encoding.UTF8.GetString(line.ToArray()));
    }

    [Fact]
    public void A_size_that_fails_gives_the_terminal_back_also_beside_a_guide()
    {
        using var line = new Line();
        bool fails = false;
        UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => !Volatile.Read(ref fails) ? (40, 10) : throw new InvalidOperationException("no window")), () => UI.Guide("Setup", _ => UI.Status("Working", () =>
        {
            line.Waits();
            Volatile.Write(ref fails, true);
        })));
        string all = System.Text.Encoding.UTF8.GetString(line.ToArray());
        Assert.Contains("✓", all);
        Assert.True(all.LastIndexOf("\e[?25h", StringComparison.Ordinal) > all.LastIndexOf("\e[?25l", StringComparison.Ordinal), "the cursor stays hidden");
    }

    [Fact]
    public void A_message_on_a_full_screen_survives_a_closed_connection()
    {
        using var line = new Line();
        UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => (40, 10)), () => UI.FullScreen(screen =>
        {
            screen.Show("page");
            screen.Toast(new Toast("Saved").Stays(TimeSpan.FromMilliseconds(300)));
            line.Breaks(new ObjectDisposedException("stream"));
            line.Waits(); // the clock of the message
            Thread.Sleep(250);
        }));
    }

    [Fact]
    public void The_lines_of_a_progress_survive_an_output_that_is_closed()
    {
        // A new task is written a moment later by a timer.
        var writer = new StringWriter();
        UI.WriteTo(UiOutput.To(new Closed(writer)), () =>
        {
            var progress = new Progress().Begin(UI.Output);
            progress.Add("Copy");
            Thread.Sleep(400);
        });
        Assert.Equal("", writer.ToString());
    }

    private sealed class Closed(TextWriter inner) : TextWriter
    {
        public override System.Text.Encoding Encoding => inner.Encoding;

        public override void Write(char value) => throw new ObjectDisposedException("writer");
    }

    // ------------------------------------------------------------------ a lock of the program

    /// <summary>A component that locks the data of the program while it is drawn.</summary>
    private sealed class Locked(List<string> data, ManualResetEventSlim? drawn = null) : UiPart
    {
        protected override UiComponent Build()
        {
            drawn?.Set();
            lock (data) return $"{data.Count} items";
        }
    }

    [Fact]
    public async Task Work_that_holds_a_lock_can_use_everything_that_moves()
    {
        using var line = new Line();
        var data = new List<string>();
        Task work = Task.Run(() => UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => (40, 20)), () => UI.Live(new Locked(data), () =>
        {
            for (int i = 0; i < 12; i++)
            {
                lock (data)
                {
                    data.Add($"item {i}");
                    Thread.Sleep(60); // now the next picture waits for this lock
                    UI.Toast($"added {i}");
                    UI.Toast(new Toast(new Locked(data)));
                    using LiveStatus status = UI.Status("checking");
                    using (status.Pause()) UI.Say("a line");
                    UI.Progress("Copy", 2, task => task.Advance());
                }
            }
        })));
        await work.WaitAsync(Long); // The work and the picture wait for each other when this takes too long
        Assert.Contains("12 items", System.Text.Encoding.UTF8.GetString(line.ToArray()));
    }

    [Fact]
    public async Task Work_that_ends_with_a_lock_leaves_its_last_picture()
    {
        using var line = new Line();
        var data = new List<string>();
        using var drawn = new ManualResetEventSlim();
        Task work = Task.Run(() => UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => (40, 20)), () =>
        {
            lock (data)
            {
                UI.Live(new Locked(data, drawn), () =>
                {
                    drawn.Wait(); // the thread of the pictures waits for the lock now
                    data.Add("one");
                });
            }
        }));
        await work.WaitAsync(Long); // The end and the picture wait for each other when this takes too long
        Assert.Contains("1 items", System.Text.Encoding.UTF8.GetString(line.ToArray()));
    }

    [Fact]
    public async Task A_message_on_a_full_screen_can_lock_the_data_too()
    {
        using var line = new Line();
        var data = new List<string>();
        Task work = Task.Run(() => UI.WriteTo(UiOutput.Terminal(line, Stream.Null, () => (40, 20)), () => UI.FullScreen(screen =>
        {
            screen.Show("page");
            for (int i = 0; i < 6; i++)
            {
                lock (data)
                {
                    screen.Toast(new Toast(new Locked(data)).Style(ToastStyles.Timer));
                    Thread.Sleep(150); // now the clock of the messages waits for this lock
                }
            }
        })));
        await work.WaitAsync(Long); // The work and the messages wait for each other when this takes too long
    }

    // ------------------------------------------------------------------ messages with a fault

    private sealed class Faulty(Func<bool> fails) : UiPart
    {
        protected override UiComponent Build() => fails() ? throw new InvalidOperationException("my message has a fault") : "all is well";
    }

    [Fact]
    public void A_fault_in_a_message_comes_to_the_one_who_shows_it()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() => UI.Status("Working", () =>
        {
            Assert.Throws<InvalidOperationException>(() => UI.Toast(new Toast(new Faulty(() => true))));
            screen.Wait(0.5);
        }));
        Film.Shows("✓ Working  0.5 s", screen);
        Film.IsGivenBack(screen);

        screen = new MemoryScreen(40, 10);
        screen.Run(() => UI.FullScreen(window =>
        {
            window.Show("page");
            Assert.Throws<InvalidOperationException>(() => window.Toast(new Toast(new Faulty(() => true))));
            screen.Wait(0.5);
            Assert.Equal("page", screen.Text);
        }));
    }

    [Fact]
    public void A_message_whose_fault_comes_later_keeps_its_last_rows()
    {
        bool fails = false;
        var screen = new MemoryScreen(40, 10);
        screen.Run(() => UI.Status("Working", () =>
        {
            UI.Toast(new Toast(new Faulty(() => fails)));
            fails = true;
            screen.Wait(0.2);
            Assert.Contains("all is well", screen.Text);
            Assert.Contains("Working", screen.Text);
        }));
        Assert.Contains("✓ Working", screen.Text);
        Film.IsGivenBack(screen);
    }
}
