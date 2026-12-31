using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>When a window draws its next picture: not without end, not more often than somebody can see, and never too late.</summary>
public sealed class FullScreenPicturesTests
{
    private const int TooMany = 1000;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>Counts the pictures. A window that draws without end does not read keys, so only an error ends it.</summary>
    private sealed class Counter
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public int Next() => Interlocked.Increment(ref _count) is var now && now < TooMany ? now : throw new InvalidOperationException("The window draws without end.");
    }

    /// <summary>Another thread does this now. A task would not do: whoever waits for it can run it himself.</summary>
    private static void Elsewhere(Action work)
    {
        var thread = new Thread(() => work());
        thread.Start();
        thread.Join();
    }

    /// <summary>What a program can change in the function that makes the picture.</summary>
    private static readonly Dictionary<string, Func<(UiComponent Shown, Action<int> Change)>> Changes = new()
    {
        ["a line of a log"] = () =>
        {
            var log = new LogView(5);
            return (log, n => log.Add(LogKind.Info, $"tick {n}"));
        },
        ["the log of the program"] = () =>
        {
            var log = new LogView();
            return (new Split("log").Show("log", log.Scroll()), n => log.Log.Info($"tick {n}"));
        },
        ["a line of a pager"] = () =>
        {
            Pager pager = new Pager().Follow();
            return (pager, n => pager.Add($"tick {n}"));
        },
        ["a row of a table"] = () =>
        {
            var table = new Table("Name");
            return (table, n => table.Row($"tick {n}"));
        },
        ["a bar of a chart"] = () =>
        {
            var chart = new BarChart();
            return (chart, n => chart.Add($"tick {n}", n));
        },
        ["an area of the window"] = () =>
        {
            var split = new Split("main");
            return (split, n => split["main"].Show($"tick {n}"));
        },
        ["the data of a grid"] = () =>
        {
            var grid = new DataGrid<string>(["tick 0"]).Column("Name", x => x);
            return (grid, n => grid.Replace($"tick {n}"));
        },
    };

    public static TheoryData<string> Kinds => [.. Changes.Keys];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void What_the_picture_changes_itself_does_not_ask_for_the_next_one(string kind)
    {
        (UiComponent shown, Action<int> change) = Changes[kind]();
        var pictures = new Counter();
        UI.Test(() => UI.FullScreen(() =>
        {
            change(pictures.Next());
            return shown;
        }, keys => keys.On("F5", "again", () => { })), keys => keys.Press(ConsoleKey.F5).Press(ConsoleKey.F5).Look(window => Assert.Contains($"tick {pictures.Count}", window.Text)).Type("q"), 60, 12);
        Assert.InRange(pictures.Count, 3, 4); // one for every key, and one more when the grid gets the focus
    }

    /// <summary>A program whose picture makes another thread ask for the next one, every time.</summary>
    private static readonly Dictionary<string, Action<Counter>> Restless = new()
    {
        ["a log"] = pictures =>
        {
            var log = new LogView(5);
            UI.FullScreen(() =>
            {
                int now = pictures.Next();
                return new Stack(log, new Late(() => Elsewhere(() => log.Add(LogKind.Info, $"tick {now}"))));
            });
        },
        ["refresh"] = pictures => UI.FullScreen(screen => screen.Run(() =>
        {
            Elsewhere(screen.Refresh);
            return $"tick {pictures.Next()}";
        })),
        ["a loop of its own"] = pictures => UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                Elsewhere(screen.Refresh);
                return $"tick {pictures.Next()}";
            });
            while (screen.ReadKey(TimeSpan.FromMilliseconds(20)) is not { Key: ConsoleKey.Q }) screen.Refresh();
        }),
        ["a question on the window"] = pictures => UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                Elsewhere(screen.Refresh);
                return $"tick {pictures.Next()}";
            });
            UI.Ask("Name");
        }),
        ["no pause"] = pictures => UI.FullScreen(() => $"tick {pictures.Next()}", every: TimeSpan.Zero),
        ["no pause with keys"] = pictures => UI.FullScreen(() => $"tick {pictures.Next()}", keys => keys.On("r", "reload", () => { }), every: TimeSpan.Zero),
    };

    public static TheoryData<string> RestlessKinds => [.. Restless.Keys];

    [Theory]
    [MemberData(nameof(RestlessKinds))]
    public async Task Keys_are_read_between_two_pictures_and_there_are_not_too_many(string kind)
    {
        var pictures = new Counter();
        using var person = new RemotePerson(60);
        long start = Environment.TickCount64;
        Task program = person.Runs(() => Restless[kind](pictures));
        person.Sees("tick 5").Types("q\r");
        await program.WaitAsync(Patience);
        long time = Environment.TickCount64 - start;
        Assert.True(pictures.Count <= time / 7 + 5, $"{pictures.Count} pictures in {time} ms"); // at most two in 16 ms, however slow the computer is
    }

    [Fact]
    public async Task Ctrl_C_ends_a_window_that_always_wants_a_new_picture()
    {
        var pictures = new Counter();
        using var person = new RemotePerson(60);
        Task program = person.Runs(() => Restless["a log"](pictures));
        person.Sees("tick 5").Types("\x03");
        await program.WaitAsync(Patience);
    }

    [Fact]
    public async Task A_line_that_another_thread_writes_while_a_picture_is_drawn_comes_soon()
    {
        var log = new LogView(5);
        bool first = true;
        using var person = new RemotePerson(60);
        Task program = person.Runs(() => UI.FullScreen(() => new Stack(log, new Late(() =>
        {
            if (!first) return;
            first = false;
            Elsewhere(() => log.Add(LogKind.Info, "from outside")); // the log is already in this picture
        }))));
        person.Sees("from outside").Types("q");
        await program.WaitAsync(Patience);
    }

    /// <summary>The last part of a picture. It wants the height as a log does, so a stack draws it after the log.</summary>
    private sealed class Late(Action work) : UiPart
    {
        protected override UiComponent Build()
        {
            work();
            return new Split("end").Show("end", "end");
        }
    }

    [Fact]
    public void A_change_while_a_picture_is_drawn_comes_soon_also_when_nobody_waits_for_a_key()
    {
        string text = "old";
        bool first = true;
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                string now = text;
                if (!first) return now;
                first = false;
                Elsewhere(() =>
                {
                    text = "new";
                    screen.Refresh();
                });
                return now;
            });
            memory.Wait(0.05); // the program works, and time passes
            Assert.Equal("new", memory.Text);
        }));
    }

    [Fact]
    public void A_picture_that_fails_beside_the_work_is_tried_again()
    {
        int pictures = 0;
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                int now = ++pictures;
                if (now == 1) Elsewhere(screen.Refresh);
                return now == 2 ? throw new InvalidOperationException("The list has changed.") : $"picture {now}";
            });
            memory.Wait(0.05);
            Assert.Equal("picture 1", memory.Text);
            screen.Wait(TimeSpan.FromMilliseconds(20)); // looks again at the end of this time
            Assert.Equal("picture 3", memory.Text);
        }));
    }

    [Fact]
    public void A_line_of_another_thread_does_not_make_the_window_empty_first()
    {
        var log = new LogView(5);
        var pictures = new Counter();
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen =>
        {
            for (int i = 1; i <= 5; i++)
            {
                screen.Show(() =>
                {
                    int now = pictures.Next();
                    Elsewhere(() => log.Add(LogKind.Info, $"line {now}"));
                    return log;
                });
            }

            Assert.Single(memory.Codes.Split("\x1b[2J").Skip(1)); // only the first picture is drawn completely
        }));
    }

    /// <summary>A window ended now and then with "millisecondsTimeout ('-5') must be greater than or equal to '-1'", and with -1 it slept for ever.</summary>
    [Theory]
    [InlineData(100, 0, 16)]
    [InlineData(100, 90, 10)]
    [InlineData(100, 99, 1)]
    [InlineData(100, 100, 0)]
    [InlineData(100, 101, 0)]
    [InlineData(100, 5000, 0)]
    [InlineData(0, 0, 0)]
    [InlineData(-1, 5000, 16)]
    public void The_rest_until_the_next_look_is_never_below_zero(int timeout, long passed, int rest) =>
        Assert.Equal(rest, new UiScreen.Waiting(TimeSpan.FromMilliseconds(timeout)).RestAfter(passed));

    [Fact]
    public void Without_a_time_a_window_looks_again_and_again() => Assert.Equal(16, new UiScreen.Waiting(null).RestAfter(1_000_000));
}
