using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The right side of a page of the catalog, where a component is tried out, with the keys of a user.</summary>
[Collection(OneShowcase.Name)]
public class PlayPageTests
{
    private static void Run(string page, Action<UiKeys> keys, int width = 120, int height = 34)
    {
        UiTheme before = UI.Theme;
        try
        {
            // A page is as the user left it. Home goes to the first example and forgets what was tried out.
            UI.Test(App.Run, all => keys(all.Type(":").Type(page).Enter().Press(ConsoleKey.Home)), width, height);
        }
        finally
        {
            UI.Theme = before;
        }
    }

    private static readonly List<Example> TableExamples = [.. Consolette.Showcase.Catalog.Catalog.Entries.Single(entry => entry.Name == "Table").Examples];

    private static UiKeys Back(UiKeys keys) => keys.Press(ConsoleKey.E, with: ConsoleModifiers.Control);

    [Fact]
    public void Tab_goes_to_the_right_side_and_Esc_back_to_the_examples() => Run("Table", keys => keys
        .See("Tab try it out").Tab().See("▶ Style").See("Airy  1 of").See("Table.From(servers)")
        .Escape().See($"1 of {TableExamples.Count}").Enter().See("▶ Style") // Enter does the same
        .Tab().See("Tab try it out")
        .Escape().See("type to search").Type("q"));

    [Fact]
    public void Every_knob_changes_the_picture_and_the_code_at_once() => Run("Table", keys => keys
        .Tab().Right().See(".Style(TableStyles.Rounded)").See("╭")
        .Down(2).Type("My quick servers").See(".Title(\"My quick servers\")").See("─ My quick servers") // r, c, q and t are letters here
        .Down().Space().See(".SortByDescending(x => x.Cpu)")
        .Up(2).Right().Right().See("Table.From(months)").See("January")
        .Type("r").See("Table.From(servers)").Look(window => Assert.DoesNotContain("My quick", window.Text))
        .Escape().Escape().Type("q"));

    [Fact]
    public void A_long_list_of_looks_has_a_filter() => Run("Table", keys => keys
        .Tab().Type("/").See("❯ Airy").Type("doub").See("TableStyles.Double").See("╔")
        .Escape().See("Airy  1 of").Look(window => Assert.DoesNotContain("╔", window.Text)) // Esc brings the old look back
        .Type("/").Type("doub").Enter().See("Double  ").See("╔").See("Esc back")
        .Escape().Escape().Type("q"));

    [Fact]
    public void Numbers_are_typed_or_moved() => Run("Gauge", keys => keys
        .Tab().Down(2).See("▶ Value").Type("35").See("new Gauge(\"Disk\", 35)").Right().See("new Gauge(\"Disk\", 39)")
        .Escape().Escape().Type("q"));

    [Fact]
    public void A_question_gets_the_keys_and_shows_its_answer() => Run("Select", keys => Back(keys
        .Tab().See("Enter use it").Enter().See("This has the keys").See("Ctrl+E gives them back")
        .Type("du").See("❯ Durham").Enter().See("The program gets  \"Durham\"").See("Enter ask again")
        .Enter().See("❯ London").Down().See("❯ Leeds")).See("▶ Style").Look(window => Assert.DoesNotContain("This has the keys", window.Text))
        .Escape().Escape().Type("q"));

    private static UiKeys Ctrl(UiKeys keys, ConsoleKey key) => keys.Press(key, with: ConsoleModifiers.Control);

    /// <summary>play_check.py does the same in a real terminal, where Ctrl+C is not a key but ends a program.</summary>
    [Fact]
    public void Ctrl_C_copies_a_marked_text_and_Ctrl_X_cuts_it() => Run("TextBox", keys =>
    {
        keys.Tab().Enter().Type("Ann Smith").Press(ConsoleKey.LeftArrow, 5, ConsoleModifiers.Shift).See("Ctrl+C copy");
        Ctrl(keys, ConsoleKey.C).See("ℹ The marked text is in the clipboard").See("Ann Smith").Look(window => Assert.DoesNotContain("Ctrl+C copy", window.Text));
        keys.Press(ConsoleKey.LeftArrow, 4, ConsoleModifiers.Shift).See("Ctrl+X cut").Look(window => Assert.DoesNotContain("clipboard", window.Text));
        Ctrl(keys, ConsoleKey.X).See("ℹ The marked text is in the clipboard").See("Smith").Look(window => Assert.DoesNotContain("Ann", window.Text));
        Ctrl(keys, ConsoleKey.V).See("Ann Smith"); // what was cut comes back
        Back(keys).See("▶ Style").Escape().Escape().Type("q");
    });

    [Theory]
    [InlineData("TextBox", true)]
    [InlineData("PasswordBox", false)] // a secret stays in its field
    [InlineData("Select", false)]
    [InlineData("Rule", false)]
    public void A_page_wants_Ctrl_C_only_while_a_text_is_marked(string name, bool marks)
    {
        var page = new CatalogPage(Catalog.Catalog.Entries.Single(entry => entry.Name == name));
        void Press(ConsoleKey key, char letter = '\0', bool shift = false) => page.HandleKey(new ConsoleKeyInfo(letter, key, shift, false, false));
        Assert.False(page.HasMark);
        Press(ConsoleKey.Tab);
        Press(ConsoleKey.Enter, '\r');
        Press(ConsoleKey.A, 'a');
        Assert.False(page.HasMark);
        Press(ConsoleKey.LeftArrow, shift: true);
        Assert.Equal(marks, page.HasMark);
        page.HandleKey(new ConsoleKeyInfo('\u0005', ConsoleKey.E, false, false, true)); // the knobs have the keys again
        Assert.False(page.HasMark);
    }

    [Fact]
    public void Esc_twice_gives_the_keys_back() => Run("TextBox", keys => keys
        .Tab().Enter().Type("q").See("? Project name  q").Escape().See("Left with Esc").Escape().See("▶ Style") // q was a letter
        .Escape().Escape().Type("q"));

    [Fact]
    public void Tabs_have_no_answer_and_Esc_twice_still_works() => Run("TabBar", keys => keys
        .Tab().Enter().Right().See("CPU").Escape().See("Esc back to the knobs").Escape().See("▶ Style")
        .Escape().Escape().Type("q"));

    [Fact]
    public void A_program_that_moves_starts_again_with_Enter() => Run("Spinner", keys => keys
        .Tab().See("Loading").See("Enter start again").Enter().See("Loading")
        .Escape().Escape().Type("q"));

    [Fact]
    public void C_copies_the_code() => Run("Rule", keys => keys // play_check.py has also a terminal that cannot copy
        .Tab().Type("c").See("ℹ The code is in the clipboard").Down().Look(window => Assert.DoesNotContain("clipboard", window.Text))
        .Escape().Escape().Type("q"));

    [Fact]
    public void An_example_with_the_name_of_a_look_begins_with_this_look() => Run("Table", keys => keys
        .Down(TableExamples.FindIndex(example => example.Name == "Rounded")).See("Rounded").Tab().See("Rounded  2 of").Escape().Escape().Type("q"));

    [Fact]
    public void The_theme_changes_the_component_too() => Run("Callout", keys => keys
        .Tab().Type("t").See("▶ Style").Look(window => Assert.DoesNotContain("Aurora", window.Text)).Escape().Escape().Type("q"));

    [Fact]
    public void In_a_narrow_window_the_knobs_stand_below() => Run("Rule", keys => keys
        .Tab().Look(window =>
        {
            string[] rows = window.Text.Split('\n');
            int picture = Array.FindIndex(rows, row => row.Contains("── Release 2.0")), knobs = Array.FindIndex(rows, row => row.Contains("▶ Style"));
            Assert.InRange(picture, 0, knobs - 1);
        })
        .Escape().Escape().Type("q"), 50, 20);

    [Fact]
    public void Recipes_have_nothing_to_try_out() => Run("Recipes", keys => keys
        .Look(window => Assert.DoesNotContain("try it out", window.Text)).Escape().Type("q"));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(12, 5)]
    [InlineData(40, 12)]
    [InlineData(93, 24)]
    [InlineData(200, 60)]
    public void Every_component_can_be_played_in_every_window(int width, int height)
    {
        foreach (Catalog.Entry entry in Catalog.Catalog.Entries)
        {
            var page = new CatalogPage(entry);
            foreach (ConsoleKey key in new[] { ConsoleKey.Tab, ConsoleKey.RightArrow, ConsoleKey.DownArrow, ConsoleKey.Enter, ConsoleKey.DownArrow, ConsoleKey.Enter })
            {
                page.HandleKey(new ConsoleKeyInfo(key == ConsoleKey.Enter ? '\r' : '\0', key, false, false, false));
                Assert.InRange(page.View(width, height).ToText(width).AsSpan().Count('\n'), 0, height);
            }
        }
    }
}
