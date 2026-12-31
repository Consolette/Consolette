using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Clicks and the wheel, from the code of the terminal to the part that gets them.</summary>
public sealed class MouseTests
{
    // ---------- the messages of the terminal ----------

    private static List<ConsoleKeyInfo> Decoded(params string[] pieces)
    {
        var keys = new KeyDecoder { TellsMouse = true };
        foreach (string piece in pieces) keys.Add(Encoding.UTF8.GetBytes(piece));
        keys.Finish();
        var all = new List<ConsoleKeyInfo>();
        while (keys.HasKey) all.Add(keys.Next());
        return all;
    }

    [Theory]
    [InlineData("\e[<0;1;1M", MouseAction.Press, 0, 0, ConsoleModifiers.None)]
    [InlineData("\e[<0;12;5M", MouseAction.Press, 11, 4, ConsoleModifiers.None)]
    [InlineData("\e[<0;300;120M", MouseAction.Press, 299, 119, ConsoleModifiers.None)] // beyond what the old way could say
    [InlineData("\e[<4;2;3M", MouseAction.Press, 1, 2, ConsoleModifiers.Shift)]
    [InlineData("\e[<8;2;3M", MouseAction.Press, 1, 2, ConsoleModifiers.Alt)]
    [InlineData("\e[<16;2;3M", MouseAction.Press, 1, 2, ConsoleModifiers.Control)]
    [InlineData("\e[<0;12;5m", MouseAction.Release, 11, 4, ConsoleModifiers.None)]
    [InlineData("\e[<32;12;5m", MouseAction.Release, 11, 4, ConsoleModifiers.None)] // so do a few terminals say it
    [InlineData("\e[<32;12;5M", MouseAction.Drag, 11, 4, ConsoleModifiers.None)]
    [InlineData("\e[<36;12;5M", MouseAction.Drag, 11, 4, ConsoleModifiers.Shift)]
    [InlineData("\e[<64;2;3M", MouseAction.WheelUp, 1, 2, ConsoleModifiers.None)]
    [InlineData("\e[<65;2;3M", MouseAction.WheelDown, 1, 2, ConsoleModifiers.None)]
    [InlineData("\e[<2;12;5M", MouseAction.Menu, 11, 4, ConsoleModifiers.None)] // the right button
    [InlineData("\e[<18;12;5M", MouseAction.Menu, 11, 4, ConsoleModifiers.Control)]
    [InlineData("\e[<35;12;5M", MouseAction.Move, 11, 4, ConsoleModifiers.None)] // no button
    [InlineData("\e[<34;12;5M", MouseAction.Move, 11, 4, ConsoleModifiers.None)] // the right button is down
    [InlineData("\e[<51;12;5M", MouseAction.Move, 11, 4, ConsoleModifiers.Control)]
    [InlineData("\e[<28;900;345M", MouseAction.Press, 899, 344, ConsoleModifiers.Shift | ConsoleModifiers.Alt | ConsoleModifiers.Control)] // the last place of the largest window
    [InlineData("\e[<32;901;346M", MouseAction.Drag, 899, 344, ConsoleModifiers.None)] // a way goes on along the edge
    [InlineData("\e[<0;5000;5m", MouseAction.Release, 899, 4, ConsoleModifiers.None)]
    internal void A_message_of_the_mouse_is_one_key_with_its_place(string code, MouseAction action, int column, int row, ConsoleModifiers held)
    {
        ConsoleKeyInfo key = Assert.Single(Decoded(code));
        Assert.Equal(new MouseReport(action, column, row, held), MouseReport.Of(key));
    }

    [Theory]
    [InlineData("\e[<1;12;5M")] // the button in the middle
    [InlineData("\e[<2;12;5m")] // the right button goes up
    [InlineData("\e[<33;12;5M")] // a movement with the button in the middle
    [InlineData("\e[<35;12;5m")]
    [InlineData("\e[<65;12;5m")]
    [InlineData("\e[<66;12;5M")] // the wheel to the side
    [InlineData("\e[<128;12;5M")] // a button at the side
    [InlineData("\e[<0;0;5M")]
    [InlineData("\e[<0;5;0M")]
    [InlineData("\e[<0;5M")]
    [InlineData("\e[<0;5;5;5M")]
    [InlineData("\e[<;;M")]
    [InlineData("\e[<M")]
    [InlineData("\e[<0;99999999999;5M")]
    [InlineData("\e[>0;5;5M")]
    [InlineData("\e[<0;901;5M")] // a click behind the last place would hit something else
    [InlineData("\e[<65;5;346M")]
    public void Everything_else_about_the_mouse_is_no_key(string code) => Assert.Equal("ab", string.Concat(Decoded("a" + code + "b").Select(key => key.KeyChar)));

    [Fact]
    public void A_message_that_comes_in_pieces_is_one_click()
    {
        ConsoleKeyInfo key = Assert.Single(Decoded("\e[<", "0;1", "2;5", "M"));
        Assert.Equal(new MouseReport(MouseAction.Press, 11, 4), MouseReport.Of(key));
    }

    /// <summary>A program can be busy while the pointer moves. Then only the last place counts, and nothing else is lost.</summary>
    [Fact]
    public void Movements_that_nobody_has_read_yet_are_one()
    {
        string Said(params string[] pieces) => string.Join(' ', Decoded(pieces).Select(key => MouseReport.Of(key) is { } at ? $"{at.Action}@{at.Column},{at.Row}" : key.KeyChar.ToString()));

        Assert.Equal("Press@0,0 Drag@4,1 Release@4,1", Said("\e[<0;1;1M\e[<32;2;1M\e[<32;3;1M", "\e[<32;4;1M\e[<32;5;2M\e[<0;5;2m"));
        Assert.Equal("Drag@1,0 a Drag@2,0 WheelUp@2,0 WheelUp@2,0 Drag@4,0", Said("\e[<32;2;1Ma\e[<32;3;1M\e[<64;3;1M\e[<64;3;1M\e[<32;4;1M\e[<32;5;1M"));
        Assert.Equal("Move@2,0 Press@2,0 Drag@3,0 Release@3,0 Move@5,0", Said("\e[<35;2;1M\e[<35;3;1M\e[<0;3;1M\e[<32;4;1M\e[<0;4;1m\e[<35;5;1M\e[<35;6;1M"));
    }

    [Fact]
    public void Clicks_and_letters_keep_their_order()
    {
        List<ConsoleKeyInfo> keys = Decoded("a\e[<0;1;1Mb\e[<0;2;2Mc");
        Assert.Equal(5, keys.Count);
        Assert.Equal("abc", string.Concat(new[] { keys[0], keys[2], keys[4] }.Select(key => key.KeyChar)));
        Assert.Equal((0, 1), (MouseReport.Of(keys[1])!.Value.Column, MouseReport.Of(keys[3])!.Value.Column));
    }

    [Fact]
    public void A_real_key_is_never_a_click()
    {
        foreach (char letter in "\0a\u00ff") // a keyboard from Brazil has a "/" with a number that has no name
        {
            for (int number = 0; number < 256; number++) Assert.Null(MouseReport.Of(new ConsoleKeyInfo(letter, (ConsoleKey)number, false, false, false)));
        }

        foreach (char letter in "a\u00ff\u0101\uffff") Assert.Null(MouseReport.Of(new ConsoleKeyInfo(letter, ConsoleKey.None, false, false, false)));
        Assert.Null(MouseReport.Of(new ConsoleKeyInfo('\uffff', (ConsoleKey)255, false, false, false)));
    }

    /// <summary>A click waits among the keys. A program looks there for "q" and for names of keys, and a click must not be one of them.</summary>
    [Fact]
    public void Every_place_is_a_key_of_its_own_that_no_program_looks_for()
    {
        int wrong = 0;
        for (int row = 0; row < MouseReport.MostRows; row++)
        {
            for (int column = 0; column < MouseReport.MostColumns; column++)
            {
                foreach (MouseAction action in Enum.GetValues<MouseAction>())
                {
                    var report = new MouseReport(action, column, row, (ConsoleModifiers)((row + column) % 8));
                    ConsoleKeyInfo key = report.ToKey();
                    if (MouseReport.Of(key) != report || key.KeyChar < 0x300 || key.Key.ToString() != ((int)key.Key).ToString()) wrong++;
                }
            }
        }

        Assert.Equal(0, wrong);
    }

    [Fact]
    public void A_click_can_wait_while_others_come()
    {
        List<ConsoleKeyInfo> keys = Decoded([.. Enumerable.Range(1, 1000).Select(number => $"\e[<0;{number % 200 + 1};{number / 200 + 1}M")]);
        Assert.Equal(Enumerable.Range(1, 1000).Select(number => (number % 200, number / 200)), keys.Select(key => (MouseReport.Of(key)!.Value.Column, MouseReport.Of(key)!.Value.Row)));
    }

    /// <summary>With <see cref="UI.Serve(Action)"/> many people click in one process.</summary>
    [Fact]
    public async Task Nobody_gets_the_click_of_somebody_else()
    {
        async Task<int> Person(int row)
        {
            await Task.Yield();
            var keys = new KeyDecoder { TellsMouse = true };
            int wrong = 0;
            for (int column = 1; column <= 800; column++)
            {
                keys.Add(Encoding.ASCII.GetBytes($"\e[<0;{column};{row}M"));
                if (column % 8 != 0) continue; // the program was busy for a moment
                for (int at = column - 8; keys.HasKey; at++) wrong += MouseReport.Of(keys.Next()) == new MouseReport(MouseAction.Press, at, row - 1) ? 0 : 1;
            }

            return wrong;
        }

        Assert.All(await Task.WhenAll(Enumerable.Range(1, 40).Select(Person)), wrong => Assert.Equal(0, wrong));
    }

    /// <summary>The second one of two quick clicks on "Close" is for no question that comes after the window.</summary>
    [Fact]
    public void A_click_that_nobody_has_read_goes_with_its_window()
    {
        var keys = new KeyDecoder { TellsMouse = true };
        keys.Add("a\e[<0;1;1M\e[<0;1;1mb\e[<0;1;1M"u8);
        Assert.Equal(5, keys.Count);
        keys.TellsMouse = false;
        Assert.Equal("ab", string.Concat(keys.TakeRest().Select(key => key.KeyChar)));
    }

    [Fact]
    public void The_key_of_a_click_is_no_letter_for_a_program_that_reads_the_keys_itself()
    {
        var given = new GivenClicks();
        for (int i = 0; i < 100; i++)
        {
            var report = new MouseReport(i % 2 == 0 ? MouseAction.Press : MouseAction.WheelDown, i, 2, ConsoleModifiers.Shift);
            ConsoleKeyInfo key = given.KeyOf(report);
            Assert.Equal(report, given.Of(key));
            Assert.Null(MouseReport.Of(key)); // it means nothing to another window
            Assert.True(char.IsControl(key.KeyChar) && key.KeyChar > '\x7f', $"{(int)key.KeyChar}");
        }

        Assert.Null(given.Of(new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false)));
        Assert.Null(new GivenClicks().Of(given.KeyOf(default)));
    }

    /// <summary>A program with a loop of its own looks at the letters first, and gives the rest to its parts. The clicks before must not end it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)] // a key of a window begins such a loop
    public void Many_clicks_do_not_press_a_key_of_the_program(bool inside)
    {
        const int Times = 300; // more than there are letters
        int clicks = 0;
        string typed = string.Empty;
        Select<string> towns = new Select<string>("Town").Items(Towns).OnMove(_ => clicks++);
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            if (inside) screen.Run(() => towns, own => own.On("F2", "loop", Loop));
            else Loop();

            void Loop()
            {
                while (true)
                {
                    screen.Show(towns);
                    ConsoleKeyInfo key = screen.ReadKey();
                    if (key.Key == ConsoleKey.Escape) return;
                    if (!char.IsControl(key.KeyChar)) typed += key.KeyChar;
                    else screen.Use(key);
                }
            }
        }), keys =>
        {
            if (inside) keys.Press(ConsoleKey.F2);
            for (int i = 0; i < Times; i++) keys.Click(i % 2 == 0 ? "Durham" : "London");
            keys.Escape();
            if (inside) keys.Escape();
        }, 40, 10);
        Assert.Equal((string.Empty, Times), (typed, clicks));
    }

    // ---------- clicks in a window ----------

    private static void Try(Func<UiComponent> draw, Action<UiKeys> keys, int width = 60, int height = 12) =>
        UI.Test(() =>
        {
            UI.FullScreen(screen =>
            {
                screen.Mouse();
                screen.Run(draw);
            });
        }, keys, width, height);

    private static TabBar Tabs() => new TabBar().Add("One", "first page").Add("Two", "second page").Add("Three", "third page");

    [Fact]
    public void A_click_opens_a_tab()
    {
        TabBar tabs = Tabs();
        Try(() => tabs, keys => keys.See("first page").Click("Three").See("third page").Click("Two").See("second page").Type("q"));
    }

    [Fact]
    public void A_click_finds_its_tab_through_frames_and_beside_wide_characters()
    {
        TabBar tabs = new TabBar().Add("日本", "first page").Add("Two", "second page");
        var page = new Stack("名前 above", new Pane(new Pane(tabs)).Title("a frame"));
        Try(() => page, keys => keys.See("first page").Click("Two").See("second page").Click("日本").See("first page").Type("q"));
    }

    [Theory]
    [InlineData(20)]
    [InlineData(80)]
    [InlineData(200)]
    public void Every_look_of_the_tabs_takes_clicks_at_every_width(int width)
    {
        foreach (TabBarStyle style in TabBarStyles.All)
        {
            TabBar tabs = new TabBar().Add("A", "first page").Add("B", "second page").Style(style);
            Try(() => tabs, keys => keys.Click("B").See("second page").Click("A").See("first page").Type("q"), width);
        }
    }

    [Fact]
    public void A_click_beside_everything_changes_nothing()
    {
        TabBar tabs = Tabs();
        Try(() => new Pane(tabs), keys => keys.Click(0, 0).Click(59, 11).Click(500, 500).Click("first page").See("first page").Type("q"));
    }

    [Fact]
    public void A_click_gives_the_focus_to_a_part()
    {
        TabBar one = new TabBar().Add("Ann", "a").Add("Evan", "b"), two = new TabBar().Add("Leeds", "c").Add("London", "d");
        Try(() => new Stack(one, two), keys => keys
            .Look(_ => Assert.Equal((true, false), (((IKeyTaker)one).HasFocus, ((IKeyTaker)two).HasFocus)))
            .Click("Leeds")
            .Look(_ => Assert.Equal((false, true), (((IKeyTaker)one).HasFocus, ((IKeyTaker)two).HasFocus)))
            .Right().See("d").Type("q"));
    }

    [Fact]
    public void The_wheel_scrolls_the_part_below_the_pointer_and_leaves_the_focus()
    {
        TabBar tabs = Tabs();
        var text = new Pager(string.Join('\n', Enumerable.Range(1, 60).Select(i => $"line {i}")));
        var page = new Split("tabs", "text").Area("tabs", a => a.Size(3)).Show("tabs", tabs).Show("text", text);
        Try(() => page, keys => keys.See("line 1").Wheel(2, 6).See("line 4").Look(window => Assert.DoesNotContain("line 1\n", window.Text))
            .Look(_ => Assert.True(((IKeyTaker)tabs).HasFocus)).Wheel(2, 6, -1).See("line 1").Type("q"));
    }

    private static readonly string[] Towns = ["Leeds", "London", "Durham", "Bolton"];

    [Fact]
    public void A_click_goes_to_an_item_and_two_clicks_take_it()
    {
        var taken = new List<string>();
        Select<string> towns = new Select<string>("Town").Items(Towns).OnAnswer(taken.Add);
        Try(() => towns, keys => keys.Click("Durham").Look(_ => Assert.Empty(taken)).Enter().Look(_ => Assert.Equal(["Durham"], taken))
            .Click("London", times: 2).Look(_ => Assert.Equal(["Durham", "London"], taken)).Press(ConsoleKey.Q, with: ConsoleModifiers.Control).Escape());
        Assert.Equal(["Durham", "London"], taken);
    }

    public static TheoryData<string> SideBySide => ["split", "split without lines", "split with air", "split with boxes", "split in cards", "columns", "columns with a line", "grid", "grid with lines", "details"];

    /// <summary>A row ends with its text, and a click behind it still means the row. But only as far as its component goes.</summary>
    [Theory]
    [MemberData(nameof(SideBySide))]
    public void A_click_beside_a_list_is_no_click_on_it(string way)
    {
        Select<string> towns = new Select<string>("Town").Items(Towns).ShowKeys(false);
        DataGrid<string> grid = new DataGrid<string>("Town", Towns).Column("Name", town => town).Details(_ => new Stack("one", "two"));
        Split Areas(SplitStyle style) => Split.Columns("towns", "text").Style(style).Area("towns", a => a.Size(20)).Show("towns", towns).Show("text", "only one row");
        UiComponent page = way switch
        {
            "split" => Areas(SplitStyles.Lines),
            "split without lines" => Areas(SplitStyles.None),
            "split with air" => Areas(SplitStyles.Air),
            "split with boxes" => Areas(SplitStyles.Boxes),
            "split in cards" => Areas(SplitStyles.Cards),
            "columns" => new Columns(new Pane(towns), "only one row"),
            "columns with a line" => new Columns(new Pane(towns), "only one row").Style(ColumnsStyles.Divided),
            "grid" => new Grid().Row(new Pane(towns), "only one row"),
            "grid with lines" => new Grid().Row(new Pane(towns), "only one row").Style(GridStyles.Divided),
            _ => grid,
        };
        int clicked = 0;
        Try(() => page, keys => Behind(keys.Click("Durham"), "London", 25, 35, 45).Look(_ => Assert.Equal("Durham", Now())), 60, 11);
        Try(() => page, keys => Behind(keys.Click("Durham"), "London", 0).Look(_ => Assert.Equal("London", Now())), 60, 11);
        // What is clicked as a whole takes every place in it.
        Try(() => new Pane(page).OnClick(() => clicked++), keys => Behind(keys, "London", 25, 35, 45).Look(_ => Assert.Equal(3, clicked)), 60, 13);

        string? Now() => way == "details" ? grid.CurrentItem : towns.SelectedItem;

        static UiKeys Behind(UiKeys keys, string town, params int[] columns)
        {
            foreach (int more in columns)
                keys.Point(1, window => keys.Find(window, town) is var (column, row) ? new MouseReport(MouseAction.Press, column + town.Length + more, row) : default);
            return keys;
        }

        static void Try(Func<UiComponent> draw, Action<UiKeys> keys, int width, int height) => UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(draw, own => own.On("F12", "leave", own.Close));
        }), all =>
        {
            keys(all);
            all.Press(ConsoleKey.F12);
        }, width, height);
    }

    /// <summary>Keys that come at their time by the clock of the screen. A look that finds none takes 16 milliseconds.</summary>
    private sealed class KeysByClock(MemoryScreen screen, params (double At, ConsoleKeyInfo Key)[] keys) : IKeySource
    {
        private int _next;

        public bool PeekKey()
        {
            if (_next == keys.Length || screen.Clock.GetElapsedTime(0).TotalSeconds >= keys[_next].At) return true;
            screen.Wait(0.016);
            return false;
        }

        public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
        {
            bool isThere = _next < keys.Length;
            key = isThere ? keys[_next++].Key : default;
            return isThere;
        }

        public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early) => throw new InvalidOperationException();
    }

    [Theory]
    [InlineData(1.2, 0, "Leeds")]
    [InlineData(1.6, 0, null)] // too slow
    [InlineData(1.2, 0.7, "Leeds")] // the program works after the first one, so it sees the second one later than it came
    [InlineData(2.2, 0.7, null)] // the work was done long before
    [InlineData(1.2, 3, null)] // nobody waits so long for the answer to a double click
    public void Two_clicks_belong_together_when_they_come_soon(double second, double work, string? expected)
    {
        var screen = new MemoryScreen(40, 8);
        string? answer = null;
        Select<string> towns = new Select<string>("Town").Items("London", "Leeds").OnMove(_ => screen.Wait(work)).OnAnswer(town => answer = town);
        ConsoleKeyInfo click = new MouseReport(MouseAction.Press, 4, 2).ToKey();
        screen.Run(() =>
        {
            using var window = new UiScreen(screen, new KeysByClock(screen, (1, click), (second, click)));
            window.Mouse();
            Assert.Throws<OperationCanceledException>(() => window.Run(() => towns)); // no more keys
        });
        Assert.Equal(expected, answer);
        Assert.Equal("Leeds", towns.SelectedItem);
    }

    [Fact]
    public void Two_clicks_on_two_items_are_not_one_double_click()
    {
        var taken = new List<string>();
        Select<string> towns = new Select<string>("Town").Items(Towns).OnAnswer(taken.Add);
        Try(() => towns, keys => keys.Click("Durham").Click("London").Click("Durham").Escape());
        Assert.Empty(taken);
    }

    [Fact]
    public void A_click_switches_a_check_mark()
    {
        MultiSelect<string> towns = new MultiSelect<string>("Towns").Items(Towns);
        Try(() => towns, keys => keys.Click("London").See("1 of 4").Click("Bolton").See("2 of 4").Click("London").See("1 of 4").Escape());
        Assert.Equal(["Bolton"], towns.SelectedItems);
    }

    [Fact]
    public void Every_look_of_a_list_takes_clicks()
    {
        foreach (SelectStyle style in SelectStyles.All)
        {
            foreach (int width in new[] { 24, 80 })
            {
                var taken = new List<string>();
                Select<string> towns = new Select<string>("Town").Items(Towns).Style(style).OnAnswer(taken.Add);
                Try(() => new Pane(towns), keys => keys.Click("Bolton", times: 2).Escape(), width, 16);
                Assert.Equal(["Bolton"], taken);
            }
        }
    }

    [Fact]
    public void A_click_hits_the_right_item_in_a_scrolled_list()
    {
        var taken = new List<int>();
        Select<int> numbers = new Select<int>("Number").Items(Enumerable.Range(100, 200)).OnAnswer(taken.Add);
        Try(() => numbers, keys => keys.Press(ConsoleKey.PageDown, times: 5).Wheel(4, 5, 2).Look(window =>
        {
            Assert.DoesNotContain("100", window.Text);
        }).Click(4, 5, times: 2).Look(window => Assert.Contains(taken[0].ToString(System.Globalization.CultureInfo.InvariantCulture), window.Text.Split('\n')[5])).Escape());
        Assert.Single(taken);
    }

    [Fact]
    public void A_click_opens_and_closes_a_branch()
    {
        var tree = new Tree("shop");
        tree.Add("src").Add("Cart.cs");
        tree.Add("docs").Add("Start.md");
        Try(() => new Pane(tree), keys => keys.See("Cart.cs").Click("src").Look(window => Assert.DoesNotContain("Cart.cs", window.Text)).See("Start.md")
            .Click("src").See("Cart.cs").Click("docs").Look(window => Assert.DoesNotContain("Start.md", window.Text)).Type("q"));
    }

    [Fact]
    public void Two_clicks_choose_a_branch_without_anything_below_it()
    {
        var chosen = new List<string>();
        Tree tree = new Tree("shop").OnChoose(node => chosen.Add(node.Title));
        tree.Add("src").Add("Cart.cs");
        Try(() => tree, keys => keys.Click("Cart.cs").Look(_ => Assert.Empty(chosen)).Click("Cart.cs").Look(_ => Assert.Equal(["Cart.cs"], chosen)).Type("q"));
    }

    [Fact]
    public void A_click_opens_and_closes_a_part_of_json()
    {
        JsonView json = JsonView.From("""{"shop":{"town":"Leeds","rooms":[1,2]},"open":true}""");
        Try(() => json, keys => keys.See("Leeds").Click("shop").Look(window => Assert.DoesNotContain("Leeds", window.Text)).See("open").Click("shop").See("Leeds").Type("q"));
    }

    [Fact]
    public void A_view_that_is_made_new_for_every_picture_takes_clicks()
    {
        Try(() => JsonView.From("""{"shop":{"town":"Leeds"},"open":true}"""), keys =>
            keys.Click("shop").Look(window => Assert.DoesNotContain("Leeds", window.Text)).Click("shop").See("Leeds").Type("q"));
    }

    [Fact]
    public void A_click_on_a_title_opens_and_closes_a_section()
    {
        foreach (SectionStyle style in SectionStyles.All)
        {
            Accordion sections = new Accordion().Add("Server", "It runs in Leeds").Add("Backup", "Every night").Style(style);
            Try(() => sections, keys => keys.Click("Backup").See("Every night").Click("Server").See("It runs in Leeds").Click("It runs").See("It runs in Leeds")
                .Click("Backup").Look(window => Assert.DoesNotContain("Every night", window.Text)).Type("q"));
        }
    }

    [Fact]
    public void A_click_on_yes_or_no_answers()
    {
        int tried = 0;
        foreach (ConfirmStyle style in ConfirmStyles.All)
        {
            var answers = new List<bool>();
            Confirm sure = new Confirm("Ready").Yes("Sure").No("Later").Style(style).OnAnswer(answers.Add);
            if (!sure.ToText().Contains("Later")) continue; // [s/L] has only letters to press
            Try(() => sure, keys => keys.Click("Later").Click("Sure").Click("Ready").Escape());
            Assert.Equal([false, true], answers);
            tried++;
        }

        Assert.True(tried >= 4, $"only {tried} looks have words");
    }

    [Fact]
    public void A_click_never_becomes_a_letter_in_a_question()
    {
        string? name = null;
        UI.Test(() =>
        {
            UI.FullScreen(screen =>
            {
                screen.Mouse();
                screen.Show(Tabs());
                name = UI.Ask("Name");
            });
        }, keys =>
        {
            keys.Type("An");
            for (int i = 0; i < 300; i++) keys.Click(i % 60, i % 12); // every number that a click can have
            keys.Type("n").Enter();
        }, 60, 12);
        Assert.Equal("Ann", name);
    }

    // ---------- the terminal ----------

    [Fact]
    public void The_terminal_reports_clicks_only_while_the_window_wants_them()
    {
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Show(Tabs());
        }));
        int on = memory.Codes.IndexOf(MouseReport.On, StringComparison.Ordinal), off = memory.Codes.IndexOf(MouseReport.Off, StringComparison.Ordinal);
        Assert.True(on >= 0 && off > on, memory.Codes.Replace("\e", "^"));
        Assert.True(off < memory.Codes.IndexOf("\e[?1049l", StringComparison.Ordinal));
    }

    [Fact]
    public void Clicks_change_no_character_of_the_picture()
    {
        string Written(bool mouse)
        {
            var memory = new MemoryScreen(60, 8);
            memory.Run(() => UI.FullScreen(screen =>
            {
                if (mouse) screen.Mouse();
                screen.Use(new ConsoleKeyInfo('x', ConsoleKey.X, false, false, false));
                screen.Show(new Pane(new Stack(Tabs(), UI.Markup("<link=https://example.com>a link</>"))));
            }));
            return memory.Codes;
        }

        string without = Written(mouse: false), with = Written(mouse: true);
        Assert.DoesNotContain("1000h", without);
        Assert.Contains("https://example.com", without);
        Assert.Equal(without, with.Replace(MouseReport.On, string.Empty).Replace(MouseReport.Off, string.Empty));
    }

    [Fact]
    public void A_window_in_a_window_leaves_the_clicks_as_they_were()
    {
        // Only the inner one wants clicks, only the outer one, or both.
        Assert.Equal("off on off", Nested(outer: false, inner: true));
        Assert.Equal("on on on", Nested(outer: true, inner: false));
        Assert.Equal("on on on", Nested(outer: true, inner: true));
        Assert.Equal("off off off", Nested(outer: false, inner: false));
    }

    /// <summary>What the terminal does before, in and after the inner window.</summary>
    private static string Nested(bool outer, bool inner)
    {
        var memory = new MemoryScreen(40, 6);
        var seen = new List<string>();
        void Look() => seen.Add(memory.Codes.LastIndexOf(MouseReport.On, StringComparison.Ordinal) > memory.Codes.LastIndexOf(MouseReport.Off, StringComparison.Ordinal) ? "on" : "off");
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Mouse(outer);
            screen.Show(() => "outer");
            Look();
            UI.FullScreen(two =>
            {
                two.Mouse(inner);
                two.Show(() => "inner");
                Look();
            });
            Look();
        }));
        Assert.True(memory.Codes.LastIndexOf(MouseReport.On, StringComparison.Ordinal) <= Math.Max(0, memory.Codes.LastIndexOf(MouseReport.Off, StringComparison.Ordinal)));
        return string.Join(' ', seen);
    }

    [Fact]
    public void The_keys_of_a_window_can_ask_for_clicks_and_take_them_back()
    {
        int count = 0;
        var memory = new MemoryScreen(40, 6);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Run(() => "with", keys =>
            {
                keys.Mouse();
                keys.Close();
            });
        }));
        Assert.DoesNotContain(MouseReport.On, memory.Codes); // closed before the first picture

        UI.Test(() => UI.FullScreen(() => UI.Line($"clicked {count}").OnClick(() => count++), keys => keys.Mouse().On("m", "mouse off", () => keys.Mouse(false))),
            keys => keys.Click("clicked").See("clicked 1").Type("m").Click("clicked").See("clicked 1").Type("q"), 40, 6);
        Assert.Equal(1, count);
    }

    [Fact]
    public void A_page_with_clicks_leaves_the_window_as_it_was()
    {
        int inner = 0, outer = 0;
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Run(() => UI.Line($"inner {inner}").OnClick(() => inner++), keys => keys.Mouse());
            screen.Run(() => UI.Line($"outer {outer}").OnClick(() => outer++), _ => { });
        }), keys => keys.Click("inner").See("inner 1").Type("q").See("outer 0").Click("outer").See("outer 0").Type("q"), 40, 6);
        Assert.Equal((1, 0), (inner, outer));
    }

    [Fact]
    public void A_program_that_reads_the_keys_itself_gets_clicks_as_keys()
    {
        int count = 0;
        var pressed = new List<string>();
        var list = new Select<string>("Town").Items("Leeds", "London", "Durham");
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            while (true)
            {
                screen.Show(() => new Stack(UI.Line($"clicked {count}").OnClick(() => count++), "text", list, new KeyHelp().Add("F5", "reload").Add("q", "quit")));
                ConsoleKeyInfo key = screen.ReadKey();
                if (key.Key == ConsoleKey.Q) return;
                if (!screen.Use(key)) pressed.Add(key.Key.ToString());
            }
        }), keys => keys.Click("clicked").See("clicked 1").Click("reload").Wheel(0, 1).Click("London").Look(_ => Assert.Equal("London", list.SelectedItem)).Click("quit"), 40, 9);
        Assert.Equal(1, count);
        Assert.Equal(["None", "F5"], pressed);
        Assert.Equal("London", list.SelectedItem);
    }
}
