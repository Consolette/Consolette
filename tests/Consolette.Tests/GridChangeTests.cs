using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A program changes the rows of a table while somebody looks at it, also from other threads, for example with a timer.</summary>
public sealed class GridChangeTests
{
    private const ConsoleKey Up = ConsoleKey.UpArrow, Down = ConsoleKey.DownArrow, End = ConsoleKey.End;

    private sealed record Town(string Name, int People);

    private static readonly Town London = new("London", 8900), Leeds = new("Leeds", 790), Durham = new("Durham", 48), York = new("York", 210), Bath = new("Bath", 94);

    private static readonly Town[] Towns = [London, Leeds, Durham, York];

    private static string Names(IEnumerable<Town> towns) => string.Join(" ", towns.Select(town => town.Name));

    /// <summary>Does this on another thread and waits for its end.</summary>
    private static void Elsewhere(Action work) => Task.Run(work).GetAwaiter().GetResult();

    // ---------- other threads ----------

    [Theory]
    [InlineData("in the order of the data")]
    [InlineData("sorted")]
    [InlineData("filtered")]
    [InlineData("with details")]
    [InlineData("with check marks")]
    public async Task Every_thread_can_change_the_rows_at_any_time(string kind)
    {
        Town[] some = [.. Enumerable.Range(1, 40).Select(i => new Town($"town-{i}", i * 37 % 100))];
        var grid = new DataGrid<Town>(some[..20]);
        var many = new MultiDataGrid<Town>(some[..20]);
        if (kind == "sorted") grid.SortByDescending("People");
        if (kind == "filtered") grid.Filter("1");
        if (kind == "with details") grid.Details(town => $"{town.People} people");
        if (kind == "with check marks") many.Preselect(town => town.People > 50);
        bool checks = kind == "with check marks", ends = false;
        UiComponent shown = checks ? many : grid;
        var keys = (IKeyTaker)shown;
        Task[] others = [.. Enumerable.Range(1, 3).Select(seed => Task.Run(() =>
        {
            var random = new Random(seed);
            while (!Volatile.Read(ref ends))
            {
                Town[] now = some[..random.Next(0, 40)];
                if (checks) many.Replace(now).Remove(some[random.Next(40)]);
                else grid.Replace(now).Remove(some[random.Next(40)]);
                _ = checks ? many.SelectedItems.Count + many.VisibleItems.Count : grid.VisibleItems.Count + grid.MarkedItems.Count + (grid.CurrentItem?.People ?? 0);
            }
        }))];
        try
        {
            ConsoleKeyInfo[] pressed = [Key(Down), Key(End), Key(Up), Key(Down, shift: true), Key(ConsoleKey.S, control: true), Key(ConsoleKey.Home), Key(ConsoleKey.Spacebar), Key(ConsoleKey.PageDown)];
            for (int i = 0; i < 400; i++)
            {
                Assert.InRange(shown.Fill(60, 12).Count, 1, 12);
                keys.TakeKey(pressed[i % pressed.Length]);
            }
        }
        finally
        {
            Volatile.Write(ref ends, true);
            await Task.WhenAll(others);
        }

        IReadOnlyList<Town> last = checks ? many.Replace(Leeds, York).VisibleItems : grid.Replace(Leeds, York).Filter(string.Empty).VisibleItems;
        Assert.Equal("Leeds York", Names(last.OrderBy(town => town.Name)));

        static ConsoleKeyInfo Key(ConsoleKey key, bool shift = false, bool control = false) => new(key == ConsoleKey.Spacebar ? ' ' : control ? '\x13' : '\0', key, shift, false, control);
    }

    [Fact]
    public void A_window_shows_other_rows_without_a_key()
    {
        DataGrid<Town> grid = new(Towns);
        var memory = new MemoryScreen(40, 8);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(() => new Stack("Towns", grid));
            Assert.Contains("Leeds", memory.Text);
            Elsewhere(() => grid.Replace(Bath, York));
            screen.Wait(TimeSpan.FromMilliseconds(50));
            Assert.Contains("Bath", memory.Text);
            Assert.DoesNotContain("Leeds", memory.Text);
            Elsewhere(() => grid.Remove(Bath));
            screen.Wait(TimeSpan.FromMilliseconds(50));
            Assert.DoesNotContain("Bath", memory.Text);
            Elsewhere(() => grid.Remove(York));
            screen.Wait(TimeSpan.FromMilliseconds(50));
            Assert.Contains("(no data)", memory.Text);
        }));
    }

    [Fact]
    public void A_question_shows_other_rows_without_a_key()
    {
        DataGrid<Town> grid = new("Town", Towns);
        Town? taken = null;
        UI.Test(() => taken = grid.Ask(), keys => keys.Down().See("2 of 4").Look(_ => Elsewhere(() => grid.Replace([Bath, .. Towns]))).Wait(0.1).See("Bath").See("3 of 5").Enter());
        Assert.Same(Leeds, taken); // the cursor has stayed on the same town
        UI.Test(() => grid.Browse(), keys => keys.See("Bath").Look(_ => Elsewhere(() => grid.Remove(Bath))).Wait(0.1).See("1 of 4").Look(window => Assert.DoesNotContain("Bath", window.Text)).Type("q"));
    }

    [Fact]
    public void Enter_takes_the_row_that_was_seen()
    {
        Town? taken = null;
        DataGrid<Town> grid = new("Town", Towns);
        UI.Test(() => taken = grid.Ask(), keys => keys.Down().See("2 of 4").Look(_ => Elsewhere(() => grid.Replace(Bath, York))).Enter());
        Assert.Same(Leeds, taken);
        Assert.Equal("Bath York", Names(grid.VisibleItems));
    }

    [Fact]
    public void A_click_means_the_new_rows_as_soon_as_they_are_seen()
    {
        var clicked = new List<string>();
        DataGrid<Town> grid = new DataGrid<Town>(Towns).OnClick(town => clicked.Add(town.Name));
        UI.Test(() => UI.FullScreen(() => grid, names => names.Mouse()), keys => keys.Click("Durham").Look(_ => Elsewhere(() => grid.Replace(Bath, York))).Click("York").Type("q"));
        Assert.Equal(["Durham", "York"], clicked);
    }

    // ---------- the program ----------

    [Fact]
    public void Changed_rows_stay_after_a_setting_and_for_the_next_question()
    {
        DataGrid<Town> grid = new DataGrid<Town>("Town", Towns).Replace(York, Bath, Leeds);
        Assert.Equal("York Bath Leeds", Names(grid.VisibleItems));
        Assert.Equal("Bath Leeds York", Names(grid.SortBy("Name").VisibleItems));
        Assert.Equal("Leeds York", Names(grid.Remove(Bath).Filter((town, typed) => town.Name.Contains(typed)).VisibleItems));
        for (int i = 0; i < 2; i++) UI.Test(() => grid.TryAsk(out _), keys => keys.See("1 of 2").See("❯ Leeds").Escape());
        Assert.Equal("Bath", Names(new DataGrid<Town>(Towns).Replace().Replace(Bath).Filter("ba").VisibleItems));
    }

    [Fact]
    public void Rows_that_nobody_has_changed_are_read_again_for_every_question()
    {
        List<Town> towns = [London, Leeds];
        var grid = new DataGrid<Town>("Town", towns.Where(town => town.People > 100));
        UI.Test(() => grid.TryAsk(out _), keys => keys.See("1 of 2").Escape());
        towns.AddRange(Durham, York);
        UI.Test(() => grid.TryAsk(out _), keys => keys.See("1 of 3").See("York").Escape());
    }

    [Fact]
    public void An_error_in_the_code_of_the_program_changes_nothing()
    {
        DataGrid<Town> grid = new DataGrid<Town>(Towns).Column("Name", town => town.Name).Column("People", town => town.People < 0 ? throw new FormatException() : town.People).SortBy("People").Press(Down);
        Assert.Throws<FormatException>(() => grid.Replace(Bath, new Town("Nowhere", -1)));
        Assert.Equal(("Durham York Leeds London", York), (Names(grid.VisibleItems), grid.CurrentItem));
        Assert.Contains("❯ York", grid.ToText(60));
        Assert.Equal("Bath", Names(grid.Replace(Bath).VisibleItems));
    }

    [Fact]
    public void The_code_of_the_program_can_ask_the_grid_while_it_sorts()
    {
        DataGrid<Town> grid = null!;
        grid = new DataGrid<Town>(Towns).Column("Name", town => town.Name).Column("Here", town => town == grid.CurrentItem ? "here" : "-")
            .Column("All", _ => grid.VisibleItems.Count + grid.MarkedItems.Count).SortBy("Here").Filter("d");
        Assert.Equal("London Leeds Durham", Names(grid.VisibleItems));
        Assert.Equal("""
              Name    Here ▲    All
              ─────────────────────
            ❯ London  here        3
              Leeds   -           3
              Durham  -           3
            1 of 3 from 4  sorted by Here ▲    Enter take
            """.ReplaceLineEndings("\n"), grid.ToText(46));
        Elsewhere(() => grid.Replace(Durham, London));
        Assert.Equal("Durham London", Names(grid.VisibleItems)); // "-" is before "here"
    }

    // ---------- the place of the user ----------

    [Fact]
    public void The_cursor_stays_on_its_row()
    {
        Assert.Same(Leeds, new DataGrid<Town>(Towns).Press(Down).Replace(Bath, York, Leeds).CurrentItem);
        Assert.Same(York, new DataGrid<Town>(Towns).Press(Down).Remove(London).Remove(Leeds).Remove(Durham).CurrentItem); // the next one that is left
        Assert.Same(Durham, new DataGrid<Town>(Towns).Press(End).Remove(York).CurrentItem);
        Assert.Null(new DataGrid<Town>(Towns).Replace().CurrentItem);

        // A program that reads new numbers makes new rows. The one with the cursor is not found then, and it is still at its place.
        Assert.Equal(new Town("Leeds", 791), new DataGrid<Town>(Towns).Press(Down).Replace(London, new("Leeds", 791), Durham, York).CurrentItem);
    }

    [Fact]
    public void With_an_id_the_cursor_goes_with_its_row_when_the_values_are_new()
    {
        DataGrid<Town> grid = new DataGrid<Town>(Towns).Id(town => town.Name).SortByDescending("People").Press(Down);
        Assert.Same(Leeds, grid.CurrentItem); // London, Leeds, York, Durham
        Assert.Equal(new Town("Leeds", 5), grid.Replace(London, Leeds with { People = 5 }, Durham, York).CurrentItem);
        Assert.Contains("4 of 4", grid.ToText(60));
        Assert.Equal(new Town("Leeds", 9999), grid.Replace(London, Leeds with { People = 9999 }, York).CurrentItem);
        Assert.Contains("1 of 3", grid.ToText(60));
        Assert.Null(grid.Replace().CurrentItem);

        // It is gone, and everybody knows it: the next one that is left was York, and that is the first one now.
        grid = new DataGrid<Town>(Towns).Id(town => town.Name).SortByDescending("People").Press(Down).Replace(Durham, York);
        Assert.Equal("York", grid.CurrentItem!.Name);
        Assert.Equal("Durham", grid.Remove(York with { People = 0 }).CurrentItem!.Name);
    }

    [Fact]
    public void With_an_id_marks_and_check_marks_stay_on_their_rows()
    {
        MultiDataGrid<Town> many = new MultiDataGrid<Town>(Towns).Preselect(Leeds with { People = 1 }, York).Id(town => town.Name);
        Assert.Equal("Leeds York", Names(many.SelectedItems));
        Assert.Equal([new("York", 2), new("Leeds", 3)], many.Replace(Bath, York with { People = 2 }, Leeds with { People = 3 }).SelectedItems);

        DataGrid<Town> grid = new DataGrid<Town>(Towns).Id(town => town.Name).Press(Down).Press(Down, ConsoleModifiers.Shift);
        Assert.Equal("Leeds Durham", Names(grid.MarkedItems));
        Assert.Equal([new("Leeds", 3), new("Durham", 4)], grid.Replace(Bath, London, York, Leeds with { People = 3 }, Durham with { People = 4 }).MarkedItems);

        Assert.Same(Durham, new DataGrid<Town>(Towns).Default(new Town("Durham", 0)).Id(town => town.Name).CurrentItem);
    }

    [Fact]
    public void Who_looks_at_a_row_goes_with_it_while_a_timer_reads_new_values() => UI.Test(() =>
    {
        var grid = new DataGrid<Town>(Towns).Id(town => town.Name).SortByDescending("People");
        UI.FullScreen(grid, keys => keys.On("F5", "read", () => Elsewhere(() => grid.Replace([.. Towns.Select(town => town with { People = 9000 - town.People })]))));
    }, keys => keys.Down().See("❯ Leeds").Press(ConsoleKey.F5).See("❯ Leeds       8210").See("3 of 4").Type("q"), width: 60, height: 10);

    [Fact]
    public void Equal_rows_do_not_change_their_places()
    {
        string[] lines = ["start", "ready", "start", "ready"];
        DataGrid<string> grid = new DataGrid<string>(lines).Press(Down).Press(Down).Replace(lines);
        Assert.Contains("3 of 4", grid.ToText(60));
        Assert.Contains("4 of 5", grid.Replace(["first", .. lines]).ToText(60));
        Assert.Contains("2 of 3", grid.Remove("start").Remove("first").ToText(60)); // the first one of them goes
    }

    [Fact]
    public void The_head_of_a_column_stays_chosen()
    {
        DataGrid<Town> grid = new DataGrid<Town>(Towns).Press(Up).Press(ConsoleKey.RightArrow);
        Assert.Contains("Enter sort by People", grid.Replace(Bath, York).ToText(80));
        Assert.Contains("Enter sort by People", grid.Remove(York).ToText(80));
    }

    [Fact]
    public void Check_marks_stay_at_their_rows()
    {
        MultiDataGrid<Town> grid = new MultiDataGrid<Town>(Towns).Preselect(Leeds, York);
        Assert.Equal("York Leeds", Names(grid.Replace(York, Bath, Leeds).SelectedItems));
        Assert.Equal("Leeds", Names(grid.Remove(York).SelectedItems));
        Assert.Equal("Bath Leeds", Names(grid.Press(ConsoleKey.Spacebar).SelectedItems));
        Assert.Equal("Bath", Names(grid.Preselect(Bath).SelectedItems));
    }

    [Fact]
    public void Many_rows_are_taken_out_in_one_go()
    {
        Town[] some = [.. Enumerable.Range(0, 100_000).Select(i => new Town($"town-{i}", i))];
        var grid = new DataGrid<Town>(some);
        grid.ToText();
        Speed.AssertFast(1000, () =>
        {
            for (int i = 0; i < 40_000; i++) grid.Remove(some[i * 2]);
            grid.ToText();
        });
        Assert.Equal((60_000, "town-1"), (grid.VisibleItems.Count, grid.CurrentItem!.Name));
    }
}
