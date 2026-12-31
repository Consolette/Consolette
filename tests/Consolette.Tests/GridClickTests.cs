using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A program that does something as soon as somebody clicks on a row, in every kind of window.</summary>
public sealed class GridClickTests
{
    private sealed record Town(string Name, int People);

    private static readonly Town[] Towns = [new("London", 8900), new("Leeds", 790), new("Durham", 48), new("York", 210)];

    private static DataGrid<Town> Grid(params IEnumerable<Town> towns) => new DataGrid<Town>(towns).Column("Name", town => town.Name).Column("People", town => town.People);

    /// <summary>A window that hands keys and clicks to its parts by itself.</summary>
    private static void InAWindow(UiComponent page, Action<UiKeys> keys, int width = 50, int height = 10) =>
        UI.Test(() => UI.FullScreen(() => page, names => names.Mouse()), keys, width, height);

    /// <summary>A window whose program reads the keys itself and never calls <see cref="UiScreen.Use"/>.</summary>
    private static List<ConsoleKey> InALoop(UiComponent page, Action<UiKeys> keys, int width = 50, int height = 10, bool mouse = true)
    {
        var pressed = new List<ConsoleKey>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse(mouse);
            while (true)
            {
                screen.Show(() => page);
                ConsoleKeyInfo key = screen.ReadKey();
                if (key.Key == ConsoleKey.Q) return;
                pressed.Add(key.Key);
            }
        }), keys, width, height);
        return pressed;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_click_on_a_row_gives_it_to_the_program(bool loop)
    {
        var clicked = new List<string>();
        DataGrid<Town> grid = Grid(Towns);
        grid.OnClick(town => clicked.Add($"{town.Name}, on {grid.CurrentItem!.Name}"));
        Action<UiKeys> keys = keys => keys.Click("Durham").Click("London").Click("210").Type("q");
        if (loop) InALoop(grid, keys);
        else InAWindow(grid, keys);
        Assert.Equal(["Durham, on Durham", "London, on London", "York, on York"], clicked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_whole_row_takes_the_click_and_the_place_below_the_rows_does_not(bool loop)
    {
        int count = 0;
        string[] lines = [];
        DataGrid<Town> grid = Grid(Towns).Style(TableStyles.Borderless).OnClick(_ => count++);
        InAWindow(grid, keys => keys.Look(window => lines = window.Text.Split('\n')).Type("q"));
        int leeds = Array.FindIndex(lines, line => line.Contains("Leeds")), last = Array.FindIndex(lines, line => line.Contains("York")), blank = lines[leeds].IndexOf("Leeds", StringComparison.Ordinal) + 5;
        Assert.Equal(' ', lines[leeds][blank]);
        Action<UiKeys> keys = keys => keys.Click(0, leeds).Click(blank, leeds).Click(4, last + 1).Type("q");
        if (loop) InALoop(grid, keys);
        else InAWindow(grid, keys);
        Assert.Equal((2, "Leeds"), (count, grid.CurrentItem!.Name));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_click_on_a_head_sorts_and_the_row_is_the_right_one_afterwards(bool loop)
    {
        var clicked = new List<string>();
        DataGrid<Town> grid = Grid(Towns).OnClick(town => clicked.Add(town.Name));
        Action<UiKeys> keys = keys => keys
            .Click("People").Look(_ => Assert.Equal(["Durham", "York", "Leeds", "London"], grid.VisibleItems.Select(town => town.Name)))
            .Click("York").Click("Name").Look(_ => Assert.Equal("Durham", grid.VisibleItems[0].Name))
            .Click("York").Type("q");
        if (loop) InALoop(grid, keys);
        else InAWindow(grid, keys);
        Assert.Equal(["York", "York"], clicked);
    }

    [Fact]
    public void Two_quick_clicks_are_still_Enter()
    {
        var log = new List<string>();
        DataGrid<Town> grid = Grid(Towns).OnClick(town => log.Add("click " + town.Name)).OnAnswer(town => log.Add("Enter " + town.Name));
        InAWindow(grid, keys => keys.Click("Leeds", times: 2).Press(ConsoleKey.Enter).Type("q"));
        Assert.Equal(["click Leeds", "Enter Leeds", "Enter Leeds"], log);
    }

    [Fact]
    public void Where_nobody_wants_Enter_no_quick_click_is_lost()
    {
        int count = 0;
        InAWindow(Grid(Towns).OnClick(_ => count++), keys => keys.Click("Leeds", times: 2).Click("Leeds", times: 2).Type("q"));
        Assert.Equal(4, count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_a_grid_with_check_marks_the_row_is_switched_first(bool loop)
    {
        var seen = new List<string>();
        MultiDataGrid<Town> grid = new MultiDataGrid<Town>(Towns).Column("Name", town => town.Name);
        grid.OnClick(_ => seen.Add(string.Join("+", grid.SelectedItems.Select(town => town.Name))));
        Action<UiKeys> keys = keys => keys.Click("Leeds").Click("York").Click("Leeds").Type("q");
        if (loop) InALoop(grid, keys);
        else InAWindow(grid, keys);
        Assert.Equal(["Leeds", "Leeds+York", "York"], seen);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_program_can_change_the_rows_after_a_click(bool loop)
    {
        DataGrid<Town> grid = Grid(Towns);
        grid.OnClick(town => grid.Remove(town));
        Action<UiKeys> keys = keys => keys.Click("Leeds").Click("London").Look(window => Assert.DoesNotContain("Leeds", window.Text)).Click("York").Click("Durham").Type("q");
        if (loop) InALoop(grid, keys);
        else InAWindow(grid, keys);
        Assert.Empty(grid.VisibleItems);
    }

    [Fact]
    public void Work_that_waits_is_finished_before_the_next_picture()
    {
        string shown = "nothing";
        DataGrid<Town> grid = Grid(Towns).OnClick(async town =>
        {
            await Task.Delay(5);
            shown = town.Name;
        });
        InAWindow(grid, keys => keys.Click("Durham").Look(_ => Assert.Equal("Durham", shown)).Type("q"));
    }

    [Fact]
    public void In_a_loop_the_other_keys_and_the_wheel_stay_with_the_program()
    {
        int count = 0;
        List<ConsoleKey> pressed = InALoop(Grid(Towns).OnClick(_ => count++), keys => keys.Down().Wheel(3, 3).Click("York").Press(ConsoleKey.Enter).Type("q"));
        Assert.Equal([ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.None, ConsoleKey.Enter], pressed);
        Assert.Equal(1, count);
    }

    [Fact]
    public void Without_a_mouse_the_picture_is_the_same_and_nothing_happens()
    {
        int count = 0;
        string with = "", without = "";
        InALoop(Grid(Towns).OnClick(_ => count++), keys => keys.Click("York").Look(window => with = window.ToAnsi()).Type("q"), mouse: false);
        InALoop(Grid(Towns), keys => keys.Look(window => without = window.ToAnsi()).Type("q"), mouse: false);
        Assert.Equal((0, without), (count, with));
        InALoop(Grid(Towns).OnClick(_ => count++), keys => keys.Look(window => with = window.ToAnsi()).Type("q"));
        Assert.Equal(without, with); // the places to click are no part of what the terminal gets
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(12)]
    [InlineData(200)]
    public void It_works_in_every_width(int width)
    {
        int count = 0;
        InALoop(Grid(Towns).OnClick(_ => count++), keys => keys.Click(0, 3).Type("q"), width, 6);
        Assert.Equal(1, count);
    }

    [Fact]
    public void Nothing_is_no_action() =>
        Assert.Throws<ArgumentNullException>(() => Grid(Towns).OnClick((Action<Town>)null!));
}
