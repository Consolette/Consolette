namespace Consolette.Tests;

/// <summary>Rows that come later look as if they had been there from the start: their decimals, the widths and sides of the columns, and the columns themselves.</summary>
public sealed class GridNeedsTests
{
    private sealed record Server(string Name, double Load, int? Users = null);

    private static readonly Server[] Few = [new("ann", 1.5), new("bob", 2)];
    private static readonly Server[] More = [new("ann", 1.25, 3), new("a name that is much longer", 12.125, 12480)];

    private static Dictionary<string, object?> Entry(string name, double load) => new() { ["Name"] = name, ["Load"] = load };

    private static void LooksTheSame<T>(T[] first, params T[] later)
    {
        DataGrid<T> grid = new(first), fresh = new(later);
        string before = grid.ToText(60);
        Assert.Equal(new DataGrid<T>(first).ToText(60), before);
        Assert.Equal(fresh.ToText(60), grid.Replace(later).ToText(60));
        Assert.Equal(fresh.ToText(24), grid.ToText(24));
    }

    [Fact]
    public void Rows_that_come_later_look_as_if_they_had_been_there_from_the_start()
    {
        LooksTheSame(Few, More);
        LooksTheSame([], More);
        LooksTheSame([], ("London", 1.25), ("Leeds", 12.5));
        LooksTheSame<string[]>([], ["London", "21"], ["Leeds", "18", "rain"]);
        LooksTheSame<string[]>([["a much longer name", "21"]], ["a much longer name", "18", "rain"]);
        LooksTheSame([], Entry("ann", 1.25), Entry("evan", 12.5));
        LooksTheSame<object>([], new { Town = "London", Rain = 1.25 }, new { Town = "Leeds", Rain = 12.5 });
        LooksTheSame<object>([new { Town = "London" }], new { Town = "Leeds", Rain = 12.5 });
        LooksTheSame<object>([], 7, 12);
        LooksTheSame([], 1.5, 12.25);
    }

    [Fact]
    public void Numbers_keep_all_their_decimals_after_a_change()
    {
        DataGrid<Server> grid = new DataGrid<Server>(Few).Column("Name", server => server.Name).Column("Load", server => server.Load);
        Shows(grid, """
              Name      Load
              ──────────────
            ❯ ann        1.5
              bob        2.0
            1 of 2    Enter take   Esc cancel
            """);
        grid.Replace(new Server("ann", 1.25), new Server("bob", 3));
        Shows(grid, """
              Name      Load
              ──────────────
            ❯ ann       1.25
              bob       3.00
            1 of 2    Enter take   Esc cancel
            """);
    }

    private static void Shows<T>(DataGrid<T> grid, string expected) => Assert.Equal(expected.ReplaceLineEndings("\n"), grid.ToText(40));

    [Fact]
    public void Columns_come_with_the_rows_and_keep_their_order_and_the_filter()
    {
        // Before the first row nobody knows whether there is such a column.
        DataGrid<Dictionary<string, object?>> grid = new DataGrid<Dictionary<string, object?>>([]).SortByDescending("Load");
        Shows(grid, """
              Value
              ───────
              (no data)
            Enter take   Esc cancel   type to filter
            """);
        Shows(grid.Replace(Entry("ann", 1.25), Entry("evan", 12.5)), """
              Name    ▼ Load
              ──────────────
            ❯ evan     12.50
              ann       1.25
            1 of 2  sorted by Load ▼    Enter take
            """);
        Shows(grid.Replace(new Dictionary<string, object?> { ["Town"] = "Leeds", ["Name"] = "ann", ["Load"] = 3 }, Entry("evan", 12.5)), """
              Town    Name    ▼ Load
              ──────────────────────
            ❯ –       evan     12.50
              Leeds   ann          3
            1 of 2  sorted by Load ▼    Enter take
            """);
        Shows(grid.Replace(), """
              Town    Name    ▼ Load
              ──────────────────────
              (no data)
            sorted by Load ▼    Enter take
            """);
        Shows(grid.Replace(Entry("ann", 1.25), Entry("evan", 12.5)), """
              Name    ▼ Load
              ──────────────
            ❯ evan     12.50
              ann       1.25
            1 of 2  sorted by Load ▼    Enter take
            """);

        // What the user has typed before the first row comes finds it.
        grid = new([]);
        ((IKeyTaker)grid).TakeKey(new ConsoleKeyInfo('e', ConsoleKey.E, false, false, false));
        grid.ToText(40);
        Assert.Equal("evan", Assert.Single(grid.Replace(Entry("ann", 1.25), Entry("evan", 12.5)).VisibleItems)["Name"]);
    }

    [Fact]
    public void A_column_that_is_not_there_is_said_with_the_first_row()
    {
        DataGrid<Dictionary<string, object?>> grid = new DataGrid<Dictionary<string, object?>>([]).SortBy("Lod");
        grid.ToText(40);
        var error = Assert.Throws<InvalidOperationException>(() => grid.Replace(Entry("ann", 1.25)));
        Assert.Equal("The grid has no column \"Lod\". It has \"Name\", \"Load\".", error.Message);
        Assert.Empty(grid.VisibleItems);
        Assert.Throws<InvalidOperationException>(() => new DataGrid<Server>([]).SortBy("Lod").ToText(40)); // these columns are known without a row
    }

    /// <summary>The user stands in the last head when the columns get fewer.</summary>
    [Fact]
    public void The_head_of_the_user_stays_the_same_among_other_columns()
    {
        var grid = new DataGrid<Dictionary<string, object?>>([new() { ["Town"] = "Leeds", ["Name"] = "ann", ["Load"] = 1.25 }]);
        grid.Fill(60, 12);
        ((IKeyTaker)grid).TakeKey(new ConsoleKeyInfo('\0', ConsoleKey.RightArrow, false, false, false));
        Assert.Contains("sort by Name", Drawn());
        grid.Replace(Entry("ann", 1.25));
        Assert.Contains("sort by Name", Drawn());
        ((IKeyTaker)grid).TakeKey(new ConsoleKeyInfo('\0', ConsoleKey.RightArrow, false, false, false));
        Assert.Contains("sort by Load", Drawn());
        grid.Replace(new Dictionary<string, object?> { ["Name"] = "ann" });
        Assert.Contains("sort by Name", Drawn());

        string Drawn() => string.Join('\n', grid.Fill(100, 12).Select(row => string.Concat(row.Select(part => part.Text))));
    }

    /// <summary>Only some hundred rows are looked at before the first picture. Every other one makes room for itself when it is seen.</summary>
    [Fact]
    public void A_wide_row_has_enough_room_as_soon_as_it_is_seen()
    {
        Server[] many = [.. Enumerable.Range(0, 1000).Select(i => new Server(i == 1 ? "a name that is much longer than all the others" : $"name {i}", 5))];
        DataGrid<Server> grid = new DataGrid<Server>(many).Details(_ => "more about it");
        string first = grid.ToText(110);
        Assert.Contains("a name that is much longer than all the others", first);
        Assert.Equal(first, grid.ToText(110));
    }

    [Fact]
    public void A_number_among_many_empty_cells_is_never_rounded()
    {
        var prices = new double?[100_000];
        prices[77_777] = 1.25;
        var grid = new DataGrid<double?>(prices).Column("Price", price => price).SortByDescending("Price");
        Assert.Contains("1.25", grid.ToText(40));
        Assert.Contains("1.25", new DataGrid<double?>(prices).Column("Price", price => price).Filter("1.25").ToText(40));
    }
}
