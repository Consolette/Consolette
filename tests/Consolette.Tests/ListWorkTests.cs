using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Xunit;

namespace Consolette.Tests;

/// <summary>Lists that do more than give an answer: keys of the program, items that come and go, new items, branches that open.</summary>
public sealed class ListWorkTests
{
    private sealed record Server(string Name, string Region, string About = "");

    private enum Size
    {
        ExtraSmall,

        [Display(Name = "Middle one")]
        Middle,

        [Description("As big as it gets")]
        Big,
    }

    private static readonly Server[] Servers = [new("api-1", "Oxford"), new("api-2", "Leeds"), new("db-1", "Oxford"), new("worker-1", "Durham")];

    private static readonly string[] Cities = ["New Delhi", "New York", "Newark", "Oxford"];

    private static Select<Server> List() => new Select<Server>("Server").Items(Servers, s => s.Name);

    private static ConsoleModifiers Control => ConsoleModifiers.Control;

    // ------------------------------------------------------------------ a blank in the filter

    [Fact]
    public void A_blank_belongs_to_the_filter_while_an_item_goes_on_with_it()
    {
        MultiSelect<string> list = new MultiSelect<string>("City").Items(Cities).Type("new york");
        Assert.Equal("new york", list.FilterText);
        Shown.Is("""
            ? City  new york
            ❯ □ New York
              0 of 4 chosen   Tab choose   Enter done   ↑↓ move   Esc cancel
            """, list, 70);
        Assert.Equal(["New York"], list.Press(ConsoleKey.Tab).Press(ConsoleKey.Enter).Answer!);
    }

    [Fact]
    public void A_blank_after_a_whole_name_chooses()
    {
        Assert.Equal(["Oxford"], new MultiSelect<string>().Items(Cities).Type("oxf ").SelectedItems);
        Assert.Equal(["New York"], new MultiSelect<string>().Items(Cities).Type("york ").SelectedItems);
        Assert.Equal(["New York"], new MultiSelect<string>().Items(Cities).Type("new y ").SelectedItems);
        Assert.Equal(["New Delhi"], new MultiSelect<string>().Items(Cities).Type(" ").SelectedItems);
        Assert.True(new Toggles().Add("Dark mode").Add("Sounds").Type("dark mode").Press(ConsoleKey.Tab).IsOn("Dark mode"));
    }

    [Fact]
    public void In_a_form_the_key_tab_goes_to_the_next_field()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("Trip").Question("Cities", new MultiSelect<string>("Cities").Items(Cities)).Question("Days", new TextBox("Days")).Ask(),
            keys => keys.Type("york ").Tab().Type("3").Enter().Enter());
        Assert.Equal(["New York"], answers!.Items<string>("Cities"));
        Assert.Equal("3", answers.Text("Days"));
    }

    // ------------------------------------------------------------------ closed items

    [Fact]
    public void An_item_that_is_chosen_and_closed_is_always_chosen()
    {
        MultiSelect<string> list = new MultiSelect<string>("Parts").Items("core", "docs", "tests").Preselect("core").Disable(part => part == "core" ? "always" : null);
        Shown.Is("""
            ? Parts
              ■ core   (always)
            ❯ □ docs
              □ tests
              1 of 3 chosen   Space choose   Enter done   ↑↓ move   Esc cancel
            """, list, 70);
        Assert.Equal(["core", "docs", "tests"], list.Press(ConsoleKey.A, Control).SelectedItems);
        Assert.Equal(["core"], list.Press(ConsoleKey.A, Control).SelectedItems); // nobody can switch it off
        Assert.Equal(["core", "docs"], new MultiSelect<string>().Items("core", "docs", "tests").Preselect("core").Disable(part => part == "core" ? "always" : null).Max(2)
            .Press(ConsoleKey.Spacebar).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar).SelectedItems);

        PipeTests.With("docs\ncore, tests\n", () =>
        {
            Assert.Equal(["core", "docs"], Again().Ask());
            Assert.Equal(["core", "tests"], Again().Ask());
        });

        static MultiSelect<string> Again() => new MultiSelect<string>("Parts").Items("core", "docs", "tests").Preselect("core").Disable(part => part == "core" ? "always" : null);
    }

    // ------------------------------------------------------------------ enums

    [Fact]
    public void An_enum_has_words_everywhere_and_all_values_by_itself()
    {
        Shown.Is("""
            ? Size
            ❯ Extra small
              Middle one
              As big as it gets
              ↑↓ move   Enter choose   Esc cancel   type to filter
            """, new Select<Size>("Size"), 80);
        Assert.Contains("Extra small", Table.From([new { Size = Size.ExtraSmall }]).ToText());
        Assert.Contains("Middle one", new KeyValueList().Add("Size", Size.Middle).ToText());
        Assert.Contains("As big as it gets", new DataGrid<Size>([Size.Big]).ToText());
        Assert.Equal(7, new MultiSelect<DayOfWeek>().FilteredItems.Count);
        Assert.Equal([DayOfWeek.Friday], new Select<DayOfWeek>().Items(DayOfWeek.Friday).FilteredItems);
        PipeTests.With("as big as it gets\n", () => Assert.Equal(Size.Big, UI.Select<Size>("Size")));
    }

    /// <summary>What a small native program leaves out with the setting Consolette.Reflection in its project file.</summary>
    [Fact]
    public void Without_reflection_an_enum_has_the_words_of_its_name_and_tables_stay()
    {
        try
        {
            AppContext.SetSwitch("Consolette.Reflection", false);
            string table = new Table("Name", "Value").Row("one", Other.MiddleOne).Row("two", new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 })
                .Row("three", new[] { 1, 2 }).Row("four", new Pairs()).ToText();
            Assert.Contains("Middle one", table);
            Assert.DoesNotContain("Given name", table);
            Assert.Contains("a: 1, b: 2", table);
            Assert.Contains("1, 2", table);
            Assert.Contains("[c, 3]", table);
            Assert.Contains("api-1", Table.From(Servers).ToText());
        }
        finally
        {
            AppContext.SetSwitch("Consolette.Reflection", true);
        }

        Assert.Contains("c: 3", new Table("Value").Row(new Pairs()).ToText());
        Assert.Contains("Given name", new Table("Value").Row(Other.Second).ToText());
    }

    private enum Other
    {
        [Display(Name = "Given name")]
        MiddleOne,

        [Display(Name = "Given name")]
        Second,
    }

    /// <summary>A dictionary of a program that has only the generic interface.</summary>
    private sealed class Pairs : IEnumerable<KeyValuePair<string, int>>
    {
        public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => new List<KeyValuePair<string, int>> { new("c", 3) }.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void Short_forms_start_on_an_item()
    {
        UI.Test(() =>
        {
            Assert.Equal("Newark", UI.Select("City", Cities, "Newark"));
            Assert.Equal(Servers[2], UI.Select("Server", Servers, Servers[2], s => s.Name));
            Assert.Equal(DayOfWeek.Friday, UI.Select("Day", DayOfWeek.Friday));
            Assert.Equal([DayOfWeek.Monday], UI.SelectMany<DayOfWeek>("Days"));
            Assert.Equal("New Delhi", UI.Select("City", Cities, null));
        }, keys => keys.Enter().Enter().Enter().Down().Space().Enter().Enter());
        PipeTests.With("\n", () => Assert.Equal("Newark", UI.Select("City", Cities, "Newark")));
    }

    // ------------------------------------------------------------------ keys of the program

    [Fact]
    public void An_own_key_can_ask_and_change_the_list()
    {
        string? branch = null;
        Recording shown = UI.Test(() => branch = new Select<string>("Branch").Items("main", "fix/login", "old")
                .On("Ctrl+D", "delete", (list, item) =>
                {
                    if (UI.Confirm($"Delete {item}?")) list.Remove(item);
                }).Ask(),
            keys => keys.See("Ctrl+D delete").Down().Press(ConsoleKey.D, with: Control).See("Delete fix/login?").Type("n").See("❯ fix/login")
                .Press(ConsoleKey.D, with: Control).Type("y").See("❯ old").Enter());
        Assert.Equal("old", branch);
        Assert.EndsWith("✓ Branch  old", shown.Text);
    }

    [Fact]
    public void An_own_key_works_over_a_full_screen()
    {
        string? branch = null;
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Show(() => "My dashboard");
            branch = new Select<string>("Branch").Items("main", "old").On("Ctrl+D", "delete", (list, item) =>
            {
                if (UI.Confirm($"Delete {item}?")) list.Remove(item);
            }).Ask();
        }), keys => keys.See("❯ main").Press(ConsoleKey.D, with: Control).See("Delete main?").See("My dashboard").Type("y").See("❯ old").Enter());
        Assert.Equal("old", branch);
    }

    [Fact]
    public void An_error_in_the_code_of_a_key_ends_the_question() => UI.Test(() => Assert.Throws<IOException>(() => new Select<string>("Branch").Items("main")
        .On("Ctrl+D", "delete", (_, _) => throw new IOException("The disk is gone")).Ask()), keys => keys.Press(ConsoleKey.D, with: Control));

    [Fact]
    public void New_items_keep_the_text_the_choice_and_the_cursor()
    {
        MultiSelect<string> list = new MultiSelect<string>("Files").Items("a.cs", "b.cs", "c.md").Preselect("b.cs").Type("cs").Press(ConsoleKey.DownArrow);
        list.Replace("0.cs", "a.cs", "b.cs");
        Assert.Equal("cs", list.FilterText);
        Assert.Equal(["b.cs"], list.SelectedItems);
        Assert.Contains("❯ ■ b.cs", list.ToText());
        list.Remove("b.cs");
        Assert.Contains("❯ □ a.cs", list.ToText());
        list.Remove("a.cs").Remove("0.cs").Remove("never there");
        Assert.Contains("Nothing matches", list.ToText());
    }

    [Fact]
    public void A_key_for_the_whole_list_works_without_items_and_waits_for_its_work()
    {
        string? server = null;
        UI.Test(() => server = new Select<string>("Server").Items().On("F5", "reload", async list =>
        {
            await Task.Delay(1);
            list.Replace("api", "db");
        }).On("Ctrl+R", "restart", (_, item) => server = item).Ask(), keys => keys.See("(nothing to choose)").Press(ConsoleKey.R, with: Control).Press(ConsoleKey.F5).Down().Enter());
        Assert.Equal("db", server);
    }

    [Fact]
    public void Texts_that_the_program_has_changed_are_read_again()
    {
        var done = new HashSet<string>();
        Select<string> list = new Select<string>("Task").Items("wash", "cook").Show(t => done.Contains(t) ? t + " ✓" : t).On("F2", "done", (_, t) => done.Add(t));
        Assert.Contains("❯ wash ✓", list.Press(ConsoleKey.F2).ToText());
    }

    [Fact]
    public void A_wrong_key_says_what_is_right()
    {
        Assert.Contains("The key \"Cmd+D\" is not known", Assert.Throws<ArgumentException>(() => List().On("Cmd+D", "delete", (_, _) => { })).Message);
        foreach (string taken in new[] { "Enter", "Esc", "Tab", "Space", "Up", "Ctrl+C", "Ctrl+M" })
            Assert.Contains("needs " + taken, Assert.Throws<ArgumentException>(() => List().On(taken, "delete", (_, _) => { })).Message);
        Assert.Contains("Ctrl+D", Assert.Throws<InvalidOperationException>(() => List().On("d", "delete", (_, _) => { }).ToText()).Message);
        string deleted = string.Empty;
        List().Filter(false).On("d", "delete", (_, s) => deleted = s.Name).Type("d");
        Assert.Equal("api-1", deleted);
    }

    [Fact]
    public void An_own_key_works_in_a_form()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("Deploy").Question("Branch", new Select<string>("Branch").Items("main", "old").On("Ctrl+D", "delete", (list, item) => list.Remove(item)))
                .Question("Name", new TextBox("Name")).Ask(),
            keys => keys.Press(ConsoleKey.D, with: Control).See("old").Tab().Type("x").Enter().Enter());
        Assert.Equal("old", answers!.Get<string>("Branch"));
    }

    // ------------------------------------------------------------------ the user moves

    [Fact]
    public void The_program_hears_every_move()
    {
        List<string> seen = [];
        Select<string> list = new Select<string>().Items(Cities).OnMove(seen.Add);
        list.ToText();
        Assert.Empty(seen); // nobody has moved yet
        list.Press(ConsoleKey.DownArrow).Type("oxf").Press(ConsoleKey.DownArrow);
        Assert.Equal(["New York", "Oxford"], seen);
    }

    // ------------------------------------------------------------------ nothing there

    [Fact]
    public void Nobody_is_asked_when_there_is_nothing()
    {
        Recording shown = UI.Test(() => Assert.False(new Select<string>("Server").Items().WhenEmpty("No servers yet. Create one with: shop add").TryAsk(out _)));
        Assert.Equal("✗ Server  No servers yet. Create one with: shop add", shown.Text);
        UI.Test(() =>
        {
            Assert.Equal("No servers yet.", Assert.Throws<InvalidOperationException>(() => new Select<string>("Server").Items().WhenEmpty("No servers yet.").Ask()).Message);
            Assert.Contains("\"City\"", Assert.Throws<InvalidOperationException>(() => UI.Select("City", Array.Empty<string>())).Message);
            Assert.Empty(UI.SelectMany("City", Array.Empty<string>()));
            Assert.Throws<InvalidOperationException>(() => new MultiSelect<string>("City").Items().Min(1).Ask());
        });
        Assert.Contains("No servers yet.", new Form("F").Question("Server", new Select<string>("Server").Items().WhenEmpty("No servers yet.")).ToText());
        Assert.Contains("There is nothing to choose", new Select<string>().Items().Press(ConsoleKey.Enter).ToText());
        Assert.Contains("Press Backspace to see more items", new Select<string>().Items("a").Type("x").Press(ConsoleKey.Enter).ToText());
    }

    // ------------------------------------------------------------------ new items

    [Fact]
    public void A_word_that_is_not_there_can_be_a_new_item()
    {
        SearchBox<Server> box = new SearchBox<Server>("Server").Items(Servers, s => s.Name).OrNew(text => new Server(text, "new"));
        Shown.Is("""
            ? Server  api
            ❯ api-1
              api-2
              + new api
              ↑↓ move   Enter choose   Esc cancel
            """, box.Type("api"), 60);
        Assert.Equal(new Server("api", "new"), box.Press(ConsoleKey.UpArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter).Answer);
        Assert.DoesNotContain("+ new", List().OrNew(text => new Server(text, "")).Type("API-1").ToText());

        int made = 0;
        Select<Server> list = List().OrNew(text => new Server(text + ++made, "")).Type("mail");
        list.ToText();
        Assert.Equal("mail1", list.Press(ConsoleKey.Enter).Answer!.Name);
    }

    [Fact]
    public void New_items_of_a_list_with_check_marks_are_added_and_chosen()
    {
        IReadOnlyList<string> tags = [];
        UI.Test(() => tags = new MultiSelect<string>("Tags").Items("red", "green").OrNew(text => text.ToLowerInvariant()).Max(2).Ask(),
            keys => keys.Type("Dark blue").See("+ new Dark blue").See("Enter add").Enter().See("❯ ■ dark blue").Type("red ").See("2 of 3 chosen").Type("x").Tab().See("at most 2").Enter()
                .Press(ConsoleKey.Backspace).Enter());
        Assert.Equal(["red", "dark blue"], tags);
    }

    [Fact]
    public void In_a_pipe_an_unknown_name_is_a_new_item() => PipeTests.With("blue\napi\nred, blue\n", () =>
    {
        Assert.Equal("blue!", new Select<string>("Tag").Items("red").OrNew(text => text + "!").Ask());
        Assert.Equal("api", new Select<Server>("Server").Items(Servers, s => s.Name).OrNew(text => new Server(text, "")).Ask().Name); // not the start of api-1
        Assert.Equal(["red", "blue"], new MultiSelect<string>("Tags").Items("red").OrNew(text => text).Ask());
    });

    // ------------------------------------------------------------------ branches

    [Fact]
    public void Groups_open_and_close_with_the_arrows()
    {
        Select<Server> list = List().GroupBy(s => s.Region).Folded();
        Shown.Is("""
            ? Server
            ❯ ▸ Oxford  2
              ▸ Leeds  1
              ▸ Durham  1
              ↑↓ move   Enter open   Esc cancel   type to filter
            """, list, 60);
        list.Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow);
        Shown.Is("""
            ? Server
              ▾ Oxford  2
                  api-1
            ❯     db-1
              ▸ Leeds  1
              ▸ Durham  1
              ↑↓ move   Enter choose   ← up   Esc cancel   type to filter
            """, list, 70);
        list.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow);
        Assert.Contains("❯ ▸ Oxford  2", list.ToText());
        Assert.False(list.Press(ConsoleKey.Enter).IsAnswered);
        Assert.Equal("api-1", list.Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter).Answer!.Name);
    }

    [Fact]
    public void Branches_have_signs_in_simple_terminals_too()
    {
        string text = List().GroupBy(s => s.Region).Folded().Style(SelectStyles.Ascii).Press(ConsoleKey.RightArrow).ToText();
        Assert.Contains("> - Oxford  2", text);
        Assert.Contains("  + Leeds  1", text);
        Assert.All(text.Where(c => c != '\n'), c => Assert.InRange(c, ' ', '~'));
    }

    [Fact]
    public void Typing_finds_items_in_closed_groups_and_they_stay_visible()
    {
        Select<Server> list = List().GroupBy(s => s.Region).Folded().Type("work");
        Assert.Contains("❯     worker-1", list.ToText());
        for (int i = 0; i < 4; i++) list.Press(ConsoleKey.Backspace);
        string text = list.ToText();
        Assert.Contains("❯     worker-1", text);
        Assert.Contains("▸ Oxford", text);
        Assert.Equal("db-1", List().GroupBy(s => s.Region).Folded().Default(Servers[2]).Press(ConsoleKey.Enter).Answer!.Name);
    }

    [Fact]
    public void The_items_below_an_item_are_read_when_it_opens()
    {
        List<string> read = [];
        IEnumerable<string> Below(string folder)
        {
            read.Add(folder);
            return folder.Length < 5 ? [folder + "/a", folder + "/b"] : [];
        }

        Select<string> list = new Select<string>("Folder").Items("x", "y").Children(Below).Folded();
        list.ToText();
        Assert.Equal(["x", "y"], read); // only to know if there is something below
        list.Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow);
        Assert.Contains("❯   ▸ x/a", list.ToText());
        Assert.DoesNotContain("y/a", read);
        Assert.Equal("y/b/a", list.Type("y/b/a").Press(ConsoleKey.Enter).Answer);
    }

    [Fact]
    public void An_item_that_contains_itself_does_not_go_on_forever()
    {
        Select<string> list = new Select<string>().Items("a").Children(x => x == "a" ? ["b"] : ["a"]).Folded().Type("b");
        Assert.Equal("b", list.Press(ConsoleKey.Enter).Answer);
        Assert.Equal(3, new Select<string>().Items("a").Children(x => x == "a" ? ["b"] : ["a"]).FilteredItems.Count);
    }

    [Fact]
    public void A_folder_that_nobody_may_read_has_nothing_below()
    {
        Select<string> list = new Select<string>("Folder").Items("open", "locked").Children(f => f == "locked" ? throw new UnauthorizedAccessException() : f == "open" ? ["x"] : []).Folded();
        Assert.Contains("  locked", list.ToText());
        Assert.Equal("x", list.Type("x").Press(ConsoleKey.Enter).Answer);
    }

    [Fact]
    public void A_closed_group_can_be_chosen_as_a_whole()
    {
        MultiSelect<Server> list = new MultiSelect<Server>().Items(Servers, s => s.Name).GroupBy(s => s.Region).Folded().Preselect(Servers[3]).Press(ConsoleKey.Spacebar);
        Assert.Equal(["api-1", "db-1", "worker-1"], list.SelectedItems.Select(s => s.Name));
        Assert.Contains("▸ ■ Oxford  2", list.ToText());
        Assert.Equal(4, list.Press(ConsoleKey.A, Control).SelectedItems.Count);
    }

    [Fact]
    public void In_a_pipe_closed_items_are_found_too() => PipeTests.With("x/a\n", () =>
        Assert.Equal("x/a", new Select<string>("Folder").Items("x").Children(f => f.Length < 3 ? [f + "/a"] : []).Folded().Ask()));

    // ------------------------------------------------------------------ looks

    [Fact]
    public void A_long_name_has_up_to_three_rows_only_on_the_current_item()
    {
        string[] items = ["short", "a very long line that does not fit into the narrow window of this small terminal and goes on until it is over", "last"];
        Select<string> list = new Select<string>("Which").Items(items);
        Shown.Is("""
            ? Which
              short
            ❯ a very long line that does not fit
              into the narrow window of this small
              terminal and goes on until it is over
              last
              ↑↓ move   Enter choose   Esc cancel
            """, list.Press(ConsoleKey.DownArrow), 40);
    }

    [Fact]
    public void Roomy_looks_have_the_quiet_text_below_the_name()
    {
        Select<Server> list = new Select<Server>("Server").Items([new("api-1", "", "running since May"), new("db-1", "", "stopped")], s => s.Name).Describe(s => s.About);
        Shown.Is("""
            ? Server
            ▌ api-1
            ▌ running since May

              db-1
              stopped
              ↑↓ move   Enter choose   Esc cancel   type to filter
            """, list.Style(SelectStyles.Cards), 60);
        Shown.Is("""
            ? Server
            ◆ api-1
              running since May
              db-1
              stopped
              ↑↓ move   Enter choose   Esc cancel   type to filter
            """, list.Style(SelectStyles.Notes), 60);
    }

    [Fact]
    public void Roomy_looks_never_jump_and_always_show_the_cursor()
    {
        var items = Enumerable.Range(1, 60).Select(i => new Server($"srv-{i}", "", i % 7 == 0 ? "" : i % 5 == 0 ? string.Join(' ', Enumerable.Repeat("long text", 20)) : "short")).ToArray();
        foreach (SelectStyle style in new[] { SelectStyles.Cards, SelectStyles.Notes })
        {
            foreach (int width in new[] { 5, 12, 30, 80 })
            {
                foreach (int height in new[] { 3, 5, 8, 14, 40 })
                {
                    string? wrong = null;
                    UI.Test(() => new Select<Server>("S").Items(items, s => s.Name).Describe(s => s.About).Style(style).TryAsk(out _), keys =>
                    {
                        for (int i = 1; i <= 60; i++)
                        {
                            string name = $"srv-{i}"[..Math.Min(width - 4, $"srv-{i}".Length)];
                            keys.Look(window => wrong ??= window.Text.Contains(style.Pointer.Trim()) && (width < 12 || window.Text.Contains(name)) ? null : $"{width}x{height}, item {i}:\n{window.Text}").Down();
                        }

                        keys.Escape();
                    }, width, height);
                    Assert.Null(wrong);
                }
            }
        }
    }
}
