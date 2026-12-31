using System.Runtime.CompilerServices;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A program keeps a part and changes it while a window shows it, for example with a timer. The window hears of it and draws it again.</summary>
public sealed class ChangeTests
{
    /// <summary>Does this on another thread and waits for its end.</summary>
    private static void Elsewhere(Action work) => Task.Run(work).GetAwaiter().GetResult();

    /// <summary>A spinner that does not turn by itself, so only a change makes a new picture.</summary>
    private static Spinner Standing()
    {
        var spinner = new Spinner("Load");
        spinner.Stop();
        return spinner;
    }

    /// <summary>A part, a change of it, and what stands in the picture only after the change.</summary>
    private static readonly Dictionary<string, Func<(UiComponent Part, Action Change, string New)>> All = new()
    {
        ["a bar chart"] = () => new BarChart().Add("London", 8) is var chart ? (chart, () => chart.Set("Leeds", 3), "Leeds") : default,
        ["a bar chart with two series"] = () => new BarChart().Series("Web", "Shop").Add("London", 8, 2) is var chart ? (chart, () => chart.Set("London", 8, 77), "77") : default,
        ["a column chart"] = () => new ColumnChart().Add("London", 8) is var chart ? (chart, () => chart.Add("Leeds", 3), "Leeds") : default,
        ["a gauge"] = () => new Gauge("CPU", 40) is var gauge ? (gauge, () => gauge.Set("CPU", 73), "73") : default,
        ["a share chart"] = () => new ShareChart().Add("London", 8) is var chart ? (chart, () => chart.Set("Leeds", 3), "Leeds") : default,
        ["a line chart"] = () => new LineChart().Add("CPU", 1, 2) is var chart ? (chart, () => chart.Add("Memory", 3, 4), "Memory") : default,
        ["a line chart over time"] = () => new LineChart().Add("CPU", new DateTime(2026, 5, 4), 2) is var chart ? (chart, () => chart.Add("Memory", new DateTime(2026, 5, 5), 3), "Memory") : default,
        ["a scatter chart"] = () => new ScatterChart().Add("London", (1, 2)) is var chart ? (chart, () => chart.Add("Leeds", (2, 3)), "Leeds") : default,
        ["a heatmap"] = () => Heatmap.From(new double[,] { { 1, 2 }, { 3, 4 } }) is var map ? (map, () => map.Rows("London", "Leeds"), "Leeds") : default,
        ["a histogram"] = () => new Histogram(1, 2, 2, 3, 9) is var chart ? (chart, () => chart.Mark(5, "limit"), "limit") : default,
        ["the title of a chart"] = () => new BarChart().Add("London", 8) is var chart ? (chart, () => chart.Title("Towns"), "Towns") : default,
        ["a table"] = () => new Table("Town").Row("London") is var table ? (table, () => table.Row("Leeds"), "Leeds") : default,
        ["the title of a table"] = () => new Table("Town").Row("London") is var table ? (table, () => table.Title("Orders"), "Orders") : default,
        ["a log"] = () => new LogView(5) is var log ? (log, () => log.Add(LogKind.Info, "Leeds"), "Leeds") : default,
        ["the log of the program"] = () => new LogView(5) is var log ? (log, () => log.Log.Info("Leeds"), "Leeds") : default,
        ["a pager"] = () => new Pager().Add("London") is var pager ? (pager, () => pager.Add("Leeds"), "Leeds") : default,
        ["a grid"] = () => new DataGrid<string>(["London"]) is var grid ? (grid, () => grid.Add("Leeds"), "Leeds") : default,
        ["the title of a grid"] = () => new DataGrid<string>("Orders", ["London"]) is var grid ? (grid, () => grid.Title("Towns"), "Towns") : default,
        ["a progress bar"] = () => new ProgressBar("Copy") is var bar ? (bar, () => bar.Advance(40), "40") : default,
        ["the text of a progress bar"] = () => new ProgressBar("Copy") is var bar ? (bar, () => bar.Label("Check"), "Check") : default,
        ["a progress"] = () => new Progress() is var progress && progress.Add("Copy", 10).Pause() is var copy ? (progress, () => copy.Label("Check"), "Check") : default,
        ["the look of a progress"] = () => new Progress() is var progress && progress.Add("Copy", 10).Pause() is not null ? (progress, () => progress.Total("Everything"), "Everything") : default,
        ["a list of steps"] = () => new TaskList().Add("Build", WorkState.Waiting) is var list ? (list, () => list.Add("Test", WorkState.Waiting), "Test") : default,
        ["steps that run"] = () => new TaskList().Add("Build", step => step.Text("12 projects")) is var list ? (list, () => list.Run(), "12 projects") : default,
        ["steps in a group that run"] = () => new TaskList().Group("Test", g => g.Add("Unit", step => step.Text("812 tests"))) is var list ? (list, () => list.Run(), "812 tests") : default,
        ["a status"] = () => new StatusIndicator("Load") is var status ? (status, () => status.Success("Saved"), "Saved") : default,
        ["a spinner"] = () => Standing() is var spinner ? (spinner, () => spinner.Label("Save"), "Save") : default,
        ["steps"] = () => new Steps("Build", "Test") is var steps ? (steps, () => steps.Add("Upload"), "Upload") : default,
        ["a stopwatch"] = () => new TimeCounter("Build").Stop() is var time ? (time, () => time.Lap("Compile"), "Compile") : default,
        ["an area"] = () => new Split("top", "end").Show("top", "London").Show("end", "York") is var split ? (split, () => split["end"].Show("Leeds"), "Leeds") : default,
        ["a hidden area"] = () => new Split("top", "end").Show("top", "London").Show("end", "Leeds").Area("end", a => a.Hide()) is var split ? (split, () => split["end"].Show(), "Leeds") : default,
        ["the title of an area"] = () => new Split("top", "end").Show("top", "London").Show("end", "York") is var split ? (split, () => split["end"].Title("Towns"), "Towns") : default,
        ["the parts of an area"] = () => new Split("top", "end").Show("top", "London") is var split ? (split, () => split["end"].Columns("left", "right"), "right") : default,
    };

    public static TheoryData<string> Kinds => [.. All.Keys];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_change_on_another_thread_is_seen_without_a_key(string kind)
    {
        (UiComponent part, Action change, string news) = All[kind]();
        int pictures = 0;
        UI.Test(() => UI.FullScreen(() =>
        {
            pictures++;
            return part;
        }), keys => keys.Wait(1).Look(window =>
        {
            Assert.DoesNotContain(news, window.Text);
            pictures = 0;
        }).Wait(1).Look(_ =>
        {
            Assert.Equal(0, pictures); // nothing has changed
            Elsewhere(change);
        }).Wait(1).See(news).Look(_ => Assert.Equal(1, pictures)).Type("q"), 60, 14);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void It_is_seen_in_a_part_of_a_part_too(string kind)
    {
        (UiComponent part, Action change, string news) = All[kind]();
        Split board = new Split("head", "main").Area("head", a => a.Size(1)).Show("head", "Board").Show("main", new Pane(part).Title("Now"));
        UI.Test(() => UI.FullScreen(board), keys => keys.Look(_ => Elsewhere(change)).Wait(1).See(news).Type("q"), 70, 20);
    }

    [Fact]
    public void A_thousand_changes_are_one_picture()
    {
        int pictures = 0;
        var chart = new LineChart().Last(60);
        var bar = new ProgressBar("Copy").Max(1000);
        UI.Test(() => UI.FullScreen(() =>
        {
            pictures++;
            return new Stack(chart, bar);
        }), keys => keys.Look(_ => Elsewhere(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                chart.Add("CPU", i);
                bar.Advance();
            }
        })).Wait(1).See("100%").Look(_ => Assert.Equal(2, pictures)).Type("q"), 60, 14);
    }

    [Fact]
    public void Everybody_who_looks_at_a_part_sees_the_change()
    {
        var chart = new BarChart().Add("London", 8);
        MemoryScreen ann = new(40, 8), evan = new(40, 8);
        var moment = TimeSpan.FromMilliseconds(50);
        ann.Run(() => UI.FullScreen(first =>
        {
            first.Show(chart);
            evan.Run(() => UI.FullScreen(second =>
            {
                second.Show(chart);
                Elsewhere(() => chart.Set("Leeds", 3));
                first.Wait(moment);
                second.Wait(moment);
                Assert.Contains("Leeds", ann.Text);
                Assert.Contains("Leeds", evan.Text);
            }));
            Elsewhere(() => chart.Set("York", 5)); // now only one window is there
            first.Wait(moment);
            Assert.Contains("York", ann.Text);
        }));
    }

    [Fact]
    public void A_part_that_is_not_shown_any_more_asks_for_no_picture()
    {
        int pictures = 0;
        bool isShown = true;
        var chart = new BarChart().Add("London", 8);
        UI.Test(() => UI.FullScreen(() =>
        {
            pictures++;
            return isShown ? chart : "Nothing";
        }, window => window.On("h", "hide", () => isShown = false)), keys =>
        {
            keys.See("London").Type("h").See("Nothing");
            Change(); // the window has shown it since the last change, so this one can still make a picture
            keys.Look(_ => pictures = 0);
            for (int i = 0; i < 5; i++) Change();
            keys.Look(_ => Assert.Equal(0, pictures)).Type("q");

            void Change() => keys.Look(_ => Elsewhere(() => chart.Set("London", 9))).Wait(1);
        });
    }

    /// <summary>The last part of a picture. It wants the height, so a stack draws it after the others.</summary>
    private sealed class Late(Action work) : UiPart
    {
        protected override UiComponent Build()
        {
            work();
            return new Split("end").Show("end", "end");
        }
    }

    [Theory]
    [InlineData("before it is drawn")]
    [InlineData("after it was drawn")]
    public void What_the_picture_changes_itself_does_not_hide_the_next_change(string when)
    {
        int pictures = 0;
        var chart = new BarChart().Add("London", 8);
        UI.Test(() => UI.FullScreen(() =>
        {
            pictures++;
            return when == "before it is drawn" ? chart.Title("Towns") : new Stack(chart, new Late(() => chart.Title("Towns")));
        }), keys =>
        {
            keys.Wait(1).Look(_ => Assert.Equal(1, pictures)); // or it would never end
            for (int i = 1; i <= 3; i++)
            {
                int now = i;
                keys.Look(_ => Elsewhere(() => chart.Set($"town {now}", 3))).Wait(1).See($"town {now}").Look(_ => Assert.Equal(1 + now, pictures));
            }

            keys.Type("q");
        }, 40, 12);
    }

    [Fact]
    public void A_closed_window_is_forgotten()
    {
        var chart = new BarChart().Add("London", 8);
        WeakReference[] windows = [.. Enumerable.Range(0, 20).Select(_ => Closed(chart))];
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.InRange(windows.Count(window => window.IsAlive), 0, 2);
        GC.KeepAlive(chart);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Closed(UiComponent part)
        {
            WeakReference? window = null;
            new MemoryScreen(40, 8).Run(() => UI.FullScreen(screen =>
            {
                screen.Show(part);
                window = new WeakReference(screen);
            }));
            return window!;
        }
    }

    // ---------- several threads ----------

    /// <summary>A part, and a change that several threads make at the same time. In which order does not matter.</summary>
    private static readonly Dictionary<string, Func<(UiComponent Part, Action<int> Change)>> Shared = new()
    {
        ["a bar chart"] = () => new BarChart().Add("London", 8) is var chart ? (chart, _ => chart.Add("Leeds", 3).Set("London", 5)) : default,
        ["a column chart"] = () => new ColumnChart().Add("London", 8) is var chart ? (chart, _ => chart.Add("Leeds", 3).Set("London", 5)) : default,
        ["a gauge"] = () => new Gauge("CPU", 40) is var gauge ? (gauge, _ => gauge.Add("Memory", 73).Set("CPU", 50)) : default,
        ["a share chart"] = () => new ShareChart().Add("London", 8) is var chart ? (chart, _ => chart.Add("Leeds", 3).Set("London", 5)) : default,
        ["a sorted chart"] = () => new BarChart().Add("London", 8) is var chart ? (chart, _ => chart.Add("Leeds", 3).Sorted()) : default,
        ["a line chart"] = () => new LineChart() is var chart ? (chart, _ => chart.Add("CPU", 3, 1, 3)) : default,
        ["a line chart over time"] = () => new LineChart() is var chart ? (chart, n => chart.Add("CPU", new DateTime(2026, 5, 4).AddMinutes(n), n)) : default,
        ["a scatter chart"] = () => new ScatterChart() is var chart ? (chart, n => chart.Add("Towns", (n, n))) : default,
        ["the limits of a chart"] = () => new LineChart().Add("CPU", 1, 9) is var chart ? (chart, _ => chart.Limit(5, "limit")) : default,
        ["a histogram"] = () => new Histogram(1, 2, 2, 3, 9) is var chart ? (chart, _ => chart.Mark(5, "limit")) : default,
        ["a table"] = () => new Table("Town").Row("London") is var table ? (table, _ => table.Row("Leeds")) : default,
        ["a pager"] = () => new Pager() is var pager ? (pager, _ => pager.Add("Leeds")) : default,
        ["a grid"] = () => new DataGrid<string>(["London"]) is var grid ? (grid, _ => grid.Add("Leeds")) : default,
        ["a progress bar"] = () => new ProgressBar("Copy").Max(4 * Times) is var bar ? (bar, _ => bar.Advance()) : default,
        ["a progress"] = () => new Progress() is var progress && progress.Add("Copy", 10 * Times) is var copy ? (progress, _ => copy.Advance()) : default,
        ["steps"] = () => new Steps("Build") is var steps ? (steps, n => steps.Add("Test").Failed(1 + n % 3).Skipped(4 + n % 3)) : default,
    };

    private const int Times = 300; // for each thread

    public static TheoryData<string> SharedKinds => [.. Shared.Keys];

    [Theory]
    [MemberData(nameof(SharedKinds))]
    public async Task Several_threads_change_it_while_it_is_drawn(string kind)
    {
        (UiComponent part, Action<int> change) = Shared[kind]();
        using var begin = new Barrier(5);
        Task[] others = [.. Enumerable.Range(0, 4).Select(thread => Task.Run(() =>
        {
            begin.SignalAndWait();
            for (int i = 0; i < Times; i++) change(thread * Times + i);
        }))];
        Task all = Task.WhenAll(others);
        begin.SignalAndWait();
        do Assert.NotEmpty(part.Fill(60, 14));
        while (!all.IsCompleted);
        await all;
        (UiComponent alone, Action<int> same) = Shared[kind]();
        for (int i = 0; i < 4 * Times; i++) same(i);
        Assert.Equal(alone.ToText(60), part.ToText(60)); // nothing is lost
    }
}
