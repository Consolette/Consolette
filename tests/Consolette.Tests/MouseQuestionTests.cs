namespace Consolette.Tests;

/// <summary>Clicks on tables, on the names of keys, and on questions, dialogs and forms that lie on a window.</summary>
public sealed class MouseQuestionTests
{
    private sealed record Server(string Name, string Town, int Users);

    private static readonly Server[] Servers = [new("web", "London", 30), new("mail", "Leeds", 7), new("files", "Durham", 120)];

    private static void Try(Func<UiComponent> draw, Action<UiKeys> keys, int width = 60, int height = 14, Action<ScreenKeys>? own = null) =>
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(draw, own);
        }), keys, width, height);

    /// <summary>A window where F2 asks something.</summary>
    private static void Asked(Action ask, Action<UiKeys> keys, int width = 70, int height = 20) =>
        Try(() => new Pane("the page below"), all => keys(all.Press(ConsoleKey.F2)), width, height, own => own.On("F2", "ask", ask));

    private static DataGrid<Server> Grid(List<string> taken) =>
        new DataGrid<Server>("Servers", Servers).Column("Name", s => s.Name).Column("Town", s => s.Town).Column("Users", s => s.Users).OnAnswer(s => taken.Add(s.Name));

    // ---------- tables ----------

    [Fact]
    public void A_click_goes_to_a_row_of_a_table_and_two_clicks_take_it()
    {
        var taken = new List<string>();
        DataGrid<Server> grid = Grid(taken);
        Try(() => grid, keys => keys.Click("Durham").Look(_ => Assert.Empty(taken)).Enter().Look(_ => Assert.Equal(["files"], taken)).Click("Leeds", times: 2).Escape());
        Assert.Equal(["files", "mail"], taken);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(80)]
    [InlineData(200)]
    public void A_click_on_the_name_of_a_column_sorts_in_every_look(int width)
    {
        foreach (TableStyle style in TableStyles.All)
        {
            DataGrid<Server> grid = Grid([]).Style(style);
            Try(() => new Pane(grid), keys => keys.Look(window => Before(window, "web", "mail"))
                .Click("To").Look(window => Before(window, "files", "mail")).Click("To").Look(window => Before(window, "web", "files"))
                .Click("To").Look(window => Before(window, "web", "mail")).Escape(), width, 18);
        }

        static void Before(Recording window, string first, string second) =>
            Assert.True(window.Text.IndexOf(first, StringComparison.Ordinal) < window.Text.IndexOf(second, StringComparison.Ordinal), $"{first} stands before {second}:\n{window.Text}");
    }

    [Fact]
    public void A_click_switches_the_check_mark_of_a_row()
    {
        MultiDataGrid<Server> grid = new MultiDataGrid<Server>("Servers", Servers).Column("Name", s => s.Name).Column("Town", s => s.Town);
        Try(() => grid, keys => keys.Click("Leeds").See("1 chosen").Click("London").See("2 chosen").Click("Leeds").See("1 chosen").Escape());
        Assert.Equal(["web"], grid.SelectedItems.Select(server => server.Name));
    }

    [Fact]
    public void A_click_hits_the_right_row_of_a_long_table()
    {
        var taken = new List<int>();
        DataGrid<int> grid = new DataGrid<int>("Numbers", [.. Enumerable.Range(1000, 500)]).Column("Number", n => $"no {n}").OnAnswer(taken.Add);
        Try(() => grid, keys => keys.Press(ConsoleKey.PageDown, times: 7).Click(6, 7, times: 2).Look(window => Assert.Contains($"no {taken[0]}", window.Text.Split('\n')[7])).Escape(), height: 20);
        Assert.True(taken[0] > 1010);
    }

    // ---------- the names of keys ----------

    [Fact]
    public void A_click_on_the_name_of_a_key_presses_it()
    {
        int loaded = 0;
        Try(() => $"loaded {loaded}", keys => keys.See("loaded 0").Click("reload").See("loaded 1").Click("F5").See("loaded 2").Click("close"), own: own => own.On("F5", "reload", () => loaded++));
        Assert.Equal(2, loaded);
    }

    [Fact]
    public void A_click_beside_the_names_of_the_keys_presses_nothing()
    {
        int loaded = 0;
        Try(() => "page", keys => keys.Click(35, 13).Click(59, 13).Type("q"), own: own => own.On("F5", "reload", () => loaded++));
        Assert.Equal(0, loaded);
    }

    [Theory]
    [InlineData("F5", ConsoleKey.F5, '\0', ConsoleModifiers.None)]
    [InlineData("Ctrl+P", ConsoleKey.P, '\u0010', ConsoleModifiers.Control)]
    [InlineData("q", ConsoleKey.Q, 'q', ConsoleModifiers.None)]
    [InlineData("G", ConsoleKey.G, 'G', ConsoleModifiers.Shift)]
    [InlineData("Enter", ConsoleKey.Enter, '\r', ConsoleModifiers.None)]
    [InlineData("Esc", ConsoleKey.Escape, '\e', ConsoleModifiers.None)]
    [InlineData("Space", ConsoleKey.Spacebar, ' ', ConsoleModifiers.None)]
    [InlineData("Shift+Tab", ConsoleKey.Tab, '\t', ConsoleModifiers.Shift)]
    [InlineData("F5 r", ConsoleKey.F5, '\0', ConsoleModifiers.None)]
    [InlineData("↑", ConsoleKey.UpArrow, '\0', ConsoleModifiers.None)]
    [InlineData("Alt+.", ConsoleKey.OemPeriod, '.', ConsoleModifiers.Alt)]
    [InlineData("?", ConsoleKey.None, '?', ConsoleModifiers.None)]
    public void The_name_of_a_key_is_the_key(string name, ConsoleKey key, char typed, ConsoleModifiers modifiers)
    {
        ConsoleKeyInfo pressed = KeyText.ToPress(name)!.Value;
        Assert.Equal((key, typed, modifiers), (pressed.Key, pressed.KeyChar, pressed.Modifiers));
        Assert.True(KeyText.Matches(name, pressed));
    }

    [Theory]
    [InlineData("type")]
    [InlineData("↑↓")]
    [InlineData("0-9")]
    [InlineData("y/n")]
    [InlineData("arrows")]
    [InlineData("")]
    public void What_is_not_one_key_cannot_be_pressed(string name) => Assert.Null(KeyText.ToPress(name));

    // ---------- questions that lie on a window ----------

    [Fact]
    public void A_click_presses_a_button_of_a_dialog_in_every_look()
    {
        foreach (DialogStyle style in DialogStyles.All)
        {
            foreach (int width in new[] { 24, 70 })
            {
                var answers = new List<string>();
                Asked(() => answers.Add(new Dialog("Is it old?").Button("Delete").Button("Keep").Style(style).Ask()),
                    keys => keys.Click("Keep").Press(ConsoleKey.F2).Click("Delete").Look(_ => Assert.Equal(["Keep", "Delete"], answers)).Type("q"), width);
            }
        }
    }

    [Fact]
    public void A_click_answers_a_question_with_yes_or_no()
    {
        var answers = new List<bool>();
        Asked(() => answers.Add(new Confirm("Go on?").Yes("Sure").No("Later").Style(ConfirmStyles.Buttons).Ask()),
            keys => keys.Click("Later").Press(ConsoleKey.F2).Click("Sure").Look(_ => Assert.Equal([false, true], answers)).Type("q"));
    }

    [Fact]
    public void Two_clicks_answer_a_list_on_a_window()
    {
        var answers = new List<string>();
        Asked(() => answers.Add(new Select<string>("Town").Items("Leeds", "London", "Durham").Ask()),
            keys => keys.Click("London").Look(_ => Assert.Empty(answers)).Click("Durham", times: 2).Look(_ => Assert.Equal(["Durham"], answers)).Type("q"));
    }

    [Fact]
    public void One_click_runs_a_command()
    {
        var done = new List<string>();
        Asked(() => new Palette("Commands").Add("Open", () => done.Add("open")).Add("Send", () => done.Add("send")).Run(),
            keys => keys.Click("Send").Look(_ => Assert.Equal(["send"], done)).Type("q"));
    }

    [Fact]
    public void A_click_beside_a_question_does_nothing()
    {
        var answers = new List<string>();
        Asked(() => answers.Add(new Dialog("Delete the file?").Button("Delete").Button("Keep").Ask()),
            keys => keys.Click(0, 0).Click("the page below").See("Delete the file?").Click("Keep").Look(_ => Assert.Equal(["Keep"], answers)).Type("q"));
    }

    [Fact]
    public void A_click_on_a_key_of_the_window_does_not_reach_the_question_on_it()
    {
        string answer = string.Empty;
        Asked(() => answer = new TextBox("Name").Ask(), keys => keys.Type("Ann").Click("the page below").Type("a").Enter().Look(_ => Assert.Equal("Anna", answer)).Type("q"));
    }

    // ---------- forms ----------

    [Fact]
    public void A_click_goes_to_a_field_of_a_form_and_works_in_it()
    {
        FormAnswers? answers = null;
        Asked(() => answers = new Form("New server").Text("name", "Name").Confirm("mail", "Send mail", x => x.Yes("Sure").No("Never").Style(ConfirmStyles.Buttons)).Text("town", "Town").Ask(),
            keys => keys.Click("Town").Type("Leeds").Click("Name").Type("web").Click("Sure").Click("Submit").Type("q"));
        Assert.Equal(("web", true, "Leeds"), (answers!.Text("name"), answers.Yes("mail"), answers.Text("town")));
    }

    [Fact]
    public void A_click_works_in_a_form_that_is_a_part_of_the_window()
    {
        var names = new List<string>();
        Form form = new Form("Person").Text("name", "Name").Text("town", "Town").OnAnswer(answers => names.Add(answers.Text("name") + " " + answers.Text("town")));
        Try(() => new Pane(form), keys => keys.Click("Town").Type("York").Click("Name").Type("Evan").Click("Submit").Look(_ => Assert.Equal(["Evan York"], names)).Escape());
    }

    [Fact]
    public void A_click_works_in_a_form_in_a_dialog()
    {
        var form = new Form().Text("name", "Name").Text("town", "Town");
        string pressed = string.Empty;
        Asked(() => pressed = new Dialog("New person").Show(form).Button("Save").Cancel("Leave").Ask(),
            keys => keys.Click("Town").Type("Bolton").Click("Name").Type("Marty").Click("Save").Look(_ => Assert.Equal("Save", pressed)).Type("q"));
    }

    [Fact]
    public void A_field_with_a_problem_holds_the_button_also_after_a_click()
    {
        FormAnswers? answers = null;
        Asked(() => answers = new Form("New").Text("name", "Name", x => x.Required()).Ask(), keys => keys.Click("Submit").Look(_ => Assert.Null(answers)).Type("Ann").Click("Submit").Type("q"));
        Assert.Equal("Ann", answers!.Text("name"));
    }

    [Fact]
    public void A_click_switches_a_switch()
    {
        Toggle dark = new Toggle("Dark mode").Words("dark", "light");
        Try(() => dark, keys => keys.Click("light").See("dark").Look(_ => Assert.True(dark.IsOn)).Click("dark").Look(_ => Assert.False(dark.IsOn)).Escape());
    }

    // ---------- components with work of the program ----------

    [Fact]
    public void A_click_on_a_component_does_its_work()
    {
        int count = 0;
        Try(() => new Stack(new Pane($"clicked {count}").OnClick(() => count++), "below"),
            keys => keys.Click("clicked").See("clicked 1").Click("╭", times: 2).See("clicked 3").Click("below").Click(59, 1).See("clicked 3").Type("q"), width: 40);
    }

    [Fact]
    public void The_background_of_a_component_takes_the_click_too()
    {
        int count = 0;
        Try(() => new Stack($"clicked {count}", UI.Line("Save").Center().Fill(UiColor.Blue).OnClick(() => count++), UI.Line("Open").Center().OnClick(() => count += 10)),
            keys => keys.Click(0, 1).See("clicked 1").Click(59, 1).See("clicked 2").Click(0, 2).See("clicked 2").Click("Open").See("clicked 12").Type("q"));
    }

    [Fact]
    public void Work_after_a_click_can_ask_and_can_be_left()
    {
        var answers = new List<string>();
        Try(() => UI.Line("Move").OnClick(() => answers.Add(new Select<string>("To").Items("Leeds", "London").Ask())),
            keys => keys.Click("Move").Click("London", times: 2).Look(_ => Assert.Equal(["London"], answers)).Click("Move").Escape().Look(_ => Assert.Single(answers))
                .Click("Move").Click("Leeds", times: 2).Look(_ => Assert.Equal(["London", "Leeds"], answers)).Type("q"));
    }

    [Fact]
    public void Work_that_waits_runs_once_in_its_place()
    {
        int started = 0;
        var gate = new TaskCompletionSource();
        string state = "ready";
        Try(() => new Stack(state, UI.Line("Load").OnClick(async () =>
        {
            started++;
            state = "loading";
            await gate.Task;
            state = "loaded";
        })), keys => keys.Click("Load", times: 2).See("loading").Look(_ => Assert.Equal(1, started)).Look(_ => gate.SetResult()).Click("Load").See("loaded").Type("q"));
        Assert.Equal(1, started);
    }

    [Fact]
    public void An_error_in_work_after_a_click_reaches_the_program()
    {
        Assert.Throws<InvalidDataException>(() => Try(() => UI.Line("Load").OnClick(() => throw new InvalidDataException("no")), keys => keys.Click("Load").Type("q")));
        Assert.Throws<InvalidDataException>(() => Try(() => UI.Line("Load").OnClick(async () =>
        {
            await Task.Yield();
            throw new InvalidDataException("no");
        }), keys => keys.Click("Load").Type("q")));
    }

    [Fact]
    public void A_list_in_a_component_with_work_keeps_its_own_clicks()
    {
        int count = 0;
        var list = new Select<string>("Town").Items("Leeds", "London");
        Try(() => new Pane(list).OnClick(() => count++), keys => keys.Click("London").Look(_ => Assert.Equal("London", list.SelectedItem)).Click("╭").Look(_ => Assert.Equal(1, count)).Escape());
    }

    [Fact]
    public void Without_a_mouse_a_component_with_work_looks_the_same()
    {
        Shown.Is("""
            ╭──────╮
            │ Save │
            ╰──────╯
            """, new Pane("Save").OnClick(() => { }));
    }

    // ---------- the rest of the parts ----------

    [Fact]
    public void A_click_is_a_key_for_a_question_that_waits_for_one()
    {
        bool went = false;
        Asked(() =>
        {
            UI.WaitForKey("Press a key");
            went = true;
        }, keys => keys.See("Press a key").Click("Press a key").Look(_ => Assert.True(went)).Type("q"));
    }

    [Fact]
    public void A_click_opens_the_values_of_an_object()
    {
        var view = new ObjectView(new { Name = "web", Place = new { Town = "Leeds" } });
        Try(() => view, keys => keys.Click("Place").Look(window => Assert.DoesNotContain("Leeds", window.Text)).Click("Place").See("Leeds").Escape());
    }
}
