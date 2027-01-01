using System.Text.RegularExpressions;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Lists, fields, texts and own parts that work in a window, and the keys of the program.</summary>
public sealed class FullScreenPartsTests
{
    private static readonly string Long = string.Join('\n', Enumerable.Range(1, 50).Select(i => $"row {i}"));

    private static string Row(Recording window, int row) => window.Text.Split('\n')[row];

    private static string Last(Recording window) => window.Text.Split('\n')[^1];

    private static void Test(Func<UiComponent> draw, Action<UiKeys> keys, Action<ScreenKeys>? names = null, int width = 60, int height = 12) =>
        UI.Test(() => { UI.FullScreen(draw, names ?? (_ => { })); }, keys, width, height);

    /// <summary>A part of a program: it counts.</summary>
    private sealed class Counter(string name) : UiPart, IKeyTaker
    {
        public int Count { get; private set; }

        public bool HasFocus { get; set; }

        public IEnumerable<(string Key, string Text)> Keys => [("+", "count " + name)];

        public bool TakeKey(ConsoleKeyInfo key)
        {
            if (key.KeyChar != '+') return false;
            Count++;
            return true;
        }

        protected override UiComponent Build() => $"{(HasFocus ? ">" : " ")}{name} {Count}";
    }

    // ------------------------------------------------------------------ Tab and the focus

    [Fact]
    public void Tab_goes_from_part_to_part_and_back()
    {
        Counter a = new("a"), b = new("b"), c = new("c");
        Test(() => new Stack(a, new Pane(b), c.Beside(new Rule())), keys => keys
            .See(">a 0").Type("+").See(">a 1").See(" b 0")
            .Tab().Type("++").See(">b 2").See(" a 1")
            .Tab().Type("+").See(">c 1")
            .Tab().See(">a 1") // around
            .Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift).See(">c 1")
            .Type("q"));
        Assert.Equal((1, 2, 1), (a.Count, b.Count, c.Count));
    }

    [Fact]
    public void Tab_goes_from_the_top_to_the_bottom_also_when_a_part_fills_the_height()
    {
        Counter below = new("below");
        Pager text = ((UiComponent)Long).Scroll();
        var list = new Select<string>("List").Items(["one", "two"]);
        Test(() => new Stack(list, text, below), keys => keys
            .Down().See("❯ two").Tab().Down().See("row 2 ").Look(w => Assert.DoesNotContain("row 1 ", w.Text))
            .Tab().See(">below").Type("q"));
    }

    [Fact]
    public async Task What_a_part_does_with_a_key_is_seen_without_another_Show()
    {
        var (name, list) = (new TextBox("Name"), new Select<string>("Town").Items("Leeds", "London"));
        using var person = new RemotePerson();
        Task session = person.Runs(() => UI.FullScreen(screen =>
        {
            screen.Show(new Stack(name, list));
            while (screen.ReadKey() is var key && key.Key != ConsoleKey.F2) screen.Use(key);
        }));
        person.Sees("❯ Leeds").Types("Ann").Sees("Name  Ann").Types("\t\x1b[B").Sees("❯ London").Types("\x1bOQ");
        await session.WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void The_program_can_move_the_focus()
    {
        Counter a = new("a"), b = new("b");
        UI.Test(() =>
        {
            UI.FullScreen(screen => screen.Run(() => new Stack(a, b), keys => keys.On("g", "go", () => screen.Focus(b)).On("h", "home", () => a.HasFocus = true)));
        }, keys => keys.See(">a").Type("g").See(">b").See(" a").Type("h").See(">a").See(" b").Type("q"));
    }

    [Fact]
    public void The_place_of_a_part_that_is_gone_goes_to_the_next_one()
    {
        Counter a = new("a"), b = new("b"), c = new("c");
        bool shows = true;
        Test(() => shows ? new Stack(a, b, c) : new Stack(a, c), keys => keys.Tab().See(">b").Type("x").See(">c").See(" a").Type("q"),
            names => names.On("x", "hide", () => shows = false));
        Assert.False(b.HasFocus);
    }

    [Fact]
    public void One_part_alone_leaves_Tab_to_the_program()
    {
        int tabs = 0;
        Test(() => new Counter("a"), keys => keys.Tab(2).Look(w => Assert.DoesNotContain("next part", w.Text)).Type("q"), names => names.On("Tab", "turn", () => tabs++));
        Assert.Equal(2, tabs);
    }

    [Fact]
    public void Everybody_sees_which_pane_has_the_keys()
    {
        Counter a = new("a"), b = new("b");
        UiStyle accent = UI.Theme.AccentStyle.Bold(false), line = UI.Theme.BorderStyle;
        Assert.NotEqual(accent, line);
        Test(() => new Pane(new Pane(a), new Pane(b)), keys => keys
            .Look(w => Assert.Equal((line, accent, line), Colors(w)))
            .Tab().Look(w => Assert.Equal((line, line, accent), Colors(w)))
            .Type("q"), height: 14);

        static (UiStyle Outer, UiStyle First, UiStyle Second) Colors(Recording w) => (Color(w, 0, 0), Color(w, 2, 1), Color(w, 2, 4));

        static UiStyle Color(Recording w, int column, int row)
        {
            var buffer = ScreenBuffer.Create(w.Width, w.Height);
            w.RenderComponent(buffer, 0, 0, w.Width, w.Height);
            Cell cell = buffer.ReadCell(column, row);
            Assert.Equal("╭", cell.Text);
            return cell.Style;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_split_marks_the_area_with_the_keys(bool boxes)
    {
        Counter a = new("a"), b = new("b");
        var split = Split.Columns("left", "right").Show("left", a).Show("right", b).Style(boxes ? SplitStyles.Boxes : SplitStyles.Lines);
        split["left"].Title("Left");
        split["right"].Title("Right");
        string first = string.Empty;
        Test(() => split, keys => keys.Look(w => first = w.ToAnsi()).Tab().Look(w =>
        {
            Assert.NotEqual(first, w.ToAnsi());
            Assert.Equal(1, w.Text.Split('\n').Count(row => row.Contains("Left") && row.Contains("Right")));
        }).Type("q"));
    }

    // ------------------------------------------------------------------ questions as parts

    [Fact]
    public void A_list_answers_again_and_again()
    {
        var chosen = new List<string>();
        var list = new Select<string>("Pages").Items(["one", "two", "three"]).OnAnswer(chosen.Add);
        Test(() => list, keys => keys.Enter().Down().Enter().See("❯ two").See("Pages").Type("thr").See("three").Look(w => Assert.DoesNotContain("one", w.Text))
            .Enter().Escape().See("one").Escape());
        Assert.Equal(["one", "two", "three"], chosen);
    }

    [Fact]
    public void A_list_scrolls_in_its_area()
    {
        var list = new Select<int>("Numbers").Items(Enumerable.Range(1, 100));
        Test(() => new Split("top", "list").Area("top", a => a.Size(1).Show("title")).Show("list", list), keys => keys
            .Down(40).See("❯ 41").See("title").Look(w => Assert.Equal(10, w.Height)).Press(ConsoleKey.End).See("❯ 100").Press(ConsoleKey.Escape), height: 10);
    }

    [Fact]
    public void A_list_and_a_text_use_all_of_their_area()
    {
        var list = new Select<int>("Numbers").Items(Enumerable.Range(1, 100));
        var text = new TextArea("Notes").Default(Long);
        // One row of 30 is for the keys, one for the name of the question.
        Test(() => Split.Columns("list", "text").Show("list", list).Show("text", text), keys => keys
            .Look(w => Assert.Equal((28, 28), (Regex.Count(w.Text, @"(?m)^(❯ |  )\d"), Regex.Count(w.Text, @"row \d"))))
            .Press(ConsoleKey.PageDown).See("❯ 29").Press(ConsoleKey.PageUp).See("❯ 1").Press(ConsoleKey.Escape), height: 30);

        // A question in the shell leaves the half of the window to what stands above it.
        UI.Test(() => list.Reset().Ask(), keys => keys.Look(w => Assert.DoesNotContain("  20", w.Text)).Enter(), height: 30);
    }

    [Fact]
    public void Letters_go_into_a_text_and_not_to_the_program()
    {
        int reloads = 0, saves = 0;
        var name = new TextBox("Name");
        Test(() => new Stack(new Counter("a"), name), keys => keys
            .Type("r").Tab().Type("rq?").See("Name  rq?").Look(w => Assert.Contains("F1 all keys", Last(w)))
            .Press(ConsoleKey.S, with: ConsoleModifiers.Control).See("Name  rq?")
            .Press(ConsoleKey.F1).See("Keys").Escape().Tab().Type("q"),
            names => names.On("r", "reload", () => reloads++).On("Ctrl+S", "save", () => saves++), width: 90);
        Assert.Equal((1, 1), (reloads, saves));
    }

    [Fact]
    public void A_wrong_answer_gets_its_message_and_stays()
    {
        var answers = new List<int>();
        var number = new NumberBox<int>("Port").Range(1, 100).OnAnswer(answers.Add);
        Test(() => number, keys => keys.Type("500").Enter().Look(w => Assert.True(w.Text.Split('\n').Length > 1)).Backspace().Enter().Escape());
        Assert.Equal([50], answers);
    }

    [Fact]
    public void Tab_goes_through_a_form_and_then_on()
    {
        var form = new Form("Person").Text("name", "Name").Text("town", "Town");
        var after = new Counter("after");
        Test(() => new Stack(form, after), keys => keys.Type("Ann").Tab().Type("Durham").Tab().See("▸      ▐ Submit ▌").Tab().See(">after").Tab().Type("!").Look(w =>
        {
            Assert.Contains("Ann!", w.Text);
            Assert.Contains("Durham", w.Text);
        }).Escape(), height: 16);
    }

    [Fact]
    public void A_table_is_a_part_too()
    {
        var chosen = new List<string>();
        var grid = new DataGrid<(string Name, int Size)>([("alpha", 1), ("beta", 2), ("gamma", 3)]).Column("Name", x => x.Name).Column("Size", x => x.Size).OnAnswer(x => chosen.Add(x.Name));
        var screen = new Split("grid", "count").Area("count", a => a.Size(1).Show(new Counter("a"))).Show("grid", grid);
        Test(() => screen, keys => keys
            .Down().Enter().Type("/gam").Look(w => Assert.DoesNotContain("alpha", w.Text)).Enter().Escape().See("alpha").Tab().Type("+").See(">a 1").Type("q"), width: 80, height: 14);
        Assert.Equal(["beta", "gamma"], chosen); // Enter takes the first match
    }

    /// <summary>In a window as everywhere else, the last line says what Enter does at this moment, and it says it once.</summary>
    [Theory]
    [InlineData(false, false, "", "")]
    [InlineData(false, true, "take", "take")]
    [InlineData(true, false, "details", "details")]
    [InlineData(true, true, "details", "details")] // nothing is chosen in a table that is only looked at
    [InlineData(true, false, "details", "done", false)]
    [InlineData(false, true, "take", "take", false)]
    public void The_last_line_says_what_Enter_does_in_a_table(bool looks, bool answers, string onRow, string inFilter, bool typing = true)
    {
        int taken = 0;
        DataGrid<(string Name, int Size)> grid = new DataGrid<(string Name, int Size)>([("alpha", 1), ("beta", 2)])
            .Column("Name", x => x.Name).Column("Size", x => x.Size).ViewOnly(looks).Filter(typing);
        if (answers) grid.OnAnswer(_ => taken++);
        Test(() => grid, keys => keys
            .Look(w => Assert.Equal(onRow, Enter(w)))
            .Up().Look(w => Assert.Equal("sort by Name", Enter(w))).Right().Look(w => Assert.Equal("sort by Size", Enter(w)))
            .Enter().Enter().Look(_ => Assert.Equal("beta", grid.VisibleItems[0].Name)).Down()
            .Type("/al").Look(w => Assert.Equal(inFilter, Enter(w))).Escape()
            .Look(w => Assert.Equal(onRow, Enter(w)))
            .Enter().Type("q"), width: 160);
        Assert.Equal(!looks && answers ? 1 : 0, taken);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_last_line_says_that_Enter_opens_a_branch(bool answers)
    {
        var list = new Select<string>("Towns").Group("Yorkshire", ["Leeds", "York"]).Group("Lancashire", ["Bolton", "Bury"]).Folded();
        if (answers) list.OnAnswer(_ => { });
        Test(() => list, keys => keys
            .Look(w => Assert.Equal("open", Enter(w))).Enter().See("York").Look(w => Assert.Equal("close", Enter(w)))
            .Down().Look(w => Assert.Equal(answers ? "choose" : "", Enter(w))).Type("q"), width: 120);
    }

    /// <summary>What does not fit into the last line is left out, but not what the most important key does.</summary>
    [Fact]
    public void A_narrow_window_still_says_what_Enter_does()
    {
        (string, UiComponent)[] parts =
        [
            ("take", new DataGrid<string>("Towns", ["Bury", "Leeds"]).Column("Name", x => x).OnAnswer(_ => { })),
            ("done", new MultiDataGrid<string>("Towns", ["Bury", "Leeds"]).Column("Name", x => x).OnAnswer(_ => { })),
            ("choose", new Select<string>("Towns").Items(["Bury", "Leeds"]).OnAnswer(_ => { })),
            ("done", new MultiSelect<string>("Towns").Items(["Bury", "Leeds"]).OnAnswer(_ => { })), // Space chooses
            ("done", new Arrange<string>("Towns").Items(["Bury", "Leeds"]).OnAnswer(_ => { })),
            ("done", new TextBox("Town").OnAnswer(_ => { })),
            ("done", new PasswordBox("Password").OnAnswer(_ => { })),
            ("done", new NumberBox("Port").OnAnswer(_ => { })),
            ("send", new TextArea("Message").EnterSends().OnAnswer(_ => { })),
        ];
        foreach ((string does, UiComponent part) in parts) Test(() => part, keys => keys.Look(w => Assert.Equal(does, Enter(w))).Escape(), width: 60);
    }

    [Fact]
    public void The_program_names_what_Enter_does()
    {
        var grid = new DataGrid<string>("Servers", ["api-1", "db-1"]).Column("Name", x => x).OnAnswer(_ => { }, "restart");
        Test(() => grid, keys => keys.Look(w => Assert.Equal("restart", Enter(w))).Up().Look(w => Assert.Equal("sort by Name", Enter(w))).Type("q"), width: 60);

        var list = new Select<string>("Towns").Group("Yorkshire", ["Leeds", "York"]).Folded().OnAnswer(_ => { }, "go there");
        Test(() => list, keys => keys.Look(w => Assert.Equal("open", Enter(w))).Enter().Down().Look(w => Assert.Equal("go there", Enter(w))).Type("q"), width: 120);

        var note = new TextArea("Note").OnAnswer(_ => { }, "keep it"); // here Enter is a new line
        Test(() => note, keys => keys.Look(w => Assert.Contains("Ctrl+D keep it", Last(w))).Escape(), width: 60);
    }

    /// <summary>A form does much with Enter before it sends its answers. Its button is named by the program.</summary>
    [Theory]
    [InlineData(null, "send")]
    [InlineData("Save", "save")]
    [InlineData("OK", "OK")]
    public void The_last_line_says_what_Enter_does_in_a_form(string? button, string does)
    {
        foreach (bool answers in new[] { false, true })
        {
            Form form = new Form("Shop").Page("Shop").Text("name", "Name").Text("town", "Town").Page("Server").Question("note", new TextArea("Note"));
            if (button is not null) form.Submit(button);
            if (answers) form.OnAnswer(_ => { });
            Test(() => form, keys => keys
                .Look(w => Assert.Equal("next field", Enter(w))).Enter().Look(w => Assert.Equal("next page", Enter(w))).Enter()
                .See("Note").Look(w => Assert.Equal("new line", Enter(w))).Tab().Look(w => Assert.Equal(answers ? does : "", Enter(w)))
                .Escape(), width: 100);
        }
    }

    /// <summary>What the last line says about Enter.</summary>
    private static string Enter(Recording window)
    {
        Assert.InRange(Regex.Count(Last(window), "Enter"), 0, 1);
        return Regex.Match(Last(window), "Enter (.+?)(  | …|$)").Groups[1].Value;
    }

    // ------------------------------------------------------------------ typing where letters are keys of the program

    [Theory]
    [InlineData("table")]
    [InlineData("list")]
    [InlineData("files")]
    public void Where_letters_are_keys_of_the_program_a_slash_begins_the_filter(string kind)
    {
        int saves = 0;
        string[] towns = ["Bury", "Leeds", "Bolton"];
        UiComponent part = kind switch
        {
            "table" => new DataGrid<string>("Towns", towns).Column("Name", x => x),
            "files" => new FilePicker("Towns").From([.. towns.Select(town => new FileItem(town))]),
            _ => new Select<string>("Towns").Items(towns),
        };
        Test(() => part, keys => keys
            .Look(w => Assert.Contains("/ to filter", Last(w))).Look(w => Assert.DoesNotContain("type to filter", w.Text))
            .Type("?").Look(w => Assert.Matches("/ +to filter", w.Text)).Look(w => Assert.DoesNotMatch("type +to filter", w.Text)).Escape()
            .Type("s").Look(_ => Assert.Equal(1, saves))
            .Type("/").See("Bury").Look(w => Assert.Contains("Esc show all", Last(w)))
            .Type("lee").Look(w => Assert.DoesNotContain("Bury", w.Text)).See("Leeds").See("lee")
            .Escape().See("Bury").Look(w => Assert.Contains("/ to filter", Last(w)))
            .Type("/").Backspace().Type("s").Look(_ => Assert.Equal(2, saves))
            .Type("q"), names => names.On("s", "save", () => saves++), 110);
        Assert.Equal(2, saves);
    }

    [Fact]
    public void Letters_of_a_file_name_are_not_keys_of_the_program_once_somebody_types()
    {
        int saves = 0;
        FilePicker files = new FilePicker("File").From(new FileItem("notes.txt"), new FileItem("quotes.txt"), new FileItem("tasks.txt")).OnAnswer(_ => { });
        Test(() => files, keys => keys
            .Look(w => Assert.Contains("↑↓ move   Enter choose   type to filter", Last(w)))
            .Type("t").Look(w => Assert.Contains("Esc show all", Last(w)))
            .Type("a").Press(ConsoleKey.S).Look(w => Assert.DoesNotContain("quotes", w.Text)).See("tasks.txt")
            .Escape().See("quotes.txt").Look(w => Assert.Contains("type to filter", Last(w)))
            .Type("q"), names => names.On("Ctrl+S", "save", () => saves++), 90);
        Assert.Equal(0, saves);
    }

    [Fact]
    public void The_name_of_a_color_can_have_letters_that_are_keys()
    {
        var color = new ColorPicker("Color");
        Test(() => color, keys => keys
            .Type("te").Look(w => Assert.Contains("Esc back", Last(w))).Type("a").Type("l").Look(_ => Assert.Equal(UiColor.Parse("teal"), color.Color))
            .Escape().Look(w => Assert.DoesNotContain("Esc back", Last(w))).Type("q"), names => names.On("F5", "reload", () => { }), 90, 20);
    }

    [Theory]
    [InlineData("Le", "Esc show all")]
    [InlineData("2", "Esc back")]
    public void Esc_takes_away_what_was_typed_and_then_closes_the_window(string typed, string name)
    {
        bool day = typed == "2";
        Form form = day ? new Form("Trip").Date("day", "Day", x => x.Default(new DateOnly(2027, 1, 4))) : new Form("Trip").Select("town", "Town", ["London", "Leeds", "York"]);
        string before = day ? "Mon, 4 Jan 2027" : "York";
        Test(() => form, keys => keys
            .See(before).Look(w => Assert.Contains("q close", Last(w)))
            .Type(typed).Look(w => Assert.DoesNotContain(before, w.Text)).Look(w => Assert.Contains(name, Last(w)))
            .Escape().See(before).Look(w => Assert.Contains("q close", Last(w)))
            .Escape(), width: 80, height: 20);
    }

    [Fact]
    public void A_dialog_with_a_form_keeps_its_letters_and_names_its_keys()
    {
        var answers = new List<string>();
        int added = 0;
        Form form = new Form().Text("name", "Name").Toggle("big", "Big");
        Dialog dialog = new Dialog("New town").Show(form).Button("Save").Button("Leave").OnAnswer(answers.Add, "save");
        Test(() => dialog, keys => keys
            .Look(w => Assert.Contains("Tab next   Enter next   Esc Leave", Last(w)))
            .Type("Quinn").See("Quinn").Look(_ => Assert.Equal(0, added))
            .Tab().Look(w => Assert.Contains("Space switch", Last(w))).Type("n").Look(_ => Assert.Equal(1, added))
            .Tab().Look(w => Assert.Contains("←→ move   Enter save   Esc Leave", Last(w))).Enter().Look(_ => Assert.Equal(["Save"], answers))
            .Escape().Look(_ => Assert.Equal(["Save", "Leave"], answers))
            .Type("q"), names => names.On("n", "new", () => added++), 90, 14);
        Assert.Equal("Quinn", form.Fields.OfType<TextBox>().Single().Text);
    }

    [Fact]
    public void Tab_goes_through_a_dialog_with_a_form_and_then_on()
    {
        var other = new Counter("other");
        Dialog dialog = new Dialog("New town").Show(new Form().Text("name", "Name").Text("land", "Country")).Button("Save").Button("Leave");
        Test(() => new Stack(other, dialog), keys => keys
            .Look(_ => Assert.True(other.HasFocus)).Tab().Type("York").See("Name      York")
            .Tab().Type("England").See("Country   England")
            .Tab().Look(w => Assert.Contains("←→ move", Last(w))).Look(w => Assert.Contains("Tab next part", Last(w)))
            .Tab().Look(_ => Assert.True(other.HasFocus))
            .Tab().Type("!").See("York!")
            .Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift).Look(_ => Assert.True(other.HasFocus)).Type("q"), width: 90, height: 16);
    }

    [Fact]
    public void Without_letters_of_the_program_typing_filters_at_once()
    {
        var list = new Select<string>("Paths").Items(["/usr", "bin"]);
        Test(() => list, keys => keys.Look(w => Assert.Contains("type to filter", Last(w))).Type("/u").See("/usr").Look(w => Assert.DoesNotContain("bin", w.Text)).Escape().Type("q"),
            names => names.On("F5", "reload", () => { }).On("+", "more", () => { }), 90);
    }

    [Fact]
    public void A_table_that_names_its_own_keys_knows_the_letters_of_the_program_too()
    {
        var grid = new DataGrid<string>("Towns", ["Bury", "Leeds"]).Column("Name", x => x);
        Test(() => grid, keys => keys.See("/ to filter").Look(w => Assert.DoesNotContain("type to filter", w.Text)).Type("q"), names => names.On("s", "save", () => { }).ShowKeys(false), 110);
    }

    [Fact]
    public void A_field_that_is_always_there_needs_no_slash()
    {
        var box = new SearchBox<string>("Search").Items(["a/b", "s"]);
        Test(() => box, keys => keys.Type("/").See("a/b").Look(w => Assert.DoesNotContain("  s", w.Text)).Type("s").Press(ConsoleKey.F12), names => names.On("s", "save", () => Assert.Fail("It was typed.")).On("F12", "leave", names.Close), 90);
    }

    private sealed class Server
    {
        public string Name { get; set; } = "web";

        public bool Fast { get; set; }
    }

    public static TheoryData<string> Kinds => [.. Questions.Keys];

    internal static UiComponent QuestionOf(string kind) => Questions[kind](static () => { });

    private static readonly Dictionary<string, Func<Action, UiComponent>> Questions = new()
    {
        ["text"] = done => new TextBox("Name").Suggest("Ann").OnAnswer(_ => done()),
        ["password"] = done => new PasswordBox("Word").OnAnswer(_ => done()),
        ["class"] = done => new Form<Server>("Server").OnAnswer(_ => done()),
        ["area"] = done => new TextArea("Note").OnAnswer(_ => done()),
        ["number"] = done => new NumberBox("Port").OnAnswer(_ => done()),
        ["yes or no"] = done => new Confirm("Go?").OnAnswer(_ => done()),
        ["toggle"] = done => new Toggle("Fast").OnAnswer(_ => done()),
        ["toggles"] = done => new Toggles("Parts").Add("a").Add("b").OnAnswer(_ => done()),
        ["one"] = done => new Select<string>("One").Items(["a", "b"]).OnAnswer(_ => done()),
        ["several"] = done => new MultiSelect<string>("Several").Items(["a", "b"]).OnAnswer(_ => done()),
        ["search"] = done => new SearchBox<string>("Search").Items(["a", "b"]).OnAnswer(_ => done()),
        ["order"] = done => new Arrange<string>("Order").Items(["a", "b"]).OnAnswer(_ => done()),
        ["slider"] = done => new Slider("Volume").OnAnswer(_ => done()),
        ["range"] = done => new RangeSlider("Range").OnAnswer(_ => done()),
        ["stars"] = done => new Rating("Stars").OnAnswer(_ => done()),
        ["day"] = done => new DatePicker("Day").Default(new DateOnly(2026, 5, 1)).OnAnswer(_ => done()),
        ["days"] = done => new DateSpanPicker("Days").OnAnswer(_ => done()),
        ["time"] = done => new TimePicker("Time").OnAnswer(_ => done()),
        ["day and time"] = done => new DateTimePicker("When").OnAnswer(_ => done()),
        ["color"] = done => new ColorPicker("Color").OnAnswer(_ => done()),
        ["file"] = done => new FilePicker("File").OnAnswer(_ => done()),
        ["rows"] = done => new MultiDataGrid<string>("Rows", ["a", "b"]).Column("Name", x => x).OnAnswer(_ => done()),
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_question_works_in_a_window_and_stays_there(string kind)
    {
        int answers = 0;
        UiComponent question = Questions[kind](() => answers++);
        var other = new Counter("other");
        foreach ((int width, int height) in new[] { (60, 20), (24, 8), (5, 3) })
        {
            answers = 0;
            Test(() => new Stack(other, question), keys =>
            {
                keys.Tab().Look(_ => Assert.True(((IKeyTaker)question).HasFocus)).Down().Right().Space().Type("1").Enter().Enter();
                foreach (ConsoleKey key in new[] { ConsoleKey.Home, ConsoleKey.End, ConsoleKey.PageDown, ConsoleKey.PageUp, ConsoleKey.LeftArrow, ConsoleKey.UpArrow, ConsoleKey.Backspace, ConsoleKey.Delete })
                    keys.Press(key);
                if (kind == "area") keys.Press(ConsoleKey.D, with: ConsoleModifiers.Control); // Enter is a new line there
                keys.Enter().Tab().Look(_ => Assert.True(other.HasFocus)).Type("+").Press(ConsoleKey.F12);
            }, names => names.On("F12", "leave", names.Close), width, height);
            Assert.True(answers > 0 || kind == "file", $"{kind} did not answer");
        }

        Assert.Equal(3, other.Count);
    }

    [Theory]
    [InlineData("range", "←→ change   Space other end")]
    [InlineData("slider", "←→ change")]
    [InlineData("toggle", "Space switch")]
    [InlineData("stars", "←→ choose")]
    [InlineData("day", "↑↓ week")]
    [InlineData("time", "↑↓ change")]
    [InlineData("color", "↑↓ choose")]
    [InlineData("yes or no", "←→ move")]
    public void The_last_line_says_which_key_changes_an_answer(string kind, string names)
    {
        UiComponent question = QuestionOf(kind);
        Test(() => question, keys => keys.Look(w => Assert.Contains(names + "   Enter choose", Last(w))).Type("q"), width: 90);
    }

    [Fact]
    public void A_form_says_which_key_changes_its_field()
    {
        Form form = new Form("Search").Question("price", new RangeSlider("Price").Range(0, 100)).Toggle("near", "Near");
        Test(() => form, keys => keys.Look(w => Assert.Contains("←→ change   Space other end", Last(w)))
            .Tab().Look(w => Assert.Contains("Space switch", Last(w))).Look(w => Assert.DoesNotContain("←→ change", Last(w))).Type("q"), width: 90);
    }

    [Fact]
    public void A_new_password_is_asked_twice_in_a_window_too()
    {
        var words = new List<string>();
        var other = new Counter("other");
        PasswordBox word = new PasswordBox("New word").Twice().OnAnswer(words.Add);
        Test(() => new Stack(word, other), keys => keys.Type("one").Enter().Type("two").Enter().Look(_ => Assert.Empty(words))
            .Type("one").Enter().Type("one").Enter().Press(ConsoleKey.F12), names => names.On("F12", "leave", names.Close));
        Assert.Equal(["one"], words);
    }

    [Fact]
    public void Tab_takes_the_suggestion_first_and_then_goes_on()
    {
        var name = new TextBox("Name").Suggest("Ann", "Anton");
        var other = new Counter("other");
        Test(() => new Stack(name, other), keys => keys.Type("A").Tab().See("Ann").Look(_ => Assert.False(other.HasFocus)).Tab().Look(_ => Assert.True(other.HasFocus)).Press(ConsoleKey.F12),
            names => names.On("F12", "leave", names.Close));
    }

    [Fact]
    public void A_long_text_names_the_key_that_ends_it()
    {
        var note = new TextArea("Note").OnAnswer(_ => { });
        Test(() => note, keys => keys.Look(w => Assert.Contains("Ctrl+D done", w.Text)).Look(w => Assert.DoesNotContain("Enter choose", w.Text)).Press(ConsoleKey.F12), names => names.On("F12", "leave", names.Close), 80, 12);
    }

    [Fact]
    public void A_form_says_when_enter_sends_it()
    {
        Form form = new Form("Person").Text("name", "Name").OnAnswer(_ => { });
        Test(() => form, keys => keys.See("Enter next").Type("Ann").Tab().See("Enter send").Press(ConsoleKey.F12), names => names.On("F12", "leave", names.Close), 90, 14);
    }

    [Fact]
    public void Without_a_window_that_works_a_question_is_only_a_picture()
    {
        var list = new Select<string>("Pages").Items(["one", "two"]);
        UI.Test(() =>
        {
            UI.FullScreen(screen =>
            {
                screen.Show(() => list);
                Assert.Equal(ConsoleKey.DownArrow, screen.ReadKey().Key);
            });
        }, keys => keys.See("❯ one").Down());
        Assert.False(list.IsFocused);
    }

    // ------------------------------------------------------------------ tabs and texts

    [Fact]
    public void Tabs_change_and_their_content_fills_the_window()
    {
        var tabs = new TabBar().Add("Log", ((UiComponent)Long).Scroll()).Add("Info", new Counter("info"));
        Test(() => tabs, keys => keys.See("row 1 ").See("row 9").Tab().Down(3).See("row 12").Look(w => Assert.DoesNotContain("row 1 ", w.Text))
            .Tab().Right().See("info 0").Tab().Type("+").See(">info 1").Type("q"));
    }

    [Fact]
    public void Every_component_scrolls_and_its_content_can_change()
    {
        int rows = 30;
        Pager text = new Live(() => new Stack(Enumerable.Range(1, rows).Select(i => $"line {i}"))).Scroll();
        Test(() => new Pane(text).Title("Text"), keys => keys
            .See("line 9").Look(w => Assert.DoesNotContain("line 10", w.Text)).Press(ConsoleKey.End).See("line 30").Type("m").See("line 25").Press(ConsoleKey.End).See("line 31")
            .Type("/line 7").See("line 7").Escape().Type("q"), names => names.On("m", "more", () => rows++));
    }

    /// <summary>A part whose content changes.</summary>
    private sealed class Live(Func<UiComponent> content) : UiPart
    {
        protected override UiComponent Build() => content();
    }

    // ------------------------------------------------------------------ the keys of the program

    [Fact]
    public void A_key_is_said_once_and_stands_everywhere()
    {
        int reloads = 0;
        bool changed = false;
        Test(() => $"page {reloads}", keys => keys
            .Look(w => Assert.Matches("^ r F5 reload +[?] all keys   q close$", Last(w)))
            .Type("r").See("page 1").Press(ConsoleKey.F5).See("page 2")
            .Look(w => Assert.Contains("Ctrl+S save", Last(w)))
            .Type("?").See("Ctrl+P").See("find a command").Escape().Look(w => Assert.DoesNotContain("find a command", w.Text))
            .Press(ConsoleKey.P, with: ConsoleModifiers.Control).See("Reload").Type("rel").Enter().See("page 3")
            .Type("q"),
            names => names.On("r F5", "reload", () => (reloads, changed) = (reloads + 1, true)).On("Ctrl+S", "save", () => { }, when: () => changed));
    }

    [Fact]
    public void The_program_can_use_the_keys_that_every_window_has()
    {
        int asked = 0;
        Test(() => "page", keys => keys.Look(w => Assert.Matches("^ q ask +[?] all keys   Esc close$", Last(w))).Type("q").Escape(), names => names.On("q", "ask", () => asked++));
        Assert.Equal(1, asked);
        Test(() => "page", keys => keys.Type("x"), names => names.On("x", "leave", names.Close));
    }

    [Theory]
    [InlineData(60, 12)]
    [InlineData(30, 5)]
    [InlineData(12, 3)]
    [InlineData(6, 2)]
    [InlineData(1, 1)]
    public void It_fits_into_every_window(int width, int height)
    {
        Counter a = new("a"), b = new("b");
        Test(() => new Stack(new Pane(a), new Pane(b), ((UiComponent)Long).Scroll()), keys => keys.Look(w =>
        {
            Assert.InRange(w.Text.Split('\n').Length, 1, height);
            Assert.All(w.Text.Split('\n'), row => Assert.InRange(row.Length, 0, width));
            if (width >= 30 && height >= 3) Assert.Contains("close", Last(w));
        }).Tab().Type("?").Escape().Type("q"), names => names.On("r", "reload", () => { }).On("s", "save", () => { }), width, height);
    }

    [Fact]
    public void Wrong_names_are_an_error()
    {
        Assert.Contains("The key \"Hyper+S\" is not known", Assert.Throws<ArgumentException>(() => UI.Record(() => { UI.FullScreen(() => "x", keys => keys.On("Hyper+S", "save", () => { })); })).Message);
        Assert.Throws<ArgumentException>(() => UI.Record(() => { UI.FullScreen(() => "x", keys => keys.On(" ", "save", () => { })); }));
    }

    [Fact]
    public void Every_look_of_the_line_shows_the_keys()
    {
        foreach (KeyHelpStyle style in KeyHelpStyles.All)
            Test(() => "page", keys => keys.Look(w => Assert.Matches("reload.*close", Last(w))).Type("q"), names => names.On("r", "reload", () => { }).Style(style));
        Test(() => "page", keys => keys.Look(w => Assert.Equal("page", w.Text)).Type("r").Type("q"), names => names.On("r", "reload", () => { }).ShowKeys(false));
    }

    [Fact]
    public void Work_that_waits_shows_a_sign_and_its_errors_come_out()
    {
        var gate = new TaskCompletionSource();
        int done = 0;
        Test(() => $"done {done}", keys => keys.Type("r").Look(w => Assert.Matches("r [⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏] reload", Last(w))).Type("r").Look(_ => gate.SetResult()).Type("x").See("done 1").Type("q"),
            names => names.On("r", "reload", async () =>
            {
                await gate.Task;
                done++;
            }).On("x", "nothing", () => SpinWait.SpinUntil(() => done == 1, 5000)));
        Assert.Equal(1, done); // the second r did not start it again

        bool failed = false;
        Assert.Throws<FormatException>(() => Test(() => "page", keys => keys.Type("rx"), names => names.On("r", "reload", async () =>
        {
            await Task.Yield();
            failed = true;
            throw new FormatException();
        }).On("x", "wait", () => SpinWait.SpinUntil(() => failed && !SpinWait.SpinUntil(() => false, 50), 5000))));
    }

    [Fact]
    public void In_a_pipe_it_is_the_picture_alone()
    {
        Assert.Equal("page\n", UI.Capture(() => { UI.FullScreen(() => "page", keys => keys.On("r", "reload", () => { })); }));
    }
}
