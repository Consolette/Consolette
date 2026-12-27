using System.Text;

namespace Consolette.Tests;

/// <summary>UI.Plain: everything without drawings, signs and movement.</summary>
public sealed class PlainTests : IDisposable
{
    public PlainTests() => UI.Plain = true;

    public void Dispose() => UI.Plain = false;

    [Fact]
    public void Messages_begin_with_a_word()
    {
        var screen = new MemoryScreen(60, 20);
        screen.Run(() =>
        {
            UI.Heading("Deploy");
            UI.Ok("Connected");
            UI.Warn("One file is old");
            UI.Error("No room left");
            UI.Rule("Next");
        });
        Film.Shows("""
            Deploy
            done: Connected
            warning: One file is old
            error: No room left
            Next
            """, screen);
    }

    [Fact]
    public void Tables_and_frames_have_no_lines()
    {
        Shown.Is("""
            Stock
            Name    Qty
            Apples    3
            Pears    12
            """, new Pane(new Table("Name", "Qty").Row("Apples", 3).Row("Pears", 12)).Title("Stock"));
        Shown.Is("""
            shop
              src
                App.cs
              README.md
            """, Shop());
    }

    private static Tree Shop()
    {
        var tree = new Tree();
        TreeNode shop = tree.Add("shop");
        shop.Add("src").Add("App.cs");
        shop.Add("README.md");
        return tree;
    }

    [Fact]
    public void Charts_say_their_numbers()
    {
        Shown.Is("""
            api-1: 41
            api-2: 93
            """, new BarChart().Add("api-1", 41).Add("api-2", 93));
        Shown.Is("Disk: 78%", new ProgressBar("Disk", 78));
        Shown.Is("4 values, lowest 1, highest 9, last 5", new Sparkline([1, 9, 3, 5]));
    }

    [Fact]
    public void States_are_words()
    {
        Shown.Is("""
            1. Build: done
            2. Test: now
            3. Deploy: waiting
            """, new Steps("Build", "Test", "Deploy").Current("Test"));
    }

    [Fact]
    public void Things_beside_each_other_stand_below_each_other() => Shown.Is("""
        One
        1

        Two
        2
        """, new Columns(new Pane("1").Title("One"), new Pane("2").Title("Two")));

    [Fact]
    public void Questions_with_a_drawing_say_what_to_type()
    {
        Shown.Is("How was it? (4 of 5)\nType a number from 1 to 5.", new Rating("How was it?").Default(4));
        Shown.Is("Volume (30)\nType a number from 0 to 100.", new Slider("Volume").Default(30));
        Shown.Is("Price\nType two numbers with a space between them, from 0 to 500 €.", new RangeSlider("Price").Range(0, 500).Unit("€"));
        Shown.Is("Dark mode (on)\nType on or off.", new Toggle("Dark mode").Default(true));
        Shown.Is("Accent (orange  #ff9e3d)\nType a name like orange or a value like #ff9e3d.", new ColorPicker("Accent").Default(UiColor.FromHex("#ff9e3d")));
        Shown.Is("Alarm\nType a time like 14:30.", new TimePicker("Alarm"));
        Shown.Is("Day (Tue, 29 Dec 2026)\nType a date like 2026-12-28.", new DatePicker("Day").Default(new DateOnly(2026, 12, 29)));
        Shown.Is("Trip\nType two dates like 2026-12-28 2026-12-31.", new DateSpanPicker("Trip"));
    }

    [Fact]
    public void A_dialog_and_a_grid_are_lists_of_words()
    {
        Shown.Is("Delete 3 files?\nThey cannot be restored.\nType Delete or Keep.",
            new Dialog("Delete 3 files?").Show("They cannot be restored.").Button("Delete", Tone.Error).Button("Keep"));
        Shown.Is("Server\n1. api, Load: 41\n2. db, Load: 93\nType a name or a number.",
            new DataGrid<(string Name, int Load)>("Server", [("api", 41), ("db", 93)]).Column("Name", s => s.Name).Column("Load", s => s.Load));
    }

    [Fact]
    public void Lists_that_do_more_are_lists_of_words()
    {
        Shown.Is("City\nEurope:\n  1. London\nAsia:\n  2. Tokyo\nType a name or a number. A new name is possible too.",
            new Select<string>("City").Items("London", "Tokyo").GroupBy(c => c == "Tokyo" ? "Asia" : "Europe").Folded().OrNew(text => text));
        Shown.Is("Folder\n1. src\n  2. src/a\nType a name or a number.", new Select<string>("Folder").Items("src").Children(f => f == "src" ? ["src/a"] : []).Folded());
        Shown.Is("First\n1. speed\n2. looks\nType names or numbers in the new order with commas between\nthem. The others follow.", new Arrange<string>("First").Items("speed", "looks"));
        Shown.Is("Server\nNo servers yet.\nType a name or a number.", new Select<string>("Server").Items().WhenEmpty("No servers yet."));
        Shown.Is("User: type to search\n1. ann\nType a name or a number.", new SearchBox<string>("User").Source(async (_, stop) =>
        {
            await Task.Delay(5, stop);
            return new[] { "ann" };
        }));
    }

    [Fact]
    public void A_section_says_that_it_is_closed() => Shown.Is("""
        Network
          IP: 10.0.0.1
        Disk, closed
        """, new Accordion().Add("Network", new KeyValueList().Add("IP", "10.0.0.1"), open: true).Add("Disk", "full"));

    [Fact]
    public void Pictures_say_what_they_show()
    {
        Shown.Is("Drawing: A map of the harbor", new Canvas(20, 20).Disc(10, 10, 5).Describe("A map of the harbor"));
        Assert.DoesNotContain("█", Shown.Text(new Canvas(20, 20).Disc(10, 10, 5)));
    }

    [Theory]
    [InlineData("✓ ok … →", "ok ok ... ->")]
    [InlineData("↑↓ move", "up/down move")]
    [InlineData("│ a ━━ b ▓", "  a    b  ")]
    [InlineData("⚠️ emoji 語 š", "⚠️ emoji 語 š")]
    [InlineData("normal", "normal")]
    public void Signs_become_words(string text, string expected) => Assert.Equal(expected, PlainRows.Of(text));

    [Fact]
    public void Work_writes_one_line_for_every_change_and_moves_nothing()
    {
        var screen = new MemoryScreen(60, 20);
        screen.Run(() =>
        {
            UI.Status("Reading", _ => screen.Wait(3));
            UI.Progress("Copy", 10, task =>
            {
                for (int i = 0; i < 10; i++)
                {
                    screen.Wait(0.2);
                    task.Advance();
                }
            });
        });
        Assert.DoesNotContain("\e[?25l", screen.Codes);
        Assert.DoesNotMatch("\e\\[[0-9]*[ABCDHJK]", screen.Codes);
        Assert.Contains("running: Reading", screen.Text);
        Assert.Contains("done: Reading", screen.Text);
        Assert.Contains("done: Copy", screen.Text);
        Assert.True(screen.Text.Split('\n').Length <= 8, screen.Text);
    }

    [Fact]
    public void Questions_are_simple_and_the_keys_of_a_test_do_the_same_as_always()
    {
        (string? city, bool sure) = (null, false);
        Recording shown = UI.Test(() =>
        {
            city = UI.Select("City", ["London", "Durham", "Leeds"]);
            sure = UI.Confirm("Go on?");
        }, keys => keys.Down().Enter().Type("y"), width: 60);
        Assert.Equal(("Durham", true), (city, sure));
        Assert.Equal("City: Durham\nGo on? Yes", shown.ToText().ReplaceLineEndings("\n").TrimEnd());
        Shown.Is("""
            City
            1. London
            2. Durham, not possible: closed
            Type a name or a number.
            """, new Select<string>("City").Items("London", "Durham").Disable(x => x == "Durham" ? "closed" : null));
        Shown.Is("Go on? (Yes or No)", new Confirm("Go on?"));
        Shown.Is("""
            Port (1 to 9): 99
            error: Please type a number from 1 to 9
            """, new NumberBox("Port").Range(1, 9).Type("99").Press(ConsoleKey.Enter));
    }

    [Fact]
    public void A_full_screen_is_printed_like_a_text()
    {
        var screen = new MemoryScreen(40, 20);
        screen.Run(() => UI.FullScreen(full =>
        {
            full.Show(new Pane("Hello").Title("Shop"));
            full.Show(new Pane("Hello").Title("Shop"));
        }));
        Assert.DoesNotContain("\e[?1049h", screen.Codes);
        Assert.Equal(1, Film.Count(screen.Text, "Hello"));
        Assert.DoesNotContain("╭", screen.Text);
    }

    [Fact]
    public void A_window_with_parts_says_its_keys_in_words()
    {
        var list = new Select<string>("Pages").Items(["one", "two"]);
        int saves = 0;
        Recording shown = UI.Test(() => { UI.FullScreen(() => new Stack(list, new StatusBar("READY", "main").Right("12:45")), keys => keys.On("Ctrl+S", "save", () => saves++)); },
            keys => keys.Down().Press(ConsoleKey.S, with: ConsoleModifiers.Control).Type("?q"), 70, 60);
        Assert.Equal(1, saves);
        Assert.Contains("READY, main, 12:45", shown.Text);
        Assert.Contains("Ctrl+S: save", shown.Text);
        Assert.Contains("find a command", shown.Text);
        Assert.DoesNotContain("│", shown.Text);
    }

    [Fact]
    public void The_theme_and_the_looks_come_back()
    {
        var bar = new BarChart().Add("a", 1);
        string plain = Shown.Text(bar);
        UI.Plain = false;
        Assert.Contains("█", Shown.Text(bar));
        Assert.NotEqual(ThemeGlyphs.Ascii, UI.Theme.Glyphs);
        UI.Plain = true;
        Assert.Equal(plain, Shown.Text(bar));
    }

    [Fact]
    public void Suggestions_patterns_and_a_chat_say_how_to_answer()
    {
        Shown.Is("""
            Command: ad
            For example add, list.
            """, new TextBox("Command").Suggest(("add", "Adds an item"), ("list", "Shows all items")).Type("ad"));
        Shown.Is("""
            Phone: +353 12
            Like +353 12 345 6789.
            """, new TextBox("Phone").Pattern("+353 ## ### ####").Type("12"));
        Shown.Is("""
            You
              Hello
            """, new TextArea("You").EnterSends().Type("Hello"));
        Shown.Is("""
            When: 2027
            4 letters
            """, new TextBox("When").Preview(x => $"{x.Length} letters").Type("2027"));
    }

    [Fact]
    public void The_shell_of_a_program_has_no_signs()
    {
        UiCommandBase app = UI.App("shop", "Manages a small shop").Command("list", "Shows all items", c => c.Do(() => UI.Say("nothing"))).Shell();
        string text = UI.Test(() => app.Run([]), keys => keys.Type("list").Enter().Type("exit").Enter()).Text;
        Assert.EndsWith("shop> list\nnothing\nshop> exit", text);
    }
}
