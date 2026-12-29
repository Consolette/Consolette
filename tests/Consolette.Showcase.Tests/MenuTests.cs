using Consolette.Rendering;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The menu, its search and the picture beside the list.</summary>
public class MenuTests
{
    private readonly MenuPage _menu = new();

    private void Press(params ConsoleKey[] keys)
    {
        foreach (ConsoleKey key in keys) _menu.HandleKey(new ConsoleKeyInfo('\0', key, false, false, false));
    }

    private void Type(string text)
    {
        foreach (char c in text)
        {
            ConsoleKey key = c == '/' ? ConsoleKey.Divide : Enum.Parse<ConsoleKey>(c.ToString(), ignoreCase: true);
            _menu.HandleKey(new ConsoleKeyInfo(c, key, false, false, false));
        }
    }

    private string[] Shown(int width = 100, int height = 30)
    {
        var buffer = ScreenBuffer.Create(width, height);
        _menu.Render(buffer, new PageInput { Width = width, Height = height });
        return [.. Enumerable.Range(0, height).Select(y => string.Concat(Enumerable.Range(0, width).Select(x => buffer.ReadCell(x, y).Rune.Value == 0 ? " " : buffer.ReadCell(x, y).Rune.ToString())).TrimEnd())];
    }

    [Fact]
    public void Every_page_can_be_reached_and_is_visible()
    {
        foreach (ShowcasePage page in Pages.All)
        {
            Assert.Same(page, _menu.Selected);
            Assert.Contains(Shown(60, 12), row => row.Contains("▶ " + page.Title[..Math.Min(20, page.Title.Length)]));
            Press(ConsoleKey.DownArrow);
        }

        Assert.Same(Pages.All[^1], _menu.Selected); // it stops at the end
    }

    [Fact]
    public void The_order_is_the_order_of_the_list_and_groups_stay_together()
    {
        string[] groups = [.. Pages.All.Select(p => p.Group)];
        Assert.Equal(groups.Distinct().Count(), 1 + groups.Zip(groups.Skip(1)).Count(pair => pair.First != pair.Second));
    }

    [Fact]
    public void Typing_searches_and_the_name_comes_first()
    {
        Type("tab");
        Assert.Equal("table", _menu.Selected!.Name);
        Assert.Contains(Shown(), row => row.Contains("❯ tab"));
        Press(ConsoleKey.Enter);
        Assert.Equal("table", _menu.TakeOpened()!.Name);
        Assert.Null(_menu.TakeOpened());
        Press(ConsoleKey.Escape);
        Assert.False(_menu.IsClosed);
        Assert.Equal(string.Empty, _menu.SearchText);
    }

    [Fact]
    public void A_search_begins_with_its_best_page_wherever_the_selection_was()
    {
        Press(ConsoleKey.DownArrow, ConsoleKey.DownArrow);
        Type("table");
        Assert.Equal("table", _menu.Selected!.Name);
        Press(ConsoleKey.Escape);
        Assert.Equal("table", _menu.Selected!.Name); // it stays chosen in the whole list
    }

    [Fact]
    public void A_slash_starts_the_search_so_a_name_can_begin_with_q()
    {
        Type("/quote");
        Assert.False(_menu.IsClosed);
        Assert.Equal("quote", _menu.Selected!.Name);
        Press(ConsoleKey.Escape);
        Type("q");
        Assert.True(_menu.IsClosed);
    }

    [Fact]
    public void A_search_without_a_result_says_so()
    {
        Type("xyzxyz");
        Assert.Null(_menu.Selected);
        Assert.Contains(Shown(), row => row.Contains("Nothing found."));
        Press(ConsoleKey.Enter, ConsoleKey.DownArrow, ConsoleKey.UpArrow);
        Assert.Null(_menu.TakeOpened());
        Press(ConsoleKey.Backspace, ConsoleKey.Escape);
        Assert.NotNull(_menu.Selected);
    }

    [Fact]
    public void The_arrows_change_the_theme()
    {
        UiTheme before = UI.Theme;
        try
        {
            UI.Theme = UiThemes.All[0];
            Press(ConsoleKey.RightArrow);
            Assert.Same(UiThemes.All[1], UI.Theme);
            Assert.Contains(UiThemes.All[1].Name, Shown()[0]);
            Press(ConsoleKey.LeftArrow, ConsoleKey.LeftArrow);
            Assert.Same(UiThemes.All[^1], UI.Theme);
        }
        finally
        {
            UI.Theme = before;
        }
    }

    [Fact]
    public void A_wide_window_shows_the_page_beside_the_list()
    {
        Type("table");
        Assert.Contains(Shown(), row => row.Contains("api-1"));
        Assert.DoesNotContain(Shown(60), row => row.Contains("api-1"));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 3)]
    [InlineData(30, 8)]
    [InlineData(50, 14)]
    [InlineData(72, 20)]
    [InlineData(200, 60)]
    public void Every_page_works_in_every_window_and_fills_it(int width, int height)
    {
        using IDisposable theme = ThemeManager.Use(UiThemes.Paper);
        foreach (ShowcasePage page in (ShowcasePage[])[_menu, .. Pages.All])
        {
            var buffer = ScreenBuffer.Create(width, height);
            page.Render(buffer, new PageInput { Width = width, Height = height });
            // The background of the theme covers all of it, also behind a light theme.
            foreach ((int x, int y) in new[] { (0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1) })
                Assert.NotEqual(ColorKind.None, buffer.ReadCell(x, y).Style.Background.Kind);
        }
    }
}
