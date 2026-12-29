using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Select, MultiSelect and SearchBox: they share groups, filter, keys and looks.</summary>
public sealed class ListPromptTests
{
    private readonly record struct Server(string Name, string Region, string Size);

    private static readonly Server[] Servers =
    [
        new("web-1", "Europe", "2 cores"), new("web-2", "Europe", "2 cores"), new("db-1", "Europe", "8 cores"),
        new("web-us", "America", "2 cores"), new("cache-us", "America", "4 cores"),
    ];

    private static Select<string> Colors() => new Select<string>("Color").Items("Red", "Green", "Blue");

    [Fact]
    public void A_list_shows_the_question_the_items_and_the_keys() => Shown.Is("""
        ? Color
          Red
        ❯ Green
          Blue
          ↑↓ move   Enter choose   Esc cancel   type to filter
        """, Colors().Selected(1));

    [Fact]
    public void The_answer_is_one_line() => Shown.Is("✓ Color  Blue", Colors().Press(ConsoleKey.End).Press(ConsoleKey.Enter));

    [Fact]
    public void Value_types_and_records_work()
    {
        PromptTests.Recorded(() =>
        {
            Assert.Equal(3, new Select<int>("Number", PromptTests.Keys("", ConsoleKey.DownArrow, ConsoleKey.Enter)).Items(2, 3).Ask());
            Server server = new Select<Server>("Server", PromptTests.Keys("db", ConsoleKey.Enter)).Items(Servers, x => x.Name).Ask();
            Assert.Equal("db-1", server.Name);
        });
    }

    [Fact]
    public void Groups_second_texts_and_reasons() => Shown.Is("""
        ? Server
          Europe
            web-1     2 cores
            web-2     (is down)
        ❯   db-1      8 cores
          America
            web-us    2 cores
            cache-us  4 cores
          ↑↓ move   Enter choose   Esc cancel   type to filter
        """, new Select<Server>("Server").Items(Servers, x => x.Name).GroupBy(x => x.Region).Describe(x => x.Size)
            .Disable(x => x.Name == "web-2" ? "is down" : null).Press(ConsoleKey.DownArrow)); // jumps over web-2

    [Fact]
    public void In_a_narrow_window_only_the_current_item_has_its_second_text()
    {
        string text = new Select<Server>("Server").Items(Servers, x => x.Name).Describe(x => "It has " + x.Size).ToText(18);
        Assert.Contains("❯ web-1\n  It has 2 cores\n  web-2\n", text.Replace(" \n", "\n"));
    }

    [Fact]
    public void Groups_can_stand_in_groups()
    {
        Select<string> city = new Select<string>("City").Group("Europe", g => g.Group("England", "London", "Leeds").Items("Rome")).Group("Asia", "Tokyo");
        Shown.Is("""
            ? City
              Europe
                England
                  London
            ❯     Leeds
                Rome
              Asia
                Tokyo
              ↑↓ move   Enter choose   Esc cancel   type to filter
            """, city.Selected(1));
        // A filtered list keeps the names of the groups.
        Shown.Is("""
            ? City  tok
              Asia
            ❯   Tokyo
              ↑↓ move   Enter choose   Esc cancel   type to filter
            """, city.Type("tok"));
    }

    [Fact]
    public void Items_can_have_items_below_them()
    {
        static IEnumerable<string> Below(string x) => x switch { "src" => ["src/app", "src/lib"], _ => [] };
        Select<string> any = new Select<string>("Folder").Items("src", "docs").Children(Below);
        Assert.Equal("src", any.SelectedItem);
        Assert.Equal(4, any.FilteredItems.Count);
        Select<string> leaves = new Select<string>("Folder").Items("src", "docs").Children(Below).OnlyLeaves();
        Assert.Equal("src/app", leaves.SelectedItem);
        Assert.Equal(["src/app", "src/lib", "docs"], leaves.FilteredItems);
    }

    // ---------- filter ----------

    [Theory]
    [InlineData("gre", "Green")]
    [InlineData("GRE", "Green")]
    [InlineData("grn", "Green")] // letters may be left out
    [InlineData("reen", "Green")]
    public void Typing_finds_an_item(string typed, string expected) => Assert.Equal(expected, Colors().Type(typed).SelectedItem);

    [Fact]
    public void The_measured_height_is_enough_at_every_width_and_length()
    {
        for (int items = 1; items <= 14; items++)
        {
            var question = new Select<int>("Server").Items(Enumerable.Range(1, items), x => $"worker-{x}").Describe(_ => "stands in Durham");
            for (int width = 1; width <= 60; width++)
            {
                int high = question.Measure(width).Height;
                var buffer = ScreenBuffer.Create(width, high + 3);
                Assert.True(high == question.RenderComponent(buffer, 0, 0, width, high), $"{items} items at {width}");
            }
        }
    }

    [Fact]
    public void A_list_with_hidden_items_always_shows_the_bar()
    {
        // Nine items would fit, but the text below the current one takes two rows.
        var question = new Select<int>("Server").Items(Enumerable.Range(1, 9), x => $"worker-{x}").Describe(_ => "stands in Durham");
        string text = question.ToText(14);
        Assert.DoesNotContain("worker-9", text);
        Assert.Contains("┃", text);
    }

    [Fact]
    public void Two_letters_find_the_first_letters_of_words()
    {
        var servers = new Select<string>("Server").Items("api-1", "worker-1", "worker-2", "web-10");
        Assert.Equal(["worker-1", "web-10"], servers.Type("w1").FilteredItems);
        Assert.Empty(new Select<string>("Server").Items("api-1", "worker-1").Type("wk").FilteredItems); // k does not start a word
    }

    [Fact]
    public void Accents_do_not_matter_and_the_best_match_comes_first()
    {
        SearchBox<string> city = new SearchBox<string>("City").Items("Stoke on Trent", "Blackpool", "Lerwick", "Trent Bridge", "Montréal");
        Assert.Equal(["Trent Bridge", "Stoke on Trent"], city.Type("trent").FilteredItems);
        Assert.Equal("Québec", new SearchBox<string>().Items("Queens", "Québec").Type("queb").SelectedItem);
        Assert.Equal("Montréal", new SearchBox<string>().Items("London", "Montréal").Type("MONTRE").SelectedItem);
        Assert.Equal("eu-west-2", new SearchBox<string>().Items("eu-west-1", "eu-west-2", "us-west-2").Type("2 eu").SelectedItem);
    }

    [Fact]
    public void The_matching_letters_have_their_own_color()
    {
        Assert.NotEqual(Colors().Type("en").ToAnsi().Split('\n')[1], Colors().Type("gr").ToAnsi().Split('\n')[1]);
        Assert.Equal(Shown.Text(Colors().Type("en"), 80).Split('\n')[1], Shown.Text(Colors().Type("gr"), 80).Split('\n')[1]);
    }

    [Fact]
    public void Nothing_found_is_said_and_cannot_be_chosen()
    {
        Select<string> list = Colors().Type("xyz").Press(ConsoleKey.Enter);
        Assert.Contains("Nothing matches \"xyz\"", list.ToText());
        Assert.Contains("✗ Press Backspace", list.ToText());
        Assert.Equal("Red", Colors().Type("xyz").Press(ConsoleKey.U, ConsoleModifiers.Control).SelectedItem);
        Assert.Equal(3, Colors().Filter(false).Type("xyz").FilteredItems.Count);
    }

    [Fact]
    public void A_search_can_get_its_items_from_the_program()
    {
        SearchBox<string> search = new SearchBox<string>("User").Source(text => text.Length < 2 ? [] : [text + "@one", text + "@two"]);
        Assert.Contains("nothing to choose", search.ToText());
        Assert.Equal("an@two", search.Type("an").Press(ConsoleKey.DownArrow).SelectedItem);
        Assert.Equal(["ann@one", "ann@two"], search.Type("n").FilteredItems);
    }

    // ---------- keys ----------

    [Fact]
    public void The_arrows_wrap_around_only_when_it_is_wanted()
    {
        Assert.Equal("Red", Colors().Press(ConsoleKey.UpArrow).SelectedItem);
        Assert.Equal("Blue", Colors().WrapAround().Press(ConsoleKey.UpArrow).SelectedItem);
        Assert.Equal("Red", Colors().WrapAround().Press(ConsoleKey.UpArrow).Press(ConsoleKey.DownArrow).SelectedItem);
    }

    [Fact]
    public void Pages_and_ends()
    {
        Select<int> list = new Select<int>("Number").Items(Enumerable.Range(1, 100)).MaxRows(5);
        Assert.Equal(6, list.Press(ConsoleKey.PageDown).SelectedItem);
        Assert.Equal(100, list.Press(ConsoleKey.End).SelectedItem);
        Assert.Equal(95, list.Press(ConsoleKey.PageUp).SelectedItem);
        Assert.Equal(1, list.Press(ConsoleKey.Home).SelectedItem);
        Assert.Equal(7, list.Rows(80)); // the question, 5 items and the keys
    }

    [Fact]
    public void Every_item_can_be_seen_while_moving()
    {
        Select<int> list = new Select<int>("Number").Items(Enumerable.Range(1, 40)).MaxRows(6);
        foreach (ConsoleKey key in new[] { ConsoleKey.DownArrow, ConsoleKey.UpArrow })
        {
            for (int i = 0; i < 45; i++)
            {
                list.Press(key);
                Assert.Contains($"❯ {list.SelectedItem} ", list.ToText());
                Assert.Equal(8, list.Rows(80));
            }
        }
    }

    [Fact]
    public void A_low_buffer_shows_the_part_around_the_cursor()
    {
        Select<int> list = new Select<int>("Number").Items(Enumerable.Range(1, 40)).Selected(20);
        var buffer = Rendering.ScreenBuffer.Create(40, 6);
        list.Render(buffer, 0, 0, 40);
        string all = string.Join('\n', Enumerable.Range(0, 6).Select(y => string.Concat(Enumerable.Range(0, 40).Select(x => buffer.ReadCell(x, y).Rune.ToString()))));
        Assert.Contains("Number", all);
        Assert.Contains("❯ 21", all);
        Assert.Contains("Enter", all);
    }

    [Fact]
    public void Numbers_choose_at_once_when_no_other_digit_can_follow()
    {
        Shown.Is("✓ Color  Green", Colors().Style(SelectStyles.Numbered).Type("2"));
        Select<int> many = new Select<int>("Number").Items(Enumerable.Range(101, 12)).Style(SelectStyles.Numbered).Type("1");
        Assert.Equal(101, many.SelectedItem);
        Shown.Is("✓ Number  112", many.Type("2"));
    }

    [Fact]
    public void Letters_choose_at_once()
    {
        Select<string> what = new Select<string>("What now?").Items("Overwrite", "Skip", "Overwrite all").Shortcuts();
        Shown.Is("""
            ? What now?
            ❯ o  Overwrite
              s  Skip
              v  Overwrite all
              ↑↓ move   Enter choose   Esc cancel   letter choose at once
            """, what, 80);
        Shown.Is("✓ What now?  Overwrite all", what.Type("v"));
        Shown.Is("✓ Color  Blue", Colors().Shortcuts(x => x[^1]).Type("e"));
    }

    [Fact]
    public void A_disabled_item_cannot_be_chosen()
    {
        Select<string> list = Colors().Disable(x => x == "Red" ? "sold out" : null);
        Assert.Equal("Green", list.SelectedItem);
        Assert.Contains("Red    (sold out)", list.ToText());
        Assert.Contains("nothing that can be chosen", Colors().Disable(_ => "no").Press(ConsoleKey.Enter).ToText());
    }

    // ---------- many ----------

    private static MultiSelect<string> Toppings() => new MultiSelect<string>("Toppings").Group("Meat", "Ham", "Bacon").Group("Vegetables", "Corn", "Olives");

    [Fact]
    public void A_group_chooses_its_items()
    {
        MultiSelect<string> list = Toppings().Press(ConsoleKey.UpArrow).Type(" ");
        Assert.Equal(["Ham", "Bacon"], list.SelectedItems);
        list.Press(ConsoleKey.DownArrow).Type(" ");
        Assert.Equal(["Bacon"], list.SelectedItems);
        Shown.Is("""
            ? Toppings
              ▣ Meat
            ❯   □ Ham
                ■ Bacon
              □ Vegetables
                □ Corn
                □ Olives
              1 of 4 chosen   Space choose   Enter done   ↑↓ move   Esc cancel   Ctrl+A all
            """, list, 80);
        Shown.Is("✓ Toppings  Bacon", list.Press(ConsoleKey.Enter));
    }

    /// <summary>The blank between two words belongs to the filter as long as a word can follow. Then it chooses.</summary>
    [Fact]
    public void A_blank_between_two_words_does_not_choose_an_item()
    {
        MultiSelect<string> list = new MultiSelect<string>("City").Items("New York", "Newark", "New Delhi", "Oxford").Type("new ");
        Assert.Empty(list.SelectedItems);
        list.Type("d");
        Assert.Empty(list.SelectedItems);
        Assert.DoesNotContain("New York", list.ToText(80));
        Assert.Contains("❯ □ New Delhi", list.ToText(80));
        Assert.Equal(["New Delhi"], list.Type(" ").SelectedItems);
        Shown.Is("✓ City  New Delhi", list.Press(ConsoleKey.Enter));
    }

    [Fact]
    public void A_blank_after_a_whole_name_chooses_it()
    {
        MultiSelect<string> list = new MultiSelect<string>("City").Items("New York", "Newark", "Oxford").Type("ox ");
        Assert.Equal(["Oxford"], list.SelectedItems);
    }

    [Fact]
    public void All_items_are_chosen_and_released_with_one_key()
    {
        MultiSelect<string> list = Toppings().Press(ConsoleKey.A, ConsoleModifiers.Control);
        Assert.Equal(4, list.SelectedItems.Count);
        Assert.Empty(list.Press(ConsoleKey.A, ConsoleModifiers.Control).SelectedItems);
        Assert.Equal(["Olives"], list.Type("oli").Press(ConsoleKey.A, ConsoleModifiers.Control).SelectedItems); // only what is visible
    }

    [Fact]
    public void The_number_of_items_has_limits()
    {
        MultiSelect<string> list = Toppings().Min(1).Max(2).Press(ConsoleKey.Enter);
        Assert.Contains("✗ Please choose at least one", list.ToText());
        list.Press(ConsoleKey.A, ConsoleModifiers.Control);
        Assert.Equal(2, list.SelectedItems.Count);
        Assert.Contains("2 of 4 chosen, at most 2", list.ToText());
        Assert.DoesNotContain("✗", list.ToText());
    }

    [Fact]
    public void Items_can_be_chosen_from_the_start()
    {
        Assert.Equal(["Bacon", "Corn"], Toppings().Preselect("Corn", "Bacon").SelectedItems); // the order of the list
        Assert.Equal(["Corn", "Olives"], new MultiSelect<string>().Preselect(x => x.Contains('o') || x[0] == 'O').Items("Ham", "Corn", "Olives").SelectedItems);
        Shown.Is("✓ Toppings  (nothing)", Toppings().Press(ConsoleKey.Enter));
        Shown.Is("✓ N  1, 2, 3 and 7 more", new MultiSelect<int>("N").Items(Enumerable.Range(1, 10)).Press(ConsoleKey.A, ConsoleModifiers.Control).Press(ConsoleKey.Enter));
    }

    // ---------- looks ----------

    [Fact]
    public void The_looks_differ()
    {
        Assert.True(SelectStyles.All.Count >= 7);
        Shown.Presets<SelectStyle>(typeof(SelectStyles), style => Colors().Selected(1).Style(style));
        Shown.Presets<SelectStyle>(typeof(SelectStyles), style => Toppings().Preselect("Ham").Style(style));
    }

    [Fact]
    public void A_few_short_items_can_stand_in_one_row()
    {
        Shown.Is("""
            ? Color
             Red  ▐Green▌  Blue
              ←→ move   Enter choose   Esc cancel   type to filter
            """, Colors().Style(SelectStyles.Inline).Press(ConsoleKey.RightArrow));
        Assert.Contains("❯ Green\n", Colors().Items("Yellow").Style(SelectStyles.Inline).Selected(1).ToText(8).Replace(" \n", "\n"));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(40)]
    [InlineData(20)]
    [InlineData(12)]
    [InlineData(6)]
    [InlineData(1)]
    public void No_look_is_wider_than_the_window(int width)
    {
        foreach (SelectStyle style in SelectStyles.All)
        {
            foreach (UiComponent list in new UiComponent[]
            {
                new Select<Server>("Which server do you want?").Items(Servers, x => x.Name).GroupBy(x => x.Region).Describe(x => x.Size).Style(style),
                new MultiSelect<int>("Numbers").Items(Enumerable.Range(1, 30)).Style(style),
                new SearchBox<string>("City").Items("London", "東京").Preview(x => new Pane(x)).Style(style),
            })
            {
                (int columns, int rows) = list.Measure(width);
                Assert.InRange(columns, 1, width);
                Assert.Equal(rows, list.ToText(width).TrimEnd('\n').Split('\n').Length);
            }
        }
    }

    [Fact]
    public void A_component_can_show_more_about_the_current_item() => Shown.Is("""
        ? Server
          web-1      │ ╭─ Europe ─╮
        ❯ web-2      │ │ 2 cores  │
          db-1       │ ╰──────────╯
          web-us     │
          cache-us   │
          ↑↓ move   Enter choose   Esc cancel   type to filter
        """, new Select<Server>("Server").Items(Servers, x => x.Name).Selected(1).Preview(x => new Pane(x.Size).Title(x.Region)));
}
