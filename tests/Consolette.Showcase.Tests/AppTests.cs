using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The whole program with keys, in a terminal in memory.</summary>
public class AppTests
{
    private static void Run(Action<UiKeys> keys, int width = 90, int height = 26)
    {
        UiTheme before = UI.Theme;
        try
        {
            UI.Test(App.Run, keys, width, height);
        }
        finally
        {
            UI.Theme = before;
        }
    }

    [Fact]
    public void Ctrl_P_opens_the_list_of_all_pages_and_themes() => Run(keys => keys
        .See("type to search")
        .Press(ConsoleKey.P, with: ConsoleModifiers.Control).See("Go to").See("a page or a theme")
        .Type("jsonv").Enter().See("JsonView")
        .Type(":").See("Go to").Type("gauge").Enter().See("Gauge")
        .Type(":").Escape().See("Gauge")
        .Type(":").Type("menu").Enter().See("type to search")
        .Type("q"));

    [Fact]
    public void A_theme_is_chosen_on_the_page_that_is_open() => Run(keys => keys
        .Type("rule").Enter().See("Rule")
        .Type(":").Type("nord").Enter()
        .Look(window =>
        {
            Assert.Same(UiThemes.Nord, UI.Theme);
            Assert.Contains("Rule", window.Text);
            Assert.Contains("Nord", window.Text);
        })
        .Type("q"));

    [Fact]
    public void Where_the_user_types_only_Ctrl_P_opens_it() => Run(keys => keys
        .Type("input").Enter()
        .Type("a:b").See("a:b").Look(window => Assert.DoesNotContain("Go to", window.Text))
        .Press(ConsoleKey.P, with: ConsoleModifiers.Control).See("Go to").Type("menu").Enter()
        .Escape().Type("q"));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(20, 6)]
    [InlineData(200, 60)]
    public void It_opens_in_every_window(int width, int height) => Run(keys => keys
        .Type(":").Type("table").Enter().Type(":").Escape().Type("q"), width, height);
}
