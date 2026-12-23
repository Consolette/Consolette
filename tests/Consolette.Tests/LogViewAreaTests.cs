using Xunit;

namespace Consolette.Tests;

/// <summary>A log in an area of a window, and what the user can reach in it.</summary>
public class LogViewAreaTests
{
    private static LogView Filled(int lines, int rows = 0)
    {
        LogView view = new LogView(rows).Style(LogStyles.Signs);
        for (int i = 1; i <= lines; i++) view.Add(LogKind.Info, $"line {i}");
        return view;
    }

    private static string[] Lines(UiComponent area) => Lines(area.ToText(40));

    private static string[] Lines(string text) => [.. text.Split('\n').Select(row => row.Trim('│', '┃', ' ')).Where(row => row.StartsWith("i line", StringComparison.Ordinal))];

    private static string[] Named(int from, int to) => [.. Enumerable.Range(from, to - from + 1).Select(i => $"i line {i}")];

    [Fact]
    public void Alone_it_has_eight_rows_and_in_an_area_as_many_as_fit()
    {
        LogView view = Filled(200);
        Assert.Equal(Named(193, 200), Lines(view));
        Assert.Equal(Named(189, 200), Lines(new Split("top", "log").Show("log", view).Show("top", "x").Area("top", area => area.Size(1)).Height(14)));
        Assert.Equal(Named(197, 200), Lines(new Pane(view).Height(6)));
    }

    [Fact]
    public void Between_the_lines_of_a_program_it_does_not_take_the_window()
    {
        var screen = new MemoryScreen(40, 24);
        screen.Run(() => UI.Live(new Stack(new Pane(Filled(200)), "below"), () =>
        {
            screen.Wait(0.2);
            Assert.Equal(Named(193, 200), Lines(screen.Text));
        }));
        Assert.Equal(11, screen.Text.TrimEnd().Split('\n').Length);
    }

    [Fact]
    public void A_number_is_the_most_it_shows()
    {
        Assert.Equal(Named(196, 200), Lines(new Pane(Filled(200, 5)).Height(12)));
        Assert.Equal(Named(199, 200), Lines(new Pane(Filled(200, 5)).Height(4))); // the newest ones, also when the area is lower
    }

    [Fact]
    public void It_scrolls_from_the_newest_line_to_the_oldest()
    {
        LogView view = Filled(200);
        Pager log = view.Scroll();
        Split area = new Split("log").Show("log", log).Height(13);
        Assert.Equal(Named(188, 200), Lines(area));
        view.Add(LogKind.Info, "line 201");
        Assert.Equal(Named(189, 201), Lines(area));
        log.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.Home, false, false, false));
        Assert.Equal(Named(1, 13), Lines(area));
        view.Add(LogKind.Info, "line 202");
        Assert.Equal(Named(1, 13), Lines(area)); // who reads the old lines is not moved
        log.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.End, false, false, false));
        Assert.Equal(Named(190, 202), Lines(area));
    }

    [Fact]
    public void Only_the_last_ten_thousand_lines_stay()
    {
        LogView view = Filled(25_000);
        Pager log = view.Scroll();
        Split area = new Split("log").Show("log", log).Height(5);
        Assert.Equal(Named(24_996, 25_000), Lines(area));
        log.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.Home, false, false, false));
        int first = int.Parse(Lines(area)[0].Split(' ')[^1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(25_000 - first, 9_999, 11_000);
    }

    [Fact]
    public void A_long_log_is_drawn_fast()
    {
        LogView view = Filled(10_000);
        Split area = new Split("log").Show("log", view.Scroll()).Height(20);
        _ = area.ToText(60);
        Speed.AssertFast(100, () => view.Add(LogKind.Info, "one more"));
        Speed.AssertFast(100, () => area.ToText(60));
    }

    [Fact]
    public void The_title_and_the_looks_stay_when_it_scrolls()
    {
        LogView view = Filled(50).Title("Server").Highlight("line", Tone.Error);
        string text = new Split("log").Show("log", view.Scroll()).Height(6).ToText(40);
        Assert.StartsWith("Server", text, StringComparison.Ordinal);
        Assert.Contains("i line 50", text, StringComparison.Ordinal);
        Assert.Contains("no lines yet", new LogView().Scroll().ToText(30), StringComparison.Ordinal);
        Assert.Contains("no lines yet", view.Clear().Scroll().ToText(30), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lines_from_other_threads_come_while_it_is_drawn()
    {
        var view = new LogView();
        Pager log = view.Scroll();
        Split area = new Split("log").Show("log", log).Height(9);
        Task writers = Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            for (int i = 0; i < 4000; i++) view.Log.Info($"line {i}");
        })));
        while (!writers.IsCompleted) _ = area.ToText(40);
        await writers;
        Assert.Equal(9, area.ToText(40).TrimEnd().Split('\n').Length);
    }
}
