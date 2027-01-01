using Xunit;
using static Consolette.Tests.LevelWindow;

namespace Consolette.Tests;

/// <summary>A tree in a window: the user moves through it, opens and closes the branches.</summary>
public sealed class TreeKeysTests
{
    private static Tree Shop() => new Tree("shop")
        .Add("src", src => src.Leaf("Program.cs").Add("util", util => util.Leaf("Text.cs").Leaf("Time.cs")))
        .Add("tests", tests => tests.Leaf("TextTests.cs"))
        .Leaf("README.md");

    // ------------------------------------------------------------------ the keys

    [Fact]
    public void The_arrows_move_open_and_close()
    {
        Tree tree = Shop();
        Test(() => tree, keys => keys
            .Look(Is("""
                ▾ shop
                ├─ ▾ src
                │  ├─ Program.cs
                │  ╰─ ▾ util
                │     ├─ Text.cs
                │     ╰─ Time.cs
                ├─ ▾ tests
                │  ╰─ TextTests.cs
                ╰─ README.md
                """))
            .Down().Left().Look(Is("""
                ▾ shop
                ├─ ▸ src  … 2
                ├─ ▾ tests
                │  ╰─ TextTests.cs
                ╰─ README.md
                """)).Look(_ => Assert.Equal("src", tree.Current?.Title))
            .Right().See("Program.cs").Look(_ => Assert.Equal("src", tree.Current?.Title)) // the first one opens
            .Right().Look(_ => Assert.Equal("Program.cs", tree.Current?.Title)) // and the second one goes in
            .Right().Look(_ => Assert.Equal("Program.cs", tree.Current?.Title)) // nothing is below it
            .Left().Look(_ => Assert.Equal("src", tree.Current?.Title)) // up to the branch
            .Left().Left().Look(_ => Assert.Equal("shop", tree.Current?.Title))
            .Left().Look(Is("▸ shop  … 3"))
            .Right().See("▸ src  … 2").Type("q"));
    }

    [Theory]
    [InlineData(ConsoleKey.Enter)]
    [InlineData(ConsoleKey.Spacebar)]
    public void Enter_and_the_space_bar_switch(ConsoleKey key)
    {
        Tree tree = Shop();
        Test(() => tree, keys => keys.Down().Press(key).See("▸ src  … 2").Press(key).See("▾ src").Type("q"));
        Assert.False(tree.Find("shop/src")!.IsFolded);
    }

    [Fact]
    public void One_key_opens_everything_and_one_closes_it()
    {
        Tree tree = Shop();
        Test(() => tree, keys => keys
            .Type("-").Look(Is("""
                ▾ shop
                ├─ ▸ src  … 2
                ├─ ▸ tests  … 1
                ╰─ README.md
                """))
            .Down().Right().Look(Is("""
                ▾ shop
                ├─ ▾ src
                │  ├─ Program.cs
                │  ╰─ ▸ util  … 2
                ├─ ▸ tests  … 1
                ╰─ README.md
                """))
            .Type("*").See("Time.cs").See("▸ tests  … 1") // only what is below this one
            .Type("+").See("TextTests.cs")
            .Type("q"));
        Assert.All([tree.Find("shop/src"), tree.Find("shop/src/util"), tree.Find("shop/tests")], node => Assert.False(node!.IsFolded));
    }

    [Fact]
    public void Closing_everything_leaves_the_user_on_the_branch_above()
    {
        Tree tree = Shop();
        Test(() => tree, keys => keys.Down(5).Look(_ => Assert.Equal("shop/src/util/Time.cs", tree.Current?.Path))
            .Type("-").Look(_ => Assert.Equal("shop/src", tree.Current?.Path)).Type("q"));
    }

    [Fact]
    public void Home_End_and_the_pages_move_in_a_long_tree()
    {
        var tree = new Tree("numbers");
        for (int i = 1; i <= 50; i++) tree.Add($"n{i}");
        Test(() => tree, keys => keys
            .Press(ConsoleKey.End).See("╰─ n50").Look(_ => Assert.Equal("n50", tree.Current?.Title))
            .Press(ConsoleKey.Home).See("▾ numbers").Look(_ => Assert.Equal("numbers", tree.Current?.Title))
            .Press(ConsoleKey.PageDown).Look(_ => Assert.Equal("n10", tree.Current?.Title))
            .Press(ConsoleKey.PageDown).Look(_ => Assert.Equal("n20", tree.Current?.Title))
            .Press(ConsoleKey.PageUp).Look(_ => Assert.Equal("n10", tree.Current?.Title))
            .Press(ConsoleKey.PageUp, 2).Look(_ => Assert.Equal("numbers", tree.Current?.Title))
            .Press(ConsoleKey.PageDown, 20).Look(_ => Assert.Equal("n50", tree.Current?.Title)).Type("q"));
    }

    [Fact]
    public void A_tree_higher_than_the_window_scrolls_with_the_user_and_has_a_bar()
    {
        var tree = new Tree("numbers");
        for (int i = 1; i <= 8; i++) tree.Add($"n{i}");
        Test(() => tree, keys => keys
            .Look(Is("""
                ▾ numbers          ┃
                ├─ n1              ┃
                ├─ n2              │
                ├─ n3              │
                """))
            .Down(3).Look(Is("""
                ▾ numbers          ┃
                ├─ n1              ┃
                ├─ n2              │
                ├─ n3              │
                """))
            .Down().Look(Is("""
                ├─ n1              ┃
                ├─ n2              ┃
                ├─ n3              │
                ├─ n4              │
                """))
            .Up(2).Look(Is("""
                ├─ n1              ┃
                ├─ n2              ┃
                ├─ n3              │
                ├─ n4              │
                """))
            .Press(ConsoleKey.End).Look(Is("""
                ├─ n5              │
                ├─ n6              │
                ├─ n7              ┃
                ╰─ n8              ┃
                """)).Type("q"), 20, 5);
    }

    [Fact]
    public void The_row_of_the_user_stays_in_a_window_that_becomes_lower()
    {
        Tree tree = new Tree("top").Add("a", a => { for (int i = 0; i < 30; i++) a.Leaf($"leaf {i}"); });
        int height = 20;
        Test(() => new Pane(tree).Height(height), keys =>
        {
            keys.Down(14).Look(w => Assert.Equal("leaf 12", Chosen(w))).Look(_ => height = 6).Type("x").Look(w => Assert.Equal("leaf 12", Chosen(w)));
            keys.Look(_ => height = 3).Type("x").Look(w => Assert.Equal("leaf 12", Chosen(w))).Look(_ => height = 20).Type("x").Look(w => Assert.Equal("leaf 12", Chosen(w))).Type("q");
        }, 40, 22);
    }

    [Fact]
    public void What_was_opened_comes_into_the_window()
    {
        var tree = new Tree("shop");
        for (int i = 1; i <= 4; i++) tree.Add($"n{i}");
        tree.Add("last", last => last.Leaf("a").Leaf("b").Fold());
        Test(() => tree, keys => keys.Press(ConsoleKey.End).See("▸ last  … 2").Right().Look(Is("""
            ├─ n3              │
            ├─ n4              │
            ╰─ ▾ last          ┃
               ├─ a            ┃
               ╰─ b            ┃
            """)).Type("q"), 20, 6);
    }

    [Fact]
    public void A_branch_with_many_rows_can_be_read_to_its_end()
    {
        Tree tree = new Tree("top").Leaf(new StyledLine("a\nb\nc\nd\ne\nf")).Leaf("z");
        Test(() => tree, keys => keys.Down().See("├─ a").Down(3).See("│  f").Down(5).See("╰─ z").Up().See("│  f").Up(12).See("▾ top").Type("q"), 20, 5);
    }

    // ------------------------------------------------------------------ what the user sees

    [Fact]
    public void Only_the_part_with_the_focus_shows_where_the_user_is()
    {
        Tree left = Shop(), right = new Tree("other").Leaf("x");
        Test(() => new Stack(left, right), keys => keys
            .Down().Look(w => Assert.Equal("▾ src", Chosen(w)))
            .Tab().Look(w => Assert.Equal("▾ other", Chosen(w)))
            .Left().See("▸ other  … 1").See("▾ src")
            .Tab().Look(w => Assert.Equal("▾ src", Chosen(w))).Type("q"), 40, 16);
    }

    [Fact]
    public void The_line_of_keys_says_what_works_here()
    {
        Tree tree = Shop();
        Test(() => tree, keys => keys
            .Look(w => Assert.Equal("← close   + open all   - close all   * open all below", Names(w)[..53]))
            .Press(ConsoleKey.End).Look(w => Assert.Equal("← up   + open all   - close all", Names(w)[..31]))
            .Up(2).Left().Look(w => Assert.Equal("→ open   ← up   + open all", Names(w)[..26])).Type("q"), 100);
    }

    [Fact]
    public void A_tree_without_branches_to_open_offers_no_such_keys() => Test(() => new Tree().Leaf("a").Leaf("b"), keys => keys
        .Look(w => Assert.Equal("? all keys   q close", Names(w))).Type("q"));

    [Fact]
    public void Nothing_at_all_is_no_problem()
    {
        var tree = new Tree();
        Test(() => tree, keys => keys.Down().Right().Left().Enter().Type("+-*").Press(ConsoleKey.End).Look(Is(string.Empty)).Type("q"));
        Assert.Null(tree.Current);
    }

    [Fact]
    public void One_leaf_alone_can_be_chosen()
    {
        var chosen = new List<string>();
        Tree tree = new Tree().Leaf("only").OnChoose(node => chosen.Add(node.Path));
        Test(() => tree, keys => keys.Look(Is("only"))
            .Look(w => Assert.StartsWith("Enter choose", Names(w))).Enter().Type("q"));
        Assert.Equal(["only"], chosen);
    }

    [Theory]
    [MemberData(nameof(Looks))]
    public void Every_look_can_be_opened_and_closed_at_every_width(int look)
    {
        foreach (int width in (int[])[1, 2, 3, 5, 8, 13, 21, 40, 80, 200])
        {
            Tree tree = Shop().Style(TreeStyles.All[look]);
            tree.Leaf("雪の家 ❄ a very long name that has no room in a small window");
            Test(() => tree, keys => keys.Down().Left().Look(_ => Assert.True(tree.Find("shop/src")!.IsFolded)).Right().Press(ConsoleKey.End).Type("-+").Up(3).Type("*").Type("q"), width, 6);
            Assert.False(tree.Find("shop/src")!.IsFolded);
        }
    }

    public static TheoryData<int> Looks => [.. Enumerable.Range(0, TreeStyles.All.Count)];

    [Theory]
    [InlineData(10, "▸ src  … 2")]
    [InlineData(9, "▸ src")]
    public void The_number_of_what_is_hidden_needs_room_behind_the_name(int width, string row) => Test(() => new Tree().Add("src", src => src.Leaf("a").Leaf("b").Fold()).Leaf("x"), keys => keys
        .Look(w => Assert.Equal(row, w.Text.Split('\n')[0].TrimEnd())).Type("q"), width);

    [Fact]
    public void Simple_signs_are_there_too()
    {
        Tree tree = Shop().Ascii();
        Test(() => tree, keys => keys.Down().Left().Look(Is("""
            * shop
            +- > src  ... 2
            +- * tests
            |  +- TextTests.cs
            +- README.md
            """)).Type("q"));
    }

    [Fact]
    public void The_row_of_the_user_can_be_seen_in_a_light_theme()
    {
        using var scope = ThemeManager.Use(UiThemes.Daybreak);
        Test(Shop, keys => keys.Down().Look(w => Assert.Equal("▾ src", Chosen(w))).Type("q"));
    }

    [Fact]
    public void In_plain_words_a_mark_and_the_word_closed_say_the_same()
    {
        Tree tree = Shop();
        UI.Plain = true;
        try
        {
            Heard.Is("""
                > shop
                  src
                    Program.cs
                    util
                      Text.cs
                      Time.cs
                  tests
                    TextTests.cs
                  README.md
                right: open, left: close, +: open all, -: close all, *: open all below
                ?: all keys, q: close
                [Down]
                >   src
                [Left]
                >   src, closed, 2 inside
                """, tree);
        }
        finally
        {
            UI.Plain = false;
        }
    }

    // ------------------------------------------------------------------ the program

    [Fact]
    public void A_tree_that_is_made_new_for_every_picture_keeps_what_is_open()
    {
        int pictures = 0;
        var paths = new List<string> { "docs/guide.md", "docs/words.md", "src/app/main.cs", "src/app/util.cs", "src/core/text.cs" };
        Test(() =>
        {
            pictures++;
            return Tree.FromPaths(paths);
        }, keys => keys
            .Down(3).Left().See("▸ src")
            .Up().Down().See("▸ src")
            .Look(_ => paths.Insert(0, "assets/logo.png")) // another one comes before it
            .Up().Down().See("assets").See("▸ src  … 2")
            .Right().See("▾ src").Down().Left().Look(Is("""
                ▾ assets
                ╰─ logo.png
                ▾ docs
                ├─ guide.md
                ╰─ words.md
                ▾ src
                ├─ ▸ app  … 2
                ╰─ ▾ core
                   ╰─ text.cs
                """)).Type("q"));
        Assert.True(pictures > 5);
    }

    /// <summary>A folder that is read when somebody opens it can be empty.</summary>
    [Fact]
    public void An_empty_branch_that_was_opened_has_no_sign_any_more()
    {
        Tree kept = Make();
        foreach (Func<Tree> draw in (Func<Tree>[])[() => kept, Make])
        {
            Test(draw, keys => keys.See("▸ tmp").Down().Right().Look(Is("""
                ▾ disk
                ├─ tmp
                ╰─ home
                """)).Up().Look(w => Assert.DoesNotContain("▸", w.Text)).Type("q"));
        }

        static Tree Make() => new Tree("disk").Add("tmp", tmp => tmp.Fold()).Leaf("home");
    }

    /// <summary>The row of the user has a blank behind it. In columns that are as wide as their content it must not need more room.</summary>
    [Fact]
    public void What_stands_beside_a_tree_does_not_move_with_the_user()
    {
        Tree tree = Shop();
        foreach (Func<UiComponent> draw in (Func<UiComponent>[])[() => new Columns(tree, new Pane("text")), () => new Table("Files", "Text").Row(tree, "text")])
        {
            var places = new HashSet<int>();
            Test(draw, keys =>
            {
                for (int i = 0; i < 9; i++) keys.Look(w => places.Add(w.Text.Split('\n').First(row => row.Contains("text")).IndexOf("text", StringComparison.Ordinal))).Down();
                keys.Type("q");
            }, 60, 14);
            Assert.Single(places);
        }
    }

    [Fact]
    public void What_the_program_folds_later_counts_more_than_what_the_user_did()
    {
        bool folded = false;
        Test(() => new Tree("top").Add("a", a => a.Leaf("x").Fold(folded)).Leaf("b"), keys => keys
            .Down().Left().See("▸ a").Right().See("▾ a").Look(_ => folded = true).Down().See("▸ a  … 1").Type("q"));
    }

    [Fact]
    public void Two_trees_of_every_picture_do_not_change_places() => Test(() => new Stack(new Tree("one").Leaf("a"), new Tree("two").Leaf("b")), keys => keys
        .Tab().Left().See("▾ one").See("▸ two  … 1").Tab().Left().See("▸ one  … 1").See("▸ two  … 1").Type("q"));

    [Fact]
    public void The_program_hears_what_is_opened_and_chosen()
    {
        var log = new List<string>();
        Tree tree = Shop().OnToggle(node => log.Add($"{node.Path} {(node.IsFolded ? "closed" : "open")}")).OnChoose(node => log.Add(node.Path));
        Test(() => tree, keys => keys.Down().Left().Right().Right().Enter().Type("-").Type("q"));
        Assert.Equal(["shop/src closed", "shop/src open", "shop/src/Program.cs", "shop/src closed", "shop/tests closed", "shop/src/util closed"], log);
    }

    [Fact]
    public void A_branch_can_be_filled_when_it_is_opened()
    {
        Tree tree = new Tree("disk").Add("home", home => home.Fold()).Add("tmp", tmp => tmp.Fold());
        tree.OnToggle(node =>
        {
            if (!node.IsFolded && node.Children.Count == 0) node.Leaf("Ann").Add("Evan").Fold();
        });
        Test(() => tree, keys => keys.Look(Is("""
            ▾ disk
            ├─ ▸ home
            ╰─ ▸ tmp
            """)).Down().Right().Look(Is("""
            ▾ disk
            ├─ ▾ home
            │  ├─ Ann
            │  ╰─ ▸ Evan
            ╰─ ▸ tmp
            """)).Type("q"));
    }

    [Fact]
    public void The_program_folds_and_asks()
    {
        Tree tree = Shop().FoldAll();
        Assert.False(tree.Nodes[0].IsFolded); // or nothing could be seen
        Assert.True(tree.Find("shop/src/util")!.IsFolded);
        Assert.Null(tree.Find("shop/src/nobody"));
        Assert.Null(tree.Find(""));
        Assert.Equal("shop/src/util", tree.Find("shop/src/util")!.Path);
        Assert.Equal("src", tree.Find("shop/src/util")!.Parent!.Title);
        Assert.Null(tree.Nodes[0].Parent);
        tree.FoldAll(false);
        Assert.False(tree.Find("shop/src/util")!.IsFolded);
        Assert.Equal(["a", "b"], new Tree().Leaf("a").Leaf("b").Nodes.Select(n => n.Title));
        Assert.Throws<ArgumentNullException>(() => tree.Find(null!));
    }

    [Fact]
    public void Own_data_stands_behind_the_branches()
    {
        Tree tree = Tree.From([1, 10], n => $"{n}", n => n < 100 ? [n * 100 + n] : null);
        Assert.Equal([1, 10], tree.Nodes.Select(n => n.Item));
        Assert.Equal(101, tree.Nodes[0].Children[0].Item);
        Assert.Null(Shop().Nodes[0].Item);
    }

    [Fact]
    public void A_loop_of_the_program_can_give_the_keys()
    {
        Tree tree = Shop();
        Assert.True(tree.HandleKey(Key(ConsoleKey.DownArrow)));
        Assert.True(tree.HandleKey(Key(ConsoleKey.LeftArrow)));
        Assert.True(tree.Find("shop/src")!.IsFolded);
        Assert.True(tree.HandleKey(Key(ConsoleKey.Home)));
        Assert.False(tree.HandleKey(Key(ConsoleKey.Home)));
        Assert.False(tree.HandleKey(Key(ConsoleKey.UpArrow)));
        Assert.False(tree.HandleKey(Key(ConsoleKey.X, 'x')));
        Assert.False(tree.HandleKey(Key(ConsoleKey.Enter)) && tree.Current is null);
        UI.Test(() => { UI.FullScreen(screen => { do screen.Show(tree); while (tree.HandleKey(screen.ReadKey())); }); }, keys => keys
            .Right().Down().Look(w => Assert.Equal("▸ src  … 2", Chosen(w))).Type("x"), 30, 8);
    }

    [Fact]
    public void The_keys_that_the_tree_does_not_use_go_to_the_program()
    {
        var pressed = new List<ConsoleKey>();
        Tree tree = Shop();
        UI.Test(() => UI.FullScreen(() => tree, key =>
        {
            pressed.Add(key.Key);
            return key.Key != ConsoleKey.Q;
        }), keys => keys.Up().Down().Press(ConsoleKey.End).Enter().Type("q"), 40, 12);
        Assert.Equal([ConsoleKey.UpArrow, ConsoleKey.Enter, ConsoleKey.Q], pressed);
    }

    // ------------------------------------------------------------------ everywhere else it stays a picture

    [Fact]
    public void What_is_printed_has_no_signs_and_no_chosen_row()
    {
        Tree tree = Shop();
        const string All = """
            shop
            ├─ src
            │  ├─ Program.cs
            │  ╰─ util
            │     ├─ Text.cs
            │     ╰─ Time.cs
            ├─ tests
            │  ╰─ TextTests.cs
            ╰─ README.md
            """;
        Shown.Is(All, tree);
        string? inside = null;
        Test(() =>
        {
            inside = tree.ToText(40);
            return tree;
        }, keys => keys.Down().Type("q"));
        Assert.Equal(All.ReplaceLineEndings("\n"), string.Join('\n', inside!.Split('\n').Select(row => row.TrimEnd())).TrimEnd('\n'));
        Shown.Is(All, tree);
        tree.HandleKey(Key(ConsoleKey.LeftArrow));
        Assert.StartsWith("shop", Shown.Text(tree)); // folded by the user, and it says so
    }

    [Fact]
    public void A_tree_in_a_pager_is_scrolled_by_the_pager()
    {
        Tree tree = Shop();
        Pager pager = tree.Scroll();
        Test(() => pager, keys => keys.Look(w => Assert.DoesNotContain("▾", w.Text)).Down().Left().See("src").Type("q"), 40, 6);
        Assert.False(tree.Find("shop/src")!.IsFolded);
    }

    // ------------------------------------------------------------------ UI.Browse

    [Fact]
    public void Browse_shows_a_tree_until_q()
    {
        Tree tree = Shop().Title("My project");
        Recording after = UI.Test(() => UI.Browse(tree), keys => keys.See("My project").See("▾ shop").Down().Left().See("▸ src  … 2").See("q close").Type("q"), 50, 12);
        Assert.DoesNotContain("shop", after.Text);
        Assert.True(tree.Find("shop/src")!.IsFolded);
        Assert.Throws<ArgumentNullException>(() => UI.Browse((Tree)null!));
    }

    [Fact]
    public void Browse_prints_the_tree_where_nobody_can_press_a_key() =>
        Assert.Equal(UI.Capture(() => UI.Print(Shop()), 60), UI.Capture(() => UI.Browse(Shop()), 60));

    [Fact]
    public async Task Ctrl_C_ends_Browse_like_every_question()
    {
        using var person = new RemotePerson(60);
        Task program = person.Runs(() =>
        {
            Assert.Throws<OperationCanceledException>(() => UI.Browse(Shop()));
            UI.Print("after it");
        });
        person.Sees("shop").Types("\x03").Sees("after it");
        await program;
    }

    [Fact]
    public void The_program_can_stop_Browse()
    {
        using var stop = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => UI.Test(() => Shop().Browse(stop.Token), keys => keys.See("▾ shop").Look(_ => stop.Cancel()).Down().See("nothing more")));
        Assert.Throws<OperationCanceledException>(() => Shop().Browse(stop.Token));
    }

    // ------------------------------------------------------------------ a lot of branches

    [Fact]
    public void A_hundred_thousand_branches_are_as_quick_as_ten()
    {
        var tree = new Tree("all");
        for (int i = 0; i < 1_000; i++)
        {
            TreeNode group = tree.Add($"group {i}");
            for (int j = 0; j < 100; j++) group.Leaf($"leaf {i}.{j}");
        }

        Speed.AssertFast(1_500, () => Test(() => tree, keys =>
        {
            for (int i = 0; i < 40; i++) keys.Down();
            keys.Press(ConsoleKey.End).See("leaf 999.99").Press(ConsoleKey.PageUp, 20).Type("-").See("▸ group 999  … 100").Type("+").See("▾ group ").Press(ConsoleKey.Home).See("▾ all").Type("q");
        }, 80, 30));
    }
}
