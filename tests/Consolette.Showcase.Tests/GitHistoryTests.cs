using Consolette.Playground.Dashboards;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// The commits of the history and what they have changed: beside the list in a wide window, and in the whole window after Enter or a click.
/// </summary>
public sealed class GitHistoryTests
{
    private const int Wide = 124, Phone = 44, Rows = 34;

    private static readonly DateTime Noon = new(2026, 12, 30, 12, 0, 0);

    private static LiveDashboard Start() => LiveDashboard.Find("commits")!.Start();

    private static string Text(LiveDashboard live, int width = 80, int height = 24) => new Place(live.DrawWithKeys(width, height)).Height(height).ToText(width).TrimEnd();

    private static void Press(LiveDashboard live, params ConsoleKey[] keys)
    {
        foreach (ConsoleKey key in keys) Assert.True(live.Press(new ConsoleKeyInfo('\0', key, false, false, false)), $"{key} means nothing");
    }

    private static void Type(LiveDashboard live, string text)
    {
        foreach (char letter in text) Assert.True(live.Press(new ConsoleKeyInfo(letter, ConsoleKey.None, false, false, false)), $"{letter} means nothing");
    }

    /// <summary>Clicks on the first letter of a text, like somebody who sees it.</summary>
    private static void Click(LiveDashboard live, string text, int width = 80, int height = 24)
    {
        string[] lines = Text(live, width, height).Split('\n');
        int row = Array.FindIndex(lines, line => line.Contains(text, StringComparison.Ordinal));
        Assert.True(row >= 0, $"There is no '{text}'.");
        live.Click(lines[row].IndexOf(text, StringComparison.Ordinal), row, width, height);
    }

    // ------------------------------------------------------------------ the pictures

    [Fact]
    public void A_wide_window_shows_the_commit_of_the_cursor_beside_the_list()
    {
        LiveDashboard live = Start();
        Press(live, ConsoleKey.DownArrow, ConsoleKey.DownArrow);
        Assert.Equal("""
             shop  main, 688 commits by 6 people                                                         ● live  14:32:07
            ╭─ History ──────────────────────────────────────────────────────╮╭─ e40a07a ────────────────────────────────╮
            │   Title                                     Author      When   ││ fix(search): find words with accents     │
            │   feat(cart): keep the cart after signing…  Grace        1 h ┃ ││ Oliver, Wednesday 30 December 2026,      │
            │   feat(products): compare up to four prod…  Ann          3 h │ ││ 10:52                                    │
            │ ❯ fix(search): find words with accents      Oliver       3 h │ ││                                          │
            │   feat(search): suggest words while typing  Grace        4 h │ ││ src/Shop.Core/Catalog…  +2  −2  ━━━━━━━━ │
            │   refactor(orders): one class for every s…  Ann         23 h │ ││ src/Shop.Core/Words.cs  +2  −1  ━━━━━━┄┄ │
            │   perf(database): ask once and not for ev…  Ann          1 d │ ││ tests/Shop.Tests/Sear…  +2      ━━━━┄┄┄┄ │
            │   docs(api): add examples for every call    Evan         1 d │ ││                                          │
            │   chore: use the new formatter everywhere   Ruby         1 d │ ││ src/Shop.Core/Words.cs                   │
            │   feat(orders): show where the parcel is    Ruby         1 d │ ││    … 11 lines  public static class Words │
            │   fix(cart): never show a total below zero  Ann          1 d │ ││ 12       /// <summary>The word in the f… │
            │  3 of 688                                                      ││ … 7 more rows                            │
            ╰────────────────────────────────────────────────────────────────╯╰──────────────────────────────────────────╯
             ↑↓ move   Enter show the diff   / find
            """, Text(live, 110, 16));
    }

    [Fact]
    public void Enter_shows_the_whole_diff_and_Esc_goes_back()
    {
        LiveDashboard live = Start();
        Press(live, ConsoleKey.DownArrow, ConsoleKey.DownArrow);
        string list = Text(live);
        Assert.DoesNotContain("Words.cs", list); // no room for it beside the list
        Press(live, ConsoleKey.Enter);
        Assert.Equal("""
             shop  main, 688 commits by 6 people                           ● live  14:32:07
            ╭─ e40a07a ────────────────────────────────────────────────────────────────────╮
            │ fix(search): find words with accents                                       ┃ │
            │ Oliver, Wednesday 30 December 2026, 10:52                                  ┃ │
            │                                                                            ┃ │
            │ src/Shop.Core/Catalog.cs                                +2  −2  ━━━━━━━━━━ ┃ │
            │ src/Shop.Core/Words.cs                                  +2  −1  ━━━━━━━┄┄┄ ┃ │
            │ tests/Shop.Tests/SearchTests.cs                         +2      ━━━━━┄┄┄┄┄ ┃ │
            │                                                                            ┃ │
            │ src/Shop.Core/Words.cs                                                     ┃ │
            │    … 11 lines  public static class Words                                   ┃ │
            │ 12       /// <summary>The word in the form in which it is                  │ │
            │          ↪ compared.</summary>                                             │ │
            │ 13       public static string Fold(string word)                            │ │
            │ 14       {                                                                 │ │
            │ 15 -         return word.Trim().ToLowerInvariant();                        │ │
            │ 15 +         string plain = word.Trim().ToLowerInvariant().Normalize(      │ │
            │    +         ↪ NormalizationForm.FormD);                                   │ │
            │ 16 +         return string.Concat(plain.Where(letter =>                    │ │
            │    +         ↪ CharUnicodeInfo.GetUnicodeCategory(letter) !=               │ │
            │    +         ↪ UnicodeCategory.NonSpacingMark));                           │ │
            │ 17       }                                                                 │ │
            ╰──────────────────────────────────────────────────────────────────────────────╯
             ↑↓ scroll   / find   Esc back
            """, Text(live));
        Press(live, ConsoleKey.Escape);
        Assert.False(live.IsOpen);
        Assert.Equal(list, Text(live));
    }

    [Fact]
    public void A_wide_window_shows_the_old_and_the_new_lines_beside_each_other()
    {
        LiveDashboard live = Start();
        Press(live, ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.Enter);
        Assert.Contains("15 -         return word.Trim().ToLowerInvariant();       │ 15 +         string plain =", Text(live, Wide, Rows));
    }

    /// <summary>Draws into a larger window: nothing may be outside of its place.</summary>
    private static void Fits(string name, UiComponent picture, int width, int height)
    {
        var buffer = ScreenBuffer.Create(width + 2, height + 2);
        picture.RenderComponent(buffer, 1, 1, width, height);
        for (int y = 0; y < buffer.Height; y++)
        {
            for (int x = 0; x < buffer.Width; x++)
            {
                bool inside = x >= 1 && x <= width && y >= 1 && y <= height;
                Assert.True(inside || buffer.ReadCell(x, y).IsEmpty, $"{name} at {width} x {height} draws outside, at {x - 1},{y - 1}");
            }
        }
    }

    [Fact]
    public void An_open_commit_fits_in_every_window()
    {
        LiveDashboard live = Start();
        Press(live, ConsoleKey.Enter);
        for (int width = 1; width <= 200; width++) Fits("a commit", live.DrawWithKeys(width, Rows), width, Rows);
        foreach (int width in new[] { 1, 9, 30, 44, 72, 100, 200 })
            foreach (int height in new[] { 1, 2, 3, 5, 8, 12, 50, 90 }) Fits("a commit", live.DrawWithKeys(width, height), width, height);
    }

    // ------------------------------------------------------------------ the mouse

    [Theory]
    [InlineData(80, 24)]
    [InlineData(Phone, Rows)]
    public void Without_room_beside_the_list_one_click_shows_the_diff(int width, int height)
    {
        LiveDashboard live = Start();
        Click(live, "feat(products)", width, height);
        Assert.True(live.IsOpen);
        Assert.Contains("feat(products): compare up to four", Text(live, width, height));
        Assert.Contains("Comparison.cs (new)", Text(live, width, height));
        Click(live, "Esc", width, height); // the name of a key in the last line can be clicked too
        Assert.False(live.IsOpen);
        Assert.Contains("❯ feat(products)", Text(live, width, height));
    }

    [Fact]
    public void In_a_wide_window_a_click_shows_the_diff_beside_the_list_and_one_more_in_the_whole_window()
    {
        LiveDashboard live = Start();
        Click(live, "perf(database)", Wide, Rows);
        Assert.False(live.IsOpen);
        string text = Text(live, Wide, Rows);
        Assert.Contains("❯ perf(database)", text);
        Assert.Contains("src/Shop.Data/OrderTable.cs", text);
        Assert.Contains("foreach (Order order in ord", text);
        Click(live, "❯ perf(database)", Wide, Rows);
        Assert.True(live.IsOpen);
        Assert.Contains("foreach (Order order in orders) order.Lines", Text(live, Wide, Rows));
    }

    [Fact]
    public void A_click_on_the_diff_beside_the_list_shows_all_of_it()
    {
        LiveDashboard live = Start();
        Click(live, "Grace, Wednesday", Wide, Rows);
        Assert.True(live.IsOpen);
        Assert.Contains("↑↓ scroll", Text(live, Wide, Rows));
        Press(live, ConsoleKey.Escape);
        Assert.Contains("❯ feat(cart)", Text(live, Wide, Rows));
    }

    [Fact]
    public void A_click_beside_the_rows_does_nothing()
    {
        LiveDashboard live = Start();
        string before = Text(live);
        foreach ((int column, int row) in new[] { (0, 0), (40, 4), (79, 23), (3, 10) }) live.Click(column, row, 80, 24);
        Assert.Equal(before, Text(live));
    }

    [Fact]
    public void The_names_of_the_keys_and_the_heads_of_the_other_dashboards_take_clicks_too()
    {
        LiveDashboard monitor = LiveDashboard.Find("monitor")!.Start();
        Click(monitor, "p pause");
        Assert.Contains("● paused", Text(monitor));
        Click(monitor, "p pause");
        Assert.Contains("● live", Text(monitor));
        Click(monitor, "Name  ");
        Assert.Contains("Name ▲", Text(monitor));
        Click(monitor, "clock");
        Assert.Contains("❯ clock", Text(monitor));
    }

    /// <summary>The showcase has a loop of its own, and the wheel comes to it as a key.</summary>
    [Fact]
    public void In_the_window_of_a_program_the_wheel_scrolls_the_diff()
    {
        LiveDashboard live = Start();
        var tops = new List<string>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            while (true)
            {
                screen.Show(() => live.DrawWithKeys(80, 24));
                ConsoleKeyInfo key = screen.ReadKey();
                if (key.KeyChar == 'q') return;
                live.Press(key);
            }
        }), keys => keys.Click("fix(search)").Look(Top).Wheel(20, 10, 2).Look(Top).Wheel(20, 10, -1).Look(Top).Click(20, 10).Look(Top).Press(ConsoleKey.Escape).Look(Top).Type("q"), 80, 24);
        Assert.Equal(["fix(search): find words with accents", "", "src/Shop.Core/Catalog.cs", "src/Shop.Core/Catalog.cs", "Title"], tops);

        void Top(Recording window) => tops.Add(window.Text.Split('\n').SkipWhile(line => !line.StartsWith('╭') || line.Contains("Commits")).ElementAt(1).Trim('│', ' ', '┃').Split("  ")[0]);
    }

    // ------------------------------------------------------------------ keys

    [Fact]
    public void The_diff_scrolls_and_can_be_searched()
    {
        LiveDashboard live = Start();
        Press(live, ConsoleKey.Enter);
        string top = Text(live);
        Press(live, ConsoleKey.PageDown);
        Assert.DoesNotContain("Grace, Wednesday", Text(live));
        Press(live, ConsoleKey.Home);
        Assert.Equal(top, Text(live));

        Assert.False(live.IsTyping);
        Type(live, "/guest");
        Assert.True(live.IsTyping); // "q" and "t" are letters now
        Assert.Contains("/guest", Text(live));
        Press(live, ConsoleKey.Escape);
        Assert.False(live.IsTyping);
        Assert.True(live.IsOpen); // the first Esc ends only the search
        Press(live, ConsoleKey.Escape);
        Assert.False(live.IsOpen);
    }

    [Fact]
    public void The_last_line_names_the_keys_of_now()
    {
        LiveDashboard live = Start();
        Assert.Equal(["↑↓", "Enter", "/"], live.Keys.Select(key => key.Key));
        Press(live, ConsoleKey.Enter);
        Assert.Equal(["↑↓", "/", "Esc"], live.Keys.Select(key => key.Key));
    }

    [Fact]
    public void After_a_search_Enter_shows_the_commit_that_was_found()
    {
        LiveDashboard live = Start();
        Type(live, "/images");
        Press(live, ConsoleKey.DownArrow, ConsoleKey.Enter);
        Assert.Contains("perf(images): load small pictures first", Text(live).Split('\n')[2]);
        Press(live, ConsoleKey.Escape);
        Assert.Contains("/images   68 of 688 ", Text(live)); // the search is still there, and the next Esc ends it
        Press(live, ConsoleKey.Escape);
        Assert.DoesNotContain("/images", Text(live));
        Assert.False(live.IsTyping);
    }

    /// <summary>In a film somebody walks through the history. The last picture goes over into the first one.</summary>
    [Fact]
    public void The_walk_of_the_film_ends_where_it_began()
    {
        Assert.Equal(LiveDashboard.Period, DashboardInfo.Walk.Length);
        DashboardInfo info = LiveDashboard.Find("commits")!;
        LiveDashboard live = info.Start();
        string before = Text(live, Wide, Rows);
        int open = 0;
        for (int i = 0; i < LiveDashboard.Period; i++)
        {
            info.Next(live, i);
            if (live.IsOpen) open++;
        }

        Assert.Equal(before, Text(live, Wide, Rows));
        Assert.InRange(open, 8, LiveDashboard.Period / 3);
    }

    // ------------------------------------------------------------------ what a commit has changed

    /// <summary>The repository of the website is made up, but its changes are read like those of a real one, so their numbers have to be right.</summary>
    [Fact]
    public void Every_commit_of_the_made_up_repository_has_a_diff()
    {
        Commit[] commits = [.. MadeUpRepository.Commits.DistinctBy(commit => commit.Title)];
        Assert.Equal(20, commits.Length);
        foreach (Commit commit in commits)
        {
            Changes changes = MadeUpRepository.ChangesOf(commit);
            Assert.InRange(changes.Files.Count, 2, 4);
            DiffView diff = DiffView.FromPatch(string.Join('\n', changes.Patch));
            Assert.Equal((diff.Added, diff.Removed), (changes.Files.Sum(file => file.Added), changes.Files.Sum(file => file.Removed)));
            Assert.All(changes.Files, file => Assert.True(file.Added + file.Removed > 0, file.Path));
            int[] sizes = [.. changes.Files.Select(file => file.Added + file.Removed)];
            Assert.Equal(sizes.OrderDescending(), sizes);

            string text = Text(new GitHistory("shop", "main", MadeUpRepository.ChangesOf).Show(Noon, [commit]));
            foreach (ChangedFile file in changes.Files) Assert.Equal(2, text.Split('\n').Count(line => line.Trim('│', ' ').StartsWith(file.Path, StringComparison.Ordinal))); // in the list and above its lines
            Assert.DoesNotContain("@@", text);
        }
    }

    private static string Text(GitHistory history)
    {
        history.Open();
        return new Place(history.Draw(120, 200)).Height(200).ToText(120);
    }

    private static string Shown(Changes changes) => Text(new GitHistory("shop", "main", _ => changes).Show(Noon, [new Commit("a1b2c3d", Noon, "Ann", "fix: all")]));

    [Fact]
    public void Files_without_lines_stand_only_in_the_list()
    {
        string text = Shown(new Changes([new("a.txt", 1, 1), new("logo.png", 0, 0), new("new name.txt", 0, 0)],
        [
            "diff --git a/logo.png b/logo.png", "index 1..2 100644", "Binary files a/logo.png and b/logo.png differ",
            "diff --git a/old name.txt b/new name.txt", "similarity index 100%", "rename from old name.txt", "rename to new name.txt",
            "diff --git a/a.txt b/a.txt", "index 1..2 100644", "--- a/a.txt", "+++ b/a.txt", "@@ -1 +1 @@", "-one", "+two",
        ]));
        Assert.Contains("logo.png", text);
        Assert.Contains("new name.txt", text);
        Assert.DoesNotContain("No changes", text);
        Assert.Contains("1 - one", text);
        Assert.Contains("1 + two", text);
    }

    [Fact]
    public void A_commit_can_be_without_a_change()
    {
        string text = Shown(new Changes([], []));
        Assert.Contains("fix: all", text);
        Assert.DoesNotContain("No changes", text);
    }

    /// <summary>The picture is drawn many times a second, and the pane beside the list has room for some lines only.</summary>
    [Fact]
    public void A_very_large_commit_is_drawn_quickly()
    {
        var large = new Changes([.. Enumerable.Range(0, 500).Select(i => new ChangedFile($"src/File{i}.cs", 8, 0))],
            [.. Enumerable.Range(0, 500).SelectMany(i => (string[])[$"diff --git a/src/File{i}.cs b/src/File{i}.cs", "--- /dev/null", $"+++ b/src/File{i}.cs", "@@ -0,0 +1,8 @@", .. Enumerable.Repeat("+    int number = 1; // a line", 8)])]);
        int asked = 0;
        GitHistory history = new GitHistory("shop", "main", _ => ++asked > 0 ? large : large).Show(Noon, [new Commit("a1b2c3d", Noon, "Ann", "feat: everything")]);
        string text = new Place(history.Draw(Wide, Rows)).Height(Rows).ToText(Wide);
        Assert.Contains("… and 494 more", text);
        TimeSpan before = Environment.CpuUsage.TotalTime; // not a clock at the wall: a busy computer lets a test wait
        for (int i = 0; i < 20; i++) new Place(history.Draw(Wide, Rows)).Height(Rows).ToText(Wide);
        Assert.InRange((Environment.CpuUsage.TotalTime - before).TotalSeconds, 0, 1.5); // with all of its lines it would be three seconds
        Assert.Equal(1, asked); // git is asked once and not for every picture
    }
}
