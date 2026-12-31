using Xunit;

namespace Consolette.Tests;

/// <summary>A grid that is asked works like every list: typing filters, keys of the program, rows that change.</summary>
public sealed class GridFilterTests
{
    private sealed record City(string Name, string Country, int People);

    private static readonly City[] Cities = [new("New York", "USA", 8), new("Newark", "USA", 1), new("New Delhi", "India", 20), new("Oxford", "England", 1)];

    private static string Names(IEnumerable<City> cities) => string.Join(", ", cities.Select(c => c.Name));

    [Fact]
    public void Typing_filters_at_once()
    {
        City? chosen = null;
        UI.Test(() => chosen = UI.Pick("City", Cities), keys => keys.See("type to filter").Type("usa").See("/usa").See("2 of 4").Down().Enter());
        Assert.Equal("Newark", chosen!.Name);

        // s, d, q, j and k are letters here, and the arrows to the sides move in the text.
        DataGrid<City> grid = new DataGrid<City>(Cities).Type("dehli").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.Backspace);
        Assert.Empty(grid.VisibleItems);
        grid.Type("h").Press(ConsoleKey.Backspace).Press(ConsoleKey.RightArrow).Type("h").Press(ConsoleKey.LeftArrow);
        Assert.Equal("New Delhi", Names(grid.VisibleItems));
        grid.Press(ConsoleKey.Escape);
        Assert.Equal(4, grid.VisibleItems.Count);
        Assert.False(grid.IsCancelled);
    }

    [Fact]
    public void Typing_filters_a_table_that_is_only_shown_too()
    {
        UI.Test(() => UI.Browse(Cities), keys => keys.See("/ to filter").Type("oxf").See("1 of 4").Enter().See("Name ······ Oxford")
            .Escape().See("1 of 4").Escape().See("4 of 4").Type("q")); // the details close before the filter goes
        UI.Test(() => UI.Browse(Cities), keys => keys.Type("aq").See("0 of 4").Escape().Type("/q").See("/q").Escape().Escape());
    }

    [Fact]
    public void Where_q_closes_the_slash_is_named_because_a_text_can_begin_with_q()
    {
        UI.Test(() => UI.Browse(Cities), keys => keys.See("q close   / to filter").Type("?").Look(w => Assert.Matches("/ +to filter", w.Text))
            .Look(w => Assert.DoesNotMatch("type +to filter", w.Text)).Escape().Type("/queue").See("/queue").Escape().Type("new").See("3 of 4").Escape().Type("q"));
    }

    [Fact]
    public void The_first_blank_question_mark_and_slash_are_commands_and_later_they_are_letters()
    {
        string[] odd = ["a/b", "a?b", "a b"];
        Assert.Equal(["a/b"], new DataGrid<string>(odd).Type("a/").VisibleItems);
        Assert.Equal(["a?b"], new DataGrid<string>(odd).Type("a?").VisibleItems);
        Assert.Equal(["a/b"], new DataGrid<string>(odd).Type("//").VisibleItems);
        Assert.Equal(3, new DataGrid<string>(odd).Type(" ").VisibleItems.Count);
        UI.Test(() => new DataGrid<string>(odd).TryAsk(out _), keys => keys.Type("?").See("── Keys").Escape().Escape());
    }

    [Fact]
    public void Tab_and_space_choose_while_a_filter_is_typed()
    {
        IReadOnlyList<City> chosen = [];
        UI.Test(() => chosen = UI.PickMany("Cities", Cities), keys => keys.Type("new york").See("/new york").See("Tab choose").Tab().See("1 chosen").Escape().Type("oxf ").See("2 chosen").Enter());
        Assert.Equal("New York, Oxford", Names(chosen));
    }

    [Fact]
    public void The_header_sorts_while_a_filter_is_typed()
    {
        City? chosen = null;
        UI.Test(() => chosen = UI.Pick(Cities), keys => keys.Type("new").Up().Right(2).See("Enter sort by People").Enter().Enter().See("▼ People").Down().Enter());
        Assert.Equal("New Delhi", chosen!.Name);
        chosen = null;
        UI.Test(() => chosen = UI.Pick(Cities), keys => keys.Right(2).Type("new").Press(ConsoleKey.S, with: ConsoleModifiers.Control).See("▲ People").Enter());
        Assert.Equal("Newark", chosen!.Name);
    }

    [Fact]
    public void The_program_says_what_is_searched()
    {
        Assert.Equal("Newark", Names(new DataGrid<City>(Cities).SearchBy(c => c.Name).Type("wark").VisibleItems));
        Assert.Empty(new DataGrid<City>(Cities).SearchBy(c => c.Name).Type("usa").VisibleItems);
        DataGrid<City> own = new DataGrid<City>(Cities).Filter((c, typed) => int.TryParse(typed, out int least) && c.People >= least);
        Assert.Equal("New York, New Delhi", Names(own.Type("5").VisibleItems));
        Assert.Equal("New York, Newark, New Delhi, Oxford", Names(own.Press(ConsoleKey.Backspace).VisibleItems));
    }

    [Fact]
    public void Letters_are_commands_when_the_program_wants_it()
    {
        DataGrid<City> grid = new DataGrid<City>(Cities).Filter(false).Type("s");
        Assert.Equal("New Delhi, New York, Newark, Oxford", Names(grid.VisibleItems));
        Assert.Equal("Oxford", Names(grid.Type("/oxf").VisibleItems));
        Assert.Contains("/ filter", new DataGrid<City>(Cities).Filter(false).ToText(100));
    }

    [Fact]
    public void Own_keys_work_on_the_current_row()
    {
        List<string> done = [];
        IReadOnlyList<City> chosen = [];
        UI.Test(() => chosen = new MultiDataGrid<City>("Cities", Cities).Preselect(Cities[1], Cities[3]).SortBy("Name")
                .On("Ctrl+D", "delete", (grid, city) =>
                {
                    if (!UI.Confirm($"Delete {city.Name}?")) return;
                    done.Add(city.Name);
                    grid.Remove(city);
                }).Ask(),
            keys => keys.See("Ctrl+D delete").Down().Press(ConsoleKey.D, with: ConsoleModifiers.Control).See("Delete New York?").Type("y").See("❯ ■ Newark").See("2 chosen")
                .Type("oxf").Press(ConsoleKey.D, with: ConsoleModifiers.Control).Type("n").See("/oxf").Enter());
        Assert.Equal(["New York"], done);
        Assert.Equal("Newark, Oxford", Names(chosen));
    }

    [Fact]
    public void A_letter_is_a_key_of_the_program_only_where_letters_are_commands()
    {
        string seen = string.Empty;
        UI.Test(() => new DataGrid<City>(Cities).Filter(false).On("r", "restart", (_, city) => seen += city.Name).Browse(), keys => keys.See("r restart").Type("r").Type("/r").Escape().Type("q"));
        Assert.Equal("New York", seen);
        Assert.Contains("Ctrl+R", Assert.Throws<InvalidOperationException>(() => new DataGrid<City>(Cities).On("r", "restart", (_, _) => { }).ToText()).Message);
    }

    [Fact]
    public void New_rows_keep_the_order_the_filter_the_choice_and_the_place()
    {
        MultiDataGrid<City> grid = new MultiDataGrid<City>(Cities).Preselect(Cities[2]).SortBy("People").Filter("new").Press(ConsoleKey.DownArrow);
        Assert.Equal("New York", grid.CurrentItem!.Name);
        grid.Replace(new City("Newport", "UK", 0), Cities[3], Cities[2], Cities[0]);
        Assert.Equal("Newport, New York, New Delhi", Names(grid.VisibleItems));
        Assert.Equal("New York", grid.CurrentItem!.Name);
        Assert.Equal("New Delhi", Names(grid.SelectedItems));
        grid.Remove(Cities[0]);
        Assert.Equal("New Delhi", grid.CurrentItem!.Name);
        grid.Remove(Cities[2]).Remove(Cities[2]);
        Assert.Equal("Newport", grid.CurrentItem!.Name);
        Assert.Empty(grid.SelectedItems);
    }

    [Fact]
    public void Typing_filters_in_a_form_too()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("Trip").Question("City", new DataGrid<City>("City", Cities)).Question("Days", new TextBox("Days")).Ask(),
            keys => keys.Type("india").See("/india").Tab().Type("3").Enter().Enter());
        Assert.Equal("New Delhi", answers!.Get<City>("City").Name);
    }
}
