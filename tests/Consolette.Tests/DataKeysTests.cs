using System.Text.Json;
using Xunit;
using static Consolette.Tests.LevelWindow;

namespace Consolette.Tests;

/// <summary>JSON and objects in a window: the user moves through them, opens and closes the groups.</summary>
public sealed class DataKeysTests
{
    private const string Json = """{"id": 7, "customer": {"name": "Ann", "city": "London"}, "tags": ["new", "paid"], "items": [{"name": "Tea", "price": 4.5}, {"name": "Cup", "price": 12}, {"name": "Pot", "price": 30}], "note": null}""";

    private static JsonView Order(JsonStyle? style = null) => JsonView.From(Json).Style(style ?? JsonStyles.Tree);

    private sealed record Customer(string Name, string City);

    private sealed record Item(string Name, double Price);

    private sealed class Purchase
    {
        public int Id { get; set; } = 7;

        public Customer Customer { get; set; } = new("Ann", "London");

        public List<Item> Items { get; } = [new("Tea", 4.5), new("Cup", 12), new("Pot", 30)];
    }

    // ------------------------------------------------------------------ the shapes

    [Fact]
    public void Braces_open_and_close()
    {
        JsonView json = Order(JsonStyles.Colored).MaxItems(1);
        Test(() => json, keys => keys
            .Look(Is("""
                ▾ {
                    "id": 7,
                  ▾ "customer": {
                      "name": "Ann",
                      "city": "London"
                    },
                  ▾ "tags": [
                      "new",
                      … 1 more
                    ],
                  ▾ "items": [
                    ▾ {
                        "name": "Tea",
                        "price": 4.5
                      },
                      … 2 more
                    ],
                    "note": null
                  }
                """))
            .Down(2).Left().Look(_ => Assert.Equal("customer", json.Current)).Down().Left().Look(Is("""
                ▾ {
                    "id": 7,
                  ▸ "customer": { … 2 },
                  ▸ "tags": [ … 2 ],
                  ▾ "items": [
                    ▾ {
                        "name": "Tea",
                        "price": 4.5
                      },
                      … 2 more
                    ],
                    "note": null
                  }
                """))
            .Down(2).Look(_ => Assert.Equal("items[0]", json.Current))
            .Right().Look(_ => Assert.Equal("items[0].name", json.Current))
            .Down(2).Look(w => Assert.Equal("… 2 more", Chosen(w))) // nobody can go to a brace
            .Press(ConsoleKey.End).Look(_ => Assert.Equal("note", json.Current)).Type("q"), 60, 22);
    }

    [Fact]
    public void A_tree_opens_and_closes()
    {
        JsonView json = Order(JsonStyles.Tree).Hide("city");
        Test(() => json, keys => keys.Down().Left().Down(2).Left().Look(Is("""
            ╭─ id        7
            ├▸ customer  … 2 values
            ├▾ tags      ["new", "paid"]
            ├▸ items     … 3 items
            ╰─ note      null
            """)).Up(2).Enter().Look(Is("""
            ╭─ id        7
            ├▾ customer
            │  ├─ name  "Ann"
            │  ╰─ city  ••••••
            ├▾ tags      ["new", "paid"]
            ├▸ items     … 3 items
            ╰─ note      null
            """)).Type("q"));
    }

    [Fact]
    public void Lines_with_the_whole_path_close_with_the_left_arrow()
    {
        JsonView json = Order(JsonStyles.Paths);
        Test(() => json, keys => keys.Down().Look(w => Assert.Equal("customer.name = \"Ann\"", Chosen(w))).Left().Look(Is("""
              id = 7
            ▸ customer = { … 2 }
              tags[0] = "new"
              tags[1] = "paid"
              items[0].name = "Tea"
              items[0].price = 4.5
              items[1].name = "Cup"
              items[1].price = 12
              items[2].name = "Pot"
              items[2].price = 30
              note = null
            """)).Down(3).Left().Left().Look(Is("""
              id = 7
            ▸ customer = { … 2 }
              tags[0] = "new"
              tags[1] = "paid"
            ▸ items = [ … 3 ]
              note = null
            """)).Look(_ => Assert.Equal("items", json.Current)).Right().See("▸ items[0] = { … 2 }").See("items[1].name").Type("q"));
    }

    [Fact]
    public void An_outline_opens_and_closes()
    {
        JsonView json = Order(JsonStyles.Outline).MaxItems(2);
        Test(() => json, keys => keys.Press(ConsoleKey.End).Up(2).Look(_ => Assert.Equal("items[1].price", json.Current)).Left().Left().Up().Look(Is("""
              id        7
            ▾ customer
                name  Ann
                city  London
            ▾ tags      ["new", "paid"]
            ▾ items
              ▾ • 2 values
                  name   Tea
                  price  4.5
              ▸ • … 2 values
                … 1 more
              note      null
            """)).Type("q"), 60, 16);
    }

    [Fact]
    public void An_object_opens_and_closes()
    {
        var view = new ObjectView(new Purchase());
        Test(() => view.Style(ObjectStyles.Tree), keys => keys.Down(2).Left().Look(w => Assert.Equal("Customer", view.Current)).Look(w => Assert.Contains("▸ Customer", w.Text)).Type("-").Right().Type("q"));
        Assert.False(view.IsFolded("Customer"));
        Assert.True(view.IsFolded("Items"));
    }

    // ------------------------------------------------------------------ what was left out

    [Fact]
    public void More_items_come_with_Enter()
    {
        JsonView json = JsonView.From($"[{string.Join(", ", Enumerable.Range(1, 30))}]").Style(JsonStyles.Colored).MaxItems(3);
        Test(() => json, keys => keys.Press(ConsoleKey.End).Look(Is("""
            ▾ [
                1,
                2,
                3,
                … 27 more
              ]
            """)).Look(w => Assert.StartsWith("Enter show more", Names(w)))
            .Enter().Look(w => Assert.Equal("4,", Chosen(w))).Look(_ => Assert.Equal("[3]", json.Current))
            .Press(ConsoleKey.End).Look(w => Assert.Equal("30", Chosen(w))).Type("q"));
        Assert.Contains("… 27 more", Shown.Text(JsonView.From("[1,2,3]").MaxItems(1)).Replace("2 more", "27 more")); // printed as before
    }

    [Fact]
    public void A_list_without_an_end_gives_some_more()
    {
        static IEnumerable<int> Numbers()
        {
            for (int i = 1; ; i++) yield return i;
        }

        var view = new ObjectView(new { Numbers = Numbers() }).MaxItems(12).Style(ObjectStyles.Braces);
        Test(() => view, keys => keys.Press(ConsoleKey.End).Look(w => Assert.Contains("more", Chosen(w))).Enter()
            .Look(w => Assert.Equal("13", Chosen(w))).Down(11).Look(w => Assert.Equal("24", Chosen(w))).Down().Look(w => Assert.Contains("more", Chosen(w))).Type("q"), 40, 10);
    }

    [Fact]
    public void Levels_that_were_left_out_open_too()
    {
        JsonView json = JsonView.From("""{"a": {"b": {"c": {"d": 1}}}, "e": 2}""").Depth(1).Style(JsonStyles.Colored);
        Test(() => json, keys => keys.Down().Look(Is("""
            ▾ {
              ▸ "a": { … 1 },
                "e": 2
              }
            """)).Right().Look(Is("""
            ▾ {
              ▾ "a": {
                ▸ "b": { … 1 }
                },
                "e": 2
              }
            """)).Type("+").See("\"d\": 1").Look(_ => Assert.Equal("a", json.Current)).Type("q"));

        var view = new ObjectView(new { Deep = new { Deeper = new { Deepest = new Purchase() } } }).Depth(1).Style(ObjectStyles.Braces);
        Test(() => view, keys => keys.Type("+").See("Name = \"Pot\"").Type("q"), 60, 30);
    }

    [Fact]
    public void A_loop_in_an_object_ends_also_when_it_is_opened_later()
    {
        var first = new Knot { Name = "one" };
        first.Next = new Knot { Name = "two", Next = first };
        var view = new ObjectView(first).Depth(1).Style(ObjectStyles.Braces);
        string printed = Shown.Text(new ObjectView(first).Style(ObjectStyles.Braces));
        Test(() => view, keys => keys.Type("+").Look(w => Assert.Equal(printed.Count(c => c == '='), w.Text.Count(c => c == '='))).Type("q"));
    }

    private sealed class Knot
    {
        public string Name { get; set; } = "";

        public Knot? Next { get; set; }
    }

    private sealed record Link(int Id, Link? Next);

    /// <summary>Everything that is open is printed later too, and that needs more of the stack with every level.</summary>
    [Fact]
    public void A_long_chain_is_not_opened_to_its_end_at_once()
    {
        Link? chain = null;
        for (int i = 0; i < 9_000; i++) chain = new Link(i, chain);
        var view = new ObjectView(chain);
        Test(() => view, keys => keys.Type("+").Press(ConsoleKey.End).See("▸ Next").Right().See("▾ Next").Type("q"), 80, 12);
        string text = view.ToText(80);
        Assert.Equal(201, text.Split('\n').Count(row => row.Contains("Id ")));
        Assert.EndsWith("… 2 values", text.TrimEnd());
    }

    [Fact]
    public void Json_from_a_document_that_is_closed_opens_deeper()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse("""{"a": {"b": {"c": 1}}}""")!;
        var view = new ObjectView(new { Data = node }).Depth(1).Style(ObjectStyles.Braces);
        Test(() => view, keys => keys.Type("+").See("c = 1").Type("q"));
    }

    // ------------------------------------------------------------------ new data

    [Fact]
    public void An_object_that_changes_keeps_what_the_user_has_opened()
    {
        var order = new Purchase();
        var view = new ObjectView(order).Style(ObjectStyles.Braces).MaxItems(1);
        Test(() => view, keys => keys.Down(2).Left().See("▸ Customer")
            .Look(_ => (order.Id, order.Customer) = (8, new Customer("Evan", "Leeds"))).Down().Up().See("Id = 8").See("▸ Customer").Right().See("Evan")
            .Press(ConsoleKey.End).Enter().See("Pot").Look(_ => order.Items.Add(new Item("Jar", 8))).Up().See("Jar").Type("q"), 60, 26);
    }

    [Fact]
    public void Json_that_is_made_new_for_every_picture_keeps_what_is_open()
    {
        int id = 7;
        Test(() => JsonView.From(Json.Replace("7", $"{id}")).Style(JsonStyles.Tree), keys => keys
            .Down().Left().See("├▸ customer").Look(_ => id = 8).Down().See("8").See("├▸ customer").Up().Right().See("Ann").Type("q"));
    }

    [Fact]
    public void What_is_open_in_a_closed_group_is_open_again_in_a_view_that_is_made_new()
    {
        const string deep = """{"order": {"customer": {"name": "Ann"}, "items": [1, 2, 3, 4]}, "id": 7}""";
        foreach (Func<UiComponent> draw in (Func<UiComponent>[])
        [
            () => JsonView.From(deep).Style(JsonStyles.Colored).Depth(1).MaxItems(2),
            () => new ObjectView(new { Order = new { Customer = new { Name = "Ann" }, Items = new[] { 1, 2, 3, 4 } }, Id = 7 }).Style(ObjectStyles.Braces).Depth(1).MaxItems(2),
        ])
        {
            Test(draw, keys => keys.Down().Right(3).See("Ann").Down(2).Right().See("2 more").Down(3).Enter().See("4").Type("q"), 34, 26);
            Test(draw, keys => keys.Down().Right(3).Down(2).Right().Down(3).Enter()
                .Press(ConsoleKey.Home).Down().Left().Look(w => Assert.DoesNotContain("Ann", w.Text)).Right().See("Ann").See("4").Look(w => Assert.DoesNotContain("more", w.Text)).Type("q"), 34, 26);
        }
    }

    // ------------------------------------------------------------------ beside other parts

    /// <summary>A container measures the view with more room than it gets, and a group that stands in one line there has lines here.</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(6)]
    public void The_arrows_reach_every_value_beside_another_part(int height)
    {
        JsonView json = JsonView.From("""{"id": 7, "tags": ["alpha", "beta", "gamma", "delta"], "customer": {"name": "Ann", "city": "London", "street": "Quay 7"}, "note": null}""");
        var view = new ObjectView(new { Id = 7, Tags = new[] { "alpha", "beta", "gamma", "delta" }, Customer = new Customer("Ann", "London"), Note = "" });
        var text = new Pane("text that is long enough to need some room");
        foreach ((Func<UiComponent> draw, Func<string> current) in ((Func<UiComponent>, Func<string>)[])
        [
            (() => new Columns(json, text), () => json.Current),
            (() => new Columns(text, new Pane(json)), () => json.Current),
            (() => new Columns(view, text), () => view.Current),
        ])
        {
            var down = new List<string>();
            var up = new List<string>();
            Test(draw, keys =>
            {
                for (int i = 0; i < 40; i++) keys.Look(_ => down.Add(current())).Down();
                for (int i = 0; i < 40; i++) keys.Look(_ => up.Add(current())).Up();
                keys.Type("q");
            }, 80, height);
            string[] way = [.. down.Distinct()];
            Assert.Equal(way[^1], down[way.Length - 1]); // every key goes on, and at the end nothing moves
            Assert.Equal(way.Reverse(), up.Distinct());
            Assert.Equal("note", way[^1], ignoreCase: true);
            Assert.Contains("tags[3]", way, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>The container does not say how high the view may be, and one value is higher than the window.</summary>
    [Fact]
    public void The_arrows_go_through_a_value_that_is_higher_than_the_window()
    {
        JsonView json = JsonView.From("""["first", "a long text that needs many rows because there is no room beside the other part of the window", "last"]""");
        foreach ((Func<UiComponent> draw, int height) in ((Func<UiComponent>, int)[])[(() => new Columns(new Pane("text"), new Pane(json)), 17), (() => new Table("A", "B").Row(json, "text"), 12)])
        {
            var paths = new List<string>();
            Test(draw, keys =>
            {
                for (int i = 0; i < 60; i++) keys.Down();
                keys.Look(_ => paths.Add(json.Current));
                for (int i = 0; i < 60; i++) keys.Up();
                keys.Look(_ => paths.Add(json.Current)).Type("q");
            }, 12, height);
            Assert.Equal(["[2]", ""], paths);
        }
    }

    /// <summary>A scroll bar needs two columns. A group that had just enough room without it gets lines, and the user can go to them.</summary>
    [Fact]
    public void The_arrows_do_not_stop_where_the_scroll_bar_takes_the_room()
    {
        var orders = Enumerable.Range(1, 9).Select(i => new { Id = i, Tags = new[] { "alpha", "beta", "gamma" } }).ToArray();
        for (int width = 26; width < 48; width++)
        {
            var view = new ObjectView(orders);
            string before = "?";
            Test(() => view, keys =>
            {
                for (int i = 0; i < 14; i++) keys.Down().Look(_ => Assert.NotEqual(before, before = view.Current));
                keys.Type("q");
            }, width, 12);
        }
    }

    [Fact]
    public void A_group_stands_in_one_line_or_in_several_but_not_both()
    {
        for (int width = 20; width < 80; width++)
        {
            var view = new ObjectView(new { One = new object?[] { 422, null }, Two = "text", Three = new object?[] { "a longer text", 7 } });
            Test(() => new Columns(view, new Pane("a text beside it that is rather long")), keys =>
            {
                foreach (char key in "+-+-+") keys.Type(key.ToString()).Look(Check);
                for (int i = 0; i < 4; i++) keys.Down().Look(Check);
                keys.Type("q");
            }, width, 12);
        }

        static void Check(Recording window)
        {
            string[] rows = window.Text.Split('\n');
            int one = Array.FindIndex(rows, row => row.Contains("▾ One"));
            if (one >= 0 && rows[one].Contains("422")) Assert.DoesNotContain("[0]", rows[one + 1]);
        }
    }

    // ------------------------------------------------------------------ the program

    [Fact]
    public void The_program_folds_by_path_also_before_the_first_picture()
    {
        JsonView json = Order(JsonStyles.Colored).Fold("items").Fold("customer");
        Shown.Is("""
            {
              "id": 7,
              "customer": { … 2 },
              "tags": ["new", "paid"],
              "items": [ … 3 ],
              "note": null
            }
            """, json);
        Assert.True(json.IsFolded("items"));
        json.Fold("items", false).Fold("items[1]").Fold("nobody").FoldAll(false).Fold("items[2]");
        Assert.False(json.IsFolded("items[1]"));
        Assert.True(json.IsFolded("items[2]"));
        Assert.False(json.IsFolded("nobody"));
        json.FoldAll();
        Assert.False(json.IsFolded("")); // or there is nothing to see
        Assert.All(["customer", "tags", "items"], path => Assert.True(json.IsFolded(path)));

        ObjectView view = new ObjectView(new Purchase()).Fold("Customer");
        Assert.True(view.IsFolded("Customer"));
        Assert.Contains("… 2", Shown.Text(view));
        Assert.DoesNotContain("London", Shown.Text(view));
        Assert.DoesNotContain("Tea", Shown.Text(view.FoldAll()));
        Assert.Contains("Tea", Shown.Text(view.FoldAll(false)));
        Assert.Throws<ArgumentNullException>(() => view.Fold(null!));
        Assert.Throws<ArgumentNullException>(() => json.Fold(null!));
    }

    [Theory]
    [InlineData("a.b", "a.b")]
    [InlineData("list[1][0].x", "list[1][0].x")]
    [InlineData("""["odd name"].x""", """["odd name"].x""")]
    [InlineData("a.nobody", "")]
    [InlineData("list[9]", "")]
    public void A_path_finds_a_group(string path, string folded)
    {
        JsonView json = JsonView.From("""{"a": {"b": {"c": 1}}, "list": [1, [{"x": {"y": 1}}]], "odd name": {"x": {"y": 2}}}""").Fold(path);
        Assert.Equal(folded.Length > 0, json.IsFolded(path));
    }

    [Fact]
    public void The_program_hears_what_is_opened_and_chosen()
    {
        var log = new List<string>();
        JsonView json = Order().Hide("city").OnToggle((path, open) => log.Add($"{path} {open}")).OnChoose((path, value) => log.Add($"{path}={value}"));
        Test(() => json, keys => keys.Down().Left().Right().Down().Enter().Down().Enter().Type("q"));
        Assert.Equal(["customer False", "customer True", "customer.name=Ann", "customer.city="], log);

        log.Clear();
        ObjectView view = new ObjectView(new Purchase()).Hide("City").Style(ObjectStyles.Braces).OnToggle((path, open) => log.Add($"{path} {open}")).OnChoose((path, value) => log.Add($"{path}={value ?? "nothing"}"));
        Test(() => view, keys => keys.Down().Enter().Down().Left().Right().Down().Enter().Down().Enter().Type("q"), 60, 26);
        Assert.Equal(["Id=7", "Customer False", "Customer True", "Customer.Name=Ann", "Customer.City=nothing"], log);
    }

    [Fact]
    public void A_name_that_is_there_twice_gives_the_right_value()
    {
        var values = new List<string>();
        JsonView json = JsonView.From("""{"a": 1, "a": 2, "b": [3, 4]}""").Style(JsonStyles.Paths).OnChoose((_, value) => values.Add(value.GetRawText()));
        Test(() => json, keys => keys.Enter().Down().Enter().Press(ConsoleKey.End).Enter().Type("q"));
        Assert.Equal(["1", "2", "4"], values);
    }

    [Fact]
    public void A_loop_of_the_program_can_give_the_keys()
    {
        JsonView json = Order();
        Assert.False(json.HandleKey(Key(ConsoleKey.UpArrow)));
        Assert.True(json.HandleKey(Key(ConsoleKey.DownArrow)));
        Assert.True(json.HandleKey(Key(ConsoleKey.Spacebar, ' ')));
        Assert.True(json.IsFolded("customer"));
        Assert.True(json.HandleKey(Key(ConsoleKey.OemPlus, '+')));
        Assert.False(json.IsFolded("customer"));

        var view = new ObjectView(new Purchase());
        Assert.True(view.HandleKey(Key(ConsoleKey.OemMinus, '-')));
        Assert.True(view.IsFolded("Items"));
        Assert.False(JsonView.From("").HandleKey(Key(ConsoleKey.DownArrow)));
    }

    // ------------------------------------------------------------------ nothing, mistakes, looks, widths

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("7")]
    [InlineData("\"雪の家\"")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{\"a\": ")]
    [InlineData("[[[]]]")]
    public void Small_and_broken_data_is_no_problem(string text)
    {
        foreach (JsonStyle style in JsonStyles.All)
        {
            JsonView json = JsonView.From(text).Style(style);
            Test(() => json, keys => keys.Down().Right().Left().Enter().Type("+-*").Press(ConsoleKey.End).Press(ConsoleKey.PageUp).Type("q"));
        }
    }

    [Fact]
    public void Json_with_a_mistake_is_shown_as_it_is_printed()
    {
        JsonView json = JsonView.From("{\"a\": ").Style(JsonStyles.Colored);
        Test(() => json, keys => keys.Look(Is(Shown.Text(json))).Look(w => Assert.Equal("q close", Names(w)[^7..])).Type("q"));
        Assert.Contains("▲", UI.Capture(() => UI.Browse(json), 60));
    }

    [Theory]
    [MemberData(nameof(Widths))]
    public void Every_look_opens_and_closes_at_every_width(int width)
    {
        const string Wide = """{"name": "雪の家 ❄", "very long name of a value that has no room": {"a": {"b": {"c": {"d": {"e": "a long text with many words that goes on and on"}}}}}, "items": [1, [2, 3], {"x": [4]}]}""";
        foreach (JsonStyle style in JsonStyles.All)
        {
            JsonView json = JsonView.From(Wide).Style(style).LineNumbers(width % 2 == 0).MaxItems(2);
            Test(() => json, keys => keys.Down(3).Left().Left().Right().Press(ConsoleKey.End).Enter().Type("-+*").Press(ConsoleKey.PageUp).Press(ConsoleKey.PageDown).Type("q"), width, 8);
        }

        foreach (ObjectStyle style in ObjectStyles.All)
        {
            ObjectView view = new ObjectView(new Purchase()).Style(style).MaxItems(2);
            Test(() => view, keys => keys.Down(3).Left().Left().Right().Press(ConsoleKey.End).Enter().Type("-+*").Press(ConsoleKey.PageUp).Press(ConsoleKey.PageDown).Type("q"), width, 8);
        }
    }

    public static TheoryData<int> Widths => [1, 2, 3, 5, 8, 11, 14, 17, 24, 31, 40, 80, 200];

    [Fact]
    public void The_whole_text_is_there_at_every_width()
    {
        for (int width = 24; width <= 200; width += 11)
        {
            foreach (JsonStyle style in JsonStyles.All)
            {
                JsonView json = Order(style);
                Test(() => json, keys => keys.Look(w =>
                {
                    Assert.Contains("London", w.Text);
                    Assert.Contains("Pot", w.Text);
                }).Type("q"), width, 60);
            }
        }
    }

    [Fact]
    public void Numbers_count_the_lines_that_are_open()
    {
        JsonView json = Order(JsonStyles.Colored).LineNumbers();
        Test(() => json, keys => keys.Type("-").Look(Is("""
             1 │ ▾ {
             2 │     "id": 7,
             3 │   ▸ "customer": { … 2 },
             4 │   ▸ "tags": [ … 2 ],
             5 │   ▸ "items": [ … 3 ],
             6 │     "note": null
             7 │   }
            """)).Type("q"));
    }

    [Fact]
    public void A_frame_stays_and_the_content_scrolls_in_it()
    {
        JsonView json = Order(JsonStyles.Pane).Title("Order");
        Test(() => json, keys => keys.Press(ConsoleKey.End).Look(w =>
        {
            string[] rows = w.Text.Split('\n');
            Assert.StartsWith("╭─ Order ─", rows[0]);
            Assert.EndsWith("╯", rows[^2]);
            Assert.Contains("\"note\": null", w.Text);
            Assert.Contains("┃", w.Text);
            Assert.All(rows[..^1], row => Assert.Equal(40, row.TrimEnd().Length));
        }).Type("q"), 40, 9);
    }

    [Fact]
    public void In_plain_words_a_closed_group_says_how_much_is_in_it()
    {
        JsonView json = Order(JsonStyles.Pane).Title("Order");
        UI.Plain = true;
        try
        {
            Heard.Is("""
                Order
                > 5 values
                  id: 7
                  customer: { "name": "Ann", "city": "London" }
                  tags: ["new", "paid"]
                  items: 3 items
                    [0]: { "name": "Tea", "price": 4.5 }
                    [1]: { "name": "Cup", "price": 12 }
                    [2]: { "name": "Pot", "price": 30 }
                  note: null
                right: open, left: close, +: open all, -: close all, *: open all below
                ?: all keys, q: close
                [Down]
                >   id: 7
                [Down]
                >   customer: { "name": "Ann", "city": "London" }
                [Left]
                >   customer: closed, 2 values
                """, json);
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Fact]
    public void The_printed_text_stays_the_same_in_a_window_of_a_pager()
    {
        JsonView json = Order(JsonStyles.Colored);
        string before = Shown.Text(json);
        Test(() => json.Scroll(), keys => keys.Look(w => Assert.DoesNotContain("▾", w.Text)).Type("q"), 60, 40);
        Test(() => json, keys => keys.Down().Type("q"));
        Assert.Equal(before, Shown.Text(json));
    }

    // ------------------------------------------------------------------ UI.Browse

    [Fact]
    public void Browse_shows_data_until_q()
    {
        UI.Test(() => UI.Browse(Order().Title("Order")), keys => keys.See("Order").Down().Left().See("▸ customer").Type("q"), 50, 14);
        UI.Test(() => UI.Browse(new ObjectView(new Purchase())), keys => keys.See("▾ Customer").Type("-").See("▸ Customer").Escape(), 50, 24);
        Assert.Equal(UI.Capture(() => UI.Print(Order()), 60), UI.Capture(() => UI.Browse(Order()), 60));
        Assert.Throws<ArgumentNullException>(() => UI.Browse((JsonView)null!));
        Assert.Throws<ArgumentNullException>(() => UI.Browse((ObjectView)null!));
    }

    // ------------------------------------------------------------------ a lot of data

    [Fact]
    public void A_hundred_thousand_values_are_as_quick_as_ten()
    {
        string large = JsonSerializer.Serialize(Enumerable.Range(0, 1_000).Select(i => Enumerable.Range(0, 100).Select(j => $"value {i}.{j} that is long")));
        foreach (JsonStyle style in (JsonStyle[])[JsonStyles.Colored, JsonStyles.Tree, JsonStyles.Paths])
        {
            Speed.AssertFast(2_500, () =>
            {
                JsonView json = JsonView.From(large).Style(style);
                Test(() => json, keys => keys.Down(40).Press(ConsoleKey.End).See("999.99").Press(ConsoleKey.PageUp, 20).Type("-").See("▸").Type("+").Press(ConsoleKey.Home).See("value 0.0").Type("q"), 80, 30);
            });
        }
    }
}
