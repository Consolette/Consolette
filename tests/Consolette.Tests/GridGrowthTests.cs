using System.Globalization;

namespace Consolette.Tests;

/// <summary>Rows that come while a table is open, for example the lines of a log.</summary>
public sealed class GridGrowthTests
{
    private const ConsoleKey Up = ConsoleKey.UpArrow, Down = ConsoleKey.DownArrow, End = ConsoleKey.End;

    private sealed record Order(int Id, string City);

    private static Order[] Orders(int from, int to) => [.. Enumerable.Range(from, to - from + 1).Select(id => new Order(id, id % 2 == 0 ? "Leeds" : "London"))];

    private static DataGrid<Order> Grid(int count) => new DataGrid<Order>(Orders(1, count)).ViewOnly();

    /// <summary>The table in an area that is this high.</summary>
    private static string[] Lines<T>(DataGrid<T> grid, int width, int height) => [.. grid.Fill(width, height).Select(row => string.Concat(row.Select(part => part.Text)).TrimEnd())];

    /// <summary>The numbers of the orders that are seen, the one with the pointer in brackets, and what the last line says.</summary>
    private static string Seen(DataGrid<Order> grid, int height = 6)
    {
        string[] lines = Lines(grid, 76, height);
        IEnumerable<string> rows = lines[2..^1].Select(line => line.Split([' ', '┃', '│'], StringSplitOptions.RemoveEmptyEntries)).Select(parts => parts[0] == "❯" ? $"[{parts[1]}]" : parts[0]);
        return $"{string.Join(' ', rows)} | {lines[^1].Split("    ")[0].Split("  sorted by")[0].Trim()}";
    }

    [Fact]
    public void Added_rows_stand_at_the_end_and_the_cursor_stays()
    {
        DataGrid<Order> grid = Grid(2).Press(Down).Add(new Order(3, "Durham"));
        Shown.Is("""
                Id  City
              ────────────
                 1  London
            ❯    2  Leeds
                 3  Durham
             2 of 3    Enter details   q close   type to filter   Ctrl+S sort by Id
            """, grid, 74);
        Assert.Equal(5, grid.Add(Orders(4, 5)).VisibleItems.Count);
    }

    [Fact]
    public void A_table_that_follows_stays_at_the_last_row()
    {
        DataGrid<Order> grid = Grid(9).Follow();
        Assert.Equal("7 8 [9] | 9 of 9  following", Seen(grid));
        Assert.Equal("10 11 [12] | 12 of 12  following", Seen(grid.Add(Orders(10, 12))));
        Assert.Equal("11 12 [13] | 13 of 13  following", Seen(grid.Add(Orders(13, 13))));
    }

    [Fact]
    public void Who_goes_up_reads_in_peace_and_End_follows_again()
    {
        DataGrid<Order> grid = Grid(9).Follow();
        Seen(grid);
        Assert.Equal("7 [8] 9 | 8 of 9", Seen(grid.Press(Up)));
        Assert.Equal("7 [8] 9 | 8 of 10  1 new row", Seen(grid.Add(Orders(10, 10))));
        Assert.Equal("7 [8] 9 | 8 of 12  3 new rows", Seen(grid.Add(Orders(11, 12))));
        Assert.Contains("End follow", Lines(grid, 100, 6)[^1], StringComparison.Ordinal);
        Assert.Equal("10 11 [12] | 12 of 12  following", Seen(grid.Press(End)));
        Assert.Equal("11 12 [13] | 13 of 13  following", Seen(grid.Add(Orders(13, 13))));
        Assert.DoesNotContain("End follow", Lines(grid, 100, 6)[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void The_arrow_follows_again_at_the_last_row()
    {
        DataGrid<Order> grid = Grid(3).Follow().Press(Up).Press(Up).Press(Down);
        Assert.Equal("1 [2] 3 4 | 2 of 4  1 new row", Seen(grid.Add(Orders(4, 4)), 7));
        Assert.Equal("1 2 3 [4] | 4 of 4  following", Seen(grid.Press(Down).Press(Down), 7));
        Assert.Equal("2 3 4 [5] | 5 of 5  following", Seen(grid.Add(Orders(5, 5)), 7));
    }

    [Fact]
    public void A_filter_shows_the_newest_row_that_fits()
    {
        DataGrid<Order> grid = Grid(9).Follow().Type("leeds");
        Assert.Equal([2, 4, 6, 8], grid.VisibleItems.Select(order => order.Id));
        Assert.Equal(8, grid.CurrentItem!.Id);
        Assert.Equal(12, grid.Add(Orders(10, 13)).CurrentItem!.Id);
        Assert.Equal([2, 4, 6, 8, 10, 12], grid.VisibleItems.Select(order => order.Id)); // the filter stays
        Assert.Equal(13, grid.Press(ConsoleKey.Escape).CurrentItem!.Id);
        Assert.Equal(14, grid.Add(Orders(14, 14)).CurrentItem!.Id);
    }

    [Fact]
    public void Who_reads_an_old_row_finds_it_again_after_a_filter()
    {
        DataGrid<Order> grid = Grid(9).Follow().Press(ConsoleKey.Home).Press(Down).Type("leeds");
        Assert.Equal(2, grid.Add(Orders(10, 13)).CurrentItem!.Id);
        Assert.Equal(2, grid.Press(ConsoleKey.Escape).CurrentItem!.Id);
        Assert.Equal(2, grid.Add(Orders(14, 14)).CurrentItem!.Id);
    }

    [Fact]
    public void Marked_rows_stand_still_until_they_are_copied()
    {
        DataGrid<Order> grid = Grid(9).Follow().Press(ConsoleKey.A, ConsoleModifiers.Control);
        Assert.Equal(9, grid.Add(Orders(10, 20)).MarkedItems.Count);
        Assert.Equal(9, grid.CurrentItem!.Id);
        grid.Press(ConsoleKey.Escape);
        Assert.Empty(grid.MarkedItems);
        Assert.Equal(21, grid.Add(Orders(21, 21)).CurrentItem!.Id);
    }

    [Fact]
    public void The_latest_rows_can_stand_above_the_others()
    {
        DataGrid<Order> grid = Grid(9).SortByDescending("Id").Follow();
        Assert.Equal("[9] 8 7 | 1 of 9  following", Seen(grid));
        Assert.Equal("[11] 10 9 | 1 of 11  following", Seen(grid.Add(Orders(10, 11))));
        Assert.Equal("[12] 11 10 | 1 of 12  following", Seen(grid.Press(Down).Press(Up).Press(Down).Press(Up).Press(Down).Press(Up).Add(Orders(12, 12))));
        Assert.Equal("13 12 [11] | 3 of 13  1 new row", Seen(grid.Press(Down).Add(Orders(13, 13))));
        Assert.Contains("Home follow", Lines(grid, 100, 6)[^1], StringComparison.Ordinal);
        Assert.Equal("[14] 13 12 | 1 of 14  following", Seen(grid.Press(ConsoleKey.Home).Add(Orders(14, 14))));
    }

    [Fact]
    public void Who_reads_an_old_row_in_an_order_sees_it_at_the_same_place()
    {
        DataGrid<Order> grid = new DataGrid<Order>([.. Orders(1, 9).Select(order => order with { Id = order.Id * 10 })]).ViewOnly().SortBy("Id");
        for (int i = 0; i < 5; i++) grid.Press(Down);
        Assert.Equal("40 50 [60] | 6 of 9", Seen(grid));
        Assert.Equal("40 50 [60] | 8 of 11", Seen(grid.Add(Orders(1, 2)))); // two rows above the window
        Assert.Equal("50 55 [60] | 9 of 12", Seen(grid.Add(Orders(55, 55)))); // one in it
        Assert.Equal("50 55 [60] | 9 of 13", Seen(grid.Add(Orders(75, 75)))); // one below it
        Assert.Equal("50 55 [60] | 8 of 12", Seen(grid.Remove(Orders(1, 1)[0])));
        Assert.Equal("[1] 2 10 | 1 of 12", Seen(grid.Remove(new Order(20, "Leeds")).Add(Orders(1, 1)).Press(ConsoleKey.Home)));
    }

    [Fact]
    public void Sorting_goes_to_the_first_row()
    {
        DataGrid<Order> grid = Grid(9).Follow().Press(ConsoleKey.S, ConsoleModifiers.Control);
        Assert.Equal("[1] 2 3 | 1 of 10  1 new row", Seen(grid.Add(Orders(10, 10))));
        Assert.Equal("8 9 [10] | 10 of 10  following", Seen(grid.Press(End)));
        Assert.Equal("[10] 9 8 | 1 of 10  following", Seen(grid.Press(ConsoleKey.S, ConsoleModifiers.Control)));
    }

    [Fact]
    public void Other_rows_are_followed_too()
    {
        DataGrid<Order> grid = Grid(3).Follow().Replace(Orders(1, 8));
        Assert.Equal(8, grid.CurrentItem!.Id);
        Assert.Equal(5, grid.Replace(Orders(1, 5)).CurrentItem!.Id);
        Assert.Equal(4, grid.Remove(new Order(5, "London")).CurrentItem!.Id);
        Assert.Null(grid.Replace([]).CurrentItem);
        Assert.Equal(2, grid.Add(Orders(1, 2)).CurrentItem!.Id); // an empty table is at its end
    }

    [Fact]
    public void An_open_table_can_begin_to_follow_and_stop()
    {
        DataGrid<Order> grid = Grid(9).Type("leeds");
        Assert.Equal(2, grid.CurrentItem!.Id);
        Assert.Equal(8, grid.Follow().CurrentItem!.Id);
        Assert.Equal("4 6 [8] | /leeds   4 of 9  following", Seen(grid)); // what is typed stays
        Assert.Equal(8, grid.Follow(false).Add(Orders(10, 12)).CurrentItem!.Id);
        Assert.DoesNotContain("new row", Lines(grid, 100, 8)[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void Added_and_other_rows_stay_when_the_table_is_set_up_afterwards()
    {
        Assert.Equal([1, 2, 3], new DataGrid<Order>([]).Add(Orders(1, 3)).SortBy("Id").VisibleItems.Select(order => order.Id));
        DataGrid<Order> grid = Grid(2).Add(Orders(3, 3));
        Assert.Equal(3, grid.VisibleItems.Count);
        Assert.Equal([3, 2, 1], grid.SortByDescending("Id").VisibleItems.Select(order => order.Id));
        Assert.Equal([8, 7], Grid(3).Replace(Orders(7, 8)).SortByDescending("Id").VisibleItems.Select(order => order.Id));
    }

    [Fact]
    public void A_row_comes_once_also_when_the_program_looks_and_keys_come_in_between()
    {
        int pressed = 0;
        DataGrid<Order> grid = Grid(3).Filter(false).On("r", "reload", _ => pressed++);
        IKeyTaker taker = grid;
        var r = new ConsoleKeyInfo('r', ConsoleKey.R, false, false, false);
        Lines(grid, 60, 8);
        grid.Add(Orders(4, 4));
        for (int i = 1; i <= 3; i++)
        {
            taker.TakeKey(r); // no picture comes between these keys
            Assert.Equal((i, 4), (pressed, grid.VisibleItems.Count));
        }

        Assert.Equal("[1] 2 3 4 | 1 of 4", Seen(grid, 7));
    }

    /// <summary>A row with values that are missing, equal, of different kinds, or a pair that cannot be compared.</summary>
    private sealed record Job(int Id, string Name, double? Load, object? Any, (int, object) Pair);

    private static Job Some(Random random, int id) => new(id, $"job {random.Next(12)}", random.Next(6) switch { 0 => null, 1 => double.NaN, _ => random.Next(8) / 2.0 },
        random.Next(id > 60 ? 4 : 2) switch { 0 => random.Next(9), 1 => null, 2 => "ten", _ => 2.5 }, (random.Next(3), new object()));

    [Theory]
    [InlineData("")]
    [InlineData("Id")]
    [InlineData("Name")]
    [InlineData("Load")]
    [InlineData("Any")] // first only numbers, then also words
    [InlineData("Pair")]
    public void A_table_that_grew_is_the_same_as_a_new_one(string order)
    {
        for (int run = 0; run < 30; run++)
        {
            var random = new Random(run);
            int id = 0;
            List<Job> jobs = [];
            string typed = string.Empty;
            DataGrid<Job> grid = New([]);
            for (int step = 0; step < 60; step++)
            {
                bool isSeen = random.Next(2) == 0; // often several changes come before the next picture
                if (isSeen) Lines(grid, 80, 12);
                Job? current = isSeen ? grid.CurrentItem : null;
                IReadOnlyList<Job> marked = grid.MarkedItems;
                switch (random.Next(9))
                {
                    case < 5:
                        Job[] more = [.. Enumerable.Range(0, random.Next(8) == 0 ? 40 : 3).Select(_ => Some(random, ++id))];
                        jobs.AddRange(more);
                        grid.Add(more);
                        if (current is not null) Assert.Same(current, grid.CurrentItem);
                        if (isSeen && grid.MarkedItems.Count > 0) Assert.Equal(marked, grid.MarkedItems);
                        break;
                    case 5 when jobs.Count > 0:
                        Job gone = jobs[random.Next(jobs.Count)];
                        jobs.Remove(gone);
                        grid.Remove(gone);
                        if (current is not null && current != gone) Assert.Same(current, grid.CurrentItem);
                        break;
                    case 6:
                        jobs = [.. jobs.Where(_ => random.Next(5) > 0).Append(Some(random, ++id))];
                        grid.Replace(jobs);
                        break;
                    case 7:
                        if (marked.Count > 0) grid.Press(ConsoleKey.Escape); // the first one only ends the marks
                        typed = typed.Length > 0 ? string.Empty : random.Next(9).ToString(CultureInfo.InvariantCulture);
                        if (typed.Length == 0) grid.Press(ConsoleKey.Escape);
                        else grid.Type(typed);
                        break;
                    default:
                        // Above the first row are the heads of the columns, where Esc means something else.
                        bool isFirst = grid.CurrentItem is { } now && now == grid.VisibleItems[0];
                        grid.Press(random.Next(4) switch { 0 => End, 1 when !isFirst => Up, _ => Down }, random.Next(2) == 0 ? ConsoleModifiers.Shift : 0);
                        break;
                }

                if (random.Next(2) == 0) Assert.Equal(New(jobs).VisibleItems, grid.VisibleItems);
            }

            Assert.Equal(New(jobs).VisibleItems, grid.VisibleItems);

            DataGrid<Job> New(List<Job> all)
            {
                var one = new DataGrid<Job>([.. all]);
                if (order.Length > 0 && run % 2 == 0) one.SortBy(order);
                else if (order.Length > 0) one.SortByDescending(order);
                return one.Type(typed);
            }
        }
    }

    private static Dictionary<string, object?> Entry(params (string Name, object? Value)[] values) => values.ToDictionary(value => value.Name, value => value.Value);

    private static void GrowsLikeANewOne<T>(T[] first, params T[] more)
    {
        DataGrid<T> grid = new(first), sorted = new(first), all = new([.. first, .. more]);
        Lines(grid, 60, 8);
        Lines(sorted.Press(ConsoleKey.S, ConsoleModifiers.Control), 60, 8);
        Assert.Equal(all.ToText(60), grid.Add(more).ToText(60));
        Assert.Equal(all.ToText(24), grid.ToText(24));
        if (first.Length > 0) Assert.Equal(all.Press(ConsoleKey.S, ConsoleModifiers.Control).ToText(60), sorted.Add(more).Press(ConsoleKey.Home).ToText(60)); // the cursor has stayed on its row
    }

    [Fact]
    public void Added_rows_look_as_if_they_had_been_there_from_the_start()
    {
        GrowsLikeANewOne(Orders(1, 3), new Order(1000, "a town with a long name"));
        GrowsLikeANewOne([1.5, 2], 1.25, 12.125);
        GrowsLikeANewOne([("Leeds", 2)], ("London", 1), ("York", 12_480));
        GrowsLikeANewOne<string[]>([["Leeds", "18"]], ["London", "21", "rain"]);
        GrowsLikeANewOne([Entry(("Name", "ann"), ("Load", 1.5))], Entry(("Name", "evan"), ("Load", 12.25)));
        GrowsLikeANewOne([Entry(("Name", "ann"), ("Load", 1.5))], Entry(("Load", 12.25), ("Town", "York")), Entry(("Name", "bob")));
        GrowsLikeANewOne([], Entry(("Name", "ann"), ("Load", 1.5)));
        GrowsLikeANewOne<object>([new { Town = "Leeds" }], new { Town = "London", Rain = 1.25 }, new { Name = "evan" });
        GrowsLikeANewOne<object>([7], "seven", 7.5);
    }

    [Fact]
    public void A_new_column_comes_with_the_first_row_that_has_it()
    {
        DataGrid<Dictionary<string, object?>> grid = new DataGrid<Dictionary<string, object?>>([Entry(("Name", "ann"), ("Load", 1.5))]).ViewOnly().SortByDescending("Load").Follow();
        Lines(grid, 60, 8);
        Assert.Equal("""
              Name    ▼ Load  Town
              ──────────────────────
            ❯ evan        12  York
              ann        1.5  –
            1 of 2  following  sorted by Load ▼    Enter details
            """.ReplaceLineEndings("\n"), grid.Add(Entry(("Name", "evan"), ("Load", 12), ("Town", "York"))).ToText(54));
        Assert.Equal("ann", Assert.Single(grid.Type("ann").Add(Entry(("Name", "bob"), ("Rain", true))).VisibleItems)["Name"]);
        Assert.Contains("Town    Rain", grid.ToText(60), StringComparison.Ordinal);
    }

    [Fact]
    public void Rows_come_from_many_threads()
    {
        DataGrid<Order> grid = Grid(0).Follow();
        var threads = Enumerable.Range(0, 4).Select(number => new Thread(() =>
        {
            for (int i = 0; i < 500; i++) grid.Add(new Order((number * 1000) + i, "York"));
        })).ToArray();
        foreach (Thread thread in threads) thread.Start();
        while (threads.Any(thread => thread.IsAlive)) Lines(grid, 60, 8);
        Assert.Equal(2000, grid.VisibleItems.Count);
        for (int number = 0; number < 4; number++)
            Assert.Equal(Enumerable.Range(number * 1000, 500), grid.VisibleItems.Select(order => order.Id).Where(id => id / 1000 == number)); // the ones of a thread keep their order
    }

    [Fact]
    public void Rows_with_check_marks_keep_them()
    {
        MultiDataGrid<Order> grid = new MultiDataGrid<Order>(Orders(1, 3)).Follow().Press(ConsoleKey.Spacebar);
        Assert.Equal([3], grid.SelectedItems.Select(order => order.Id));
        Assert.Equal([3], grid.Add(Orders(4, 6)).SelectedItems.Select(order => order.Id));
        Assert.Equal(6, grid.CurrentItem!.Id);
    }

    [Fact]
    public void A_window_shows_rows_as_soon_as_they_come()
    {
        var memory = new MemoryScreen(40, 8);
        string last = string.Empty;
        memory.Run(() => UI.FullScreen(screen =>
        {
            DataGrid<Order> grid = Grid(3).Follow();
            screen.Show(() => grid);
            grid.Add(Orders(4, 40));
            screen.Wait(TimeSpan.FromMilliseconds(50));
            last = memory.Text;
        }));
        Assert.Contains("❯   40  Leeds", last, StringComparison.Ordinal);
        Assert.Contains("40 of 40  following", last, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_log_with_a_filter_grows_fast()
    {
        DataGrid<Order> grid = new DataGrid<Order>(Orders(1, 100_000)).Follow().Type("leeds");
        Lines(grid, 80, 20);
        Speed.AssertFast(1500, () =>
        {
            for (int i = 0; i < 50; i++) Lines(grid.Add(Orders(100_001 + (i * 10), 100_010 + (i * 10))), 80, 20);
        });
        Assert.Equal(100_500, grid.CurrentItem!.Id);
        Assert.Equal(50_250, grid.VisibleItems.Count);
    }
}
