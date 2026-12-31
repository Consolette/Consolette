using System.Text.RegularExpressions;
using Consolette.Playground.Dashboards;
using Consolette.Rendering;
using Consolette.Showcase.Dashboards;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// The dashboards: they fit in every window, go on by themselves and take keys. Their numbers are made up, so every computer shows the same
/// picture.
/// </summary>
public sealed partial class DashboardTests
{
    [GeneratedRegex(@"\d\d:\d\d:\d\d")] private static partial Regex Time();

    private static readonly DateTime Noon = new(2026, 12, 30, 12, 0, 0);

    public static TheoryData<string> Names => [.. LiveDashboard.All.Select(info => info.Name)];

    private static LiveDashboard Start(string name) => LiveDashboard.Find(name)!.Start();

    private static string Text(UiComponent picture, int width, int height) => new Place(picture).Height(height).ToText(width).TrimEnd();

    private static string Text(LiveDashboard live, int width, int height) => Text(live.DrawWithKeys(width, height), width, height);

    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    private static void Type(LiveDashboard live, string text)
    {
        foreach (char letter in text) Assert.True(live.Press(new ConsoleKeyInfo(letter, ConsoleKey.None, false, false, false)));
    }

    // ------------------------------------------------------------------ every window

    /// <summary>Draws into a larger window: nothing may be outside of its place.</summary>
    private static void Fits(string name, UiComponent picture, int width, int height)
    {
        var buffer = ScreenBuffer.Create(width + 2, height + 2);
        picture.RenderComponent(buffer, 1, 1, width, height);
        bool isEmpty = true;
        for (int y = 0; y < buffer.Height; y++)
        {
            for (int x = 0; x < buffer.Width; x++)
            {
                bool inside = x >= 1 && x <= width && y >= 1 && y <= height, blank = buffer.ReadCell(x, y).IsEmpty;
                Assert.True(inside || blank, $"{name} at {width} x {height} draws outside, at {x - 1},{y - 1}");
                isEmpty &= blank;
            }
        }

        Assert.False(isEmpty, $"{name} at {width} x {height} is empty");
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void It_fits_in_every_window(string name)
    {
        LiveDashboard live = Start(name);
        for (int width = 1; width <= 200; width++) Fits(name, live.DrawWithKeys(width, 34), width, 34);
        foreach (int width in new[] { 1, 9, 30, 44, 72, 100, 200 })
            foreach (int height in new[] { 1, 2, 3, 5, 8, 12, 16, 24, 32, 50, 90 }) Fits(name, live.DrawWithKeys(width, height), width, height);
    }

    [Fact]
    public void A_wide_window_shows_everything() => Assert.Equal("""
             london-1  12 cores, up 6 days 4 hours                 ● live  14:32:54
            ╭─ Processor 78% ────────────────────────╮╭─ Cores ────────────────────╮
            │ 100% ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈▁▁┈┈ ││ 1  ▓▓▓▓▓▓▓▓▓▓██▓▓▓▓▓▓  60% │
            │      │▂▁ ▁▁  ▄▆▄▁               ▂▆███▇ ││ 4  ▒▒▒▒▒▒▒▒▒▒▓▓▓▓▓▓▓▓  72% │
            │      │██▇██▇█████▆▅▃▃▄▅▅▃▃▃▂▃▅▆▇██████ ││ 7  ▒▒▒▒▒▒▓▓▓▓████████  92% │
            │   0% └──────────────────────────────── ││ 10 ▓▓▓▓▓▓▓▓██████████  89% │
            ╰────────────────────────────────────────╯╰────────────────────────────╯
            ╭─ Processes ──────────────────────────────────────────────────────────╮
            │   Name      Load ▼                    %    Memory    Threads    Id   │
            │ ❯ shop-web  ━━━━━━━━━━━━━━━━━━━━━  20.4    1.9 GB         48   812 ┃ │
            │   database  ━━━━━━━━━━━━━━━━┄┄┄┄┄  16.3    6.2 GB         37   949 ┃ │
            │   search    ━━━━━━━━┄┄┄┄┄┄┄┄┄┄┄┄┄   8.7    3.1 GB         22  1086 ┃ │
            │   worker    ━━━━━┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄   5.3    800 MB         12  1223 ┃ │
            │   browser   ━━━━┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄   4.5    2.8 GB         63  1497 │ │
            │   backup    ━━━━┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄   4.5    200 MB          4  1634 │ │
            │   proxy     ━━━━┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄   4.1    300 MB         16  1771 │ │
            │   editor    ━━━┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄   3.5    1.2 GB         41  1908 │ │
            │  1 of 16  sorted by Load ▼                                           │
            ╰──────────────────────────────────────────────────────────────────────╯
             ↑↓ move   ←→ column   s sort   / find   p pause
            """, Text(Start("monitor"), 72, 20));

    [Fact]
    public void A_phone_shows_the_most_important_parts() => Assert.Equal("""
             london-1                  ● live  14:32:54
            ╭─ Processor 78% ──────────────────────────╮
            │ 100% ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈▁▁┈┈ │
            │      │  ▂▁ ▁▁  ▄▆▄▁               ▂▆███▇ │
            │      │████▇██▇█████▆▅▃▃▄▅▅▃▃▃▂▃▅▆▇██████ │
            │   0% └────────────────────────────────── │
            ╰──────────────────────────────────────────╯
            ╭─ Processes ──────────────────────────────╮
            │   Name      Load ▼                   %   │
            │ ❯ shop-web  ━━━━━━━━━━━━━━━━━━━━  20.4 ┃ │
            │   database  ━━━━━━━━━━━━━━━┄┄┄┄┄  16.3 │ │
            │  1 of 16  3 of 6 columns                 │
            ╰──────────────────────────────────────────╯
             ↑↓ move  ←→ column  s sort  / find …
            """, Text(Start("monitor"), 44, 14));

    [Fact]
    public void A_history_shows_the_files_of_the_commit_on_which_the_user_is()
    {
        LiveDashboard live = Start("commits");
        live.Press(Key(ConsoleKey.DownArrow));
        live.Press(Key(ConsoleKey.DownArrow));
        Assert.Equal("""
             shop  main, 688 commits by 6 people                                                         ● live  14:32:07
            ╭─ History ──────────────────────────────────────────────────────╮╭─ e40a07a ────────────────────────────────╮
            │   Title                                     Author      When   ││ fix(search): find words with accents     │
            │   feat(cart): keep the cart after signing…  Grace        1 h ┃ ││ Oliver, Wednesday 30 December 2026,      │
            │   feat(products): compare up to four prod…  Ann          3 h │ ││ 10:52                                    │
            │ ❯ fix(search): find words with accents      Oliver       3 h │ ││                                          │
            │   feat(search): suggest words while typing  Grace        4 h │ ││ tests/Shop.Tests/S…   +71   −5  ━━━━┄┄┄┄ │
            │   refactor(orders): one class for every s…  Ann         23 h │ ││ docs/SEARCH.md        +51   −1  ━━━┄┄┄┄┄ │
            │   perf(database): ask once and not for ev…  Ann          1 d │ ││ src/Shop.Web/Pages…   +23  −20  ━━┄┄┄┄┄┄ │
            │  3 of 688                                                      ││ … 2 more rows                            │
            ╰────────────────────────────────────────────────────────────────╯╰──────────────────────────────────────────╯
             ↑↓ move   / find
            """, Text(live, 110, 12));
    }

    [Fact]
    public void Traffic_shows_the_requests_of_two_minutes() => Assert.Equal("""
             shop.example.com  4,386 requests in 2 minutes         ● live  14:34:30
            ╭─ Requests a second ──────────────────────╮╭─ Answer time ────────────╮
            │    │            ▁                        ││ 120 ms ▒▒▓▓▓▓▓▓▒▒▒▒▓▓▒▒  │
            │ 50 ┤┈┈┈┈┈┈┈┈▁▁▃██▅┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈▅█▅▂ ││ 60 ms  ▓▓▒▒▓▓▓▓▓▓▓▓▓▓▒▒  │
            │    │   ▄▆▄▃▆███████▆▃            ▂▄█████ ││ 30 ms  ▒▒▒▒▒▒▓▓████▓▓▓▓  │
            │ 25 ┤▄▆████████████████▅▃▅▇▅▅▆▅▁▁▅███████ ││ 15 ms  ▒▒░░░░░░▒▒▓▓▒▒▓▓  │
            │    │████████████████████████████████████ ││ 8 ms   ░░░░░░░░░░▒▒░░░░  │
            │  0 └──────────────────────────────────── ││ 4 ms   ░░░░░░░░░░░░░░░░  │
            ╰──────────────────────────────────────────╯╰──────────────────────────╯
            ╭─ Pages ──────────────────╮╭─ Last requests ──────────────────────────╮
            │ /        █████████ 1,196 ││ 14:34:29  GET  /about           200   14 │
            │ /produc… ███▌ 457        ││ 14:34:29  GET  /                200   65 │
            │ /produc… ██▌ 332         ││ 14:34:29  GET  /orders          200  224 │
            │ /cart    ██▎ 306         ││ 14:34:29  GET  /help            500  102 │
            │ /search… ██▏ 275         ││ 14:34:29  GET  /products        200   24 │
            │ /produc… █▉ 254          ││ 14:34:29  GET  /products        200   16 │
            │ /login   █▉ 246          ││ 14:34:29  GET  /                200   18 │
            │ /orders  █▊ 239          ││ 14:34:29  GET  /products/table  304   13 │
            │ /produc… █▋ 211          ││ 14:34:29  GET  /products/lamp   200   49 │
            │ /help    █▌ 206          ││ 14:34:29  GET  /login           302   40 │
            ╰──────────────────────────╯╰──────────────────────────────────────────╯
             p pause
            """, Text(Start("traffic"), 72, 22));

    [Fact]
    public void A_narrow_window_has_a_line_for_every_service() => Assert.Equal("""
             9 services                ● live  14:32:06
            ╭─ Services ───────────────────────────────╮
            │ ● Shop      ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮      95 ms │
            │ ● Payments  ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮     133 ms │
            │ ● Search    ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮      42 ms │
            │ ● Mail      ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮     214 ms │
            │ ● Pictures  ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮      20 ms │
            │ ● Accounts  ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮      72 ms │
            │ ● Reports   ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮     476 ms │
            │ ● Help      ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮      37 ms │
            │ ● Status    ▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮▮      18 ms │
            ╰──────────────────────────────────────────╯

             p pause
            """, Text(Start("uptime"), 44, 14));

    // ------------------------------------------------------------------ time and keys

    /// <summary>Only the clock and what has happened in the meantime are not the same after one period.</summary>
    [Theory]
    [InlineData("monitor", 100, 40)]
    [InlineData("commits", 100, 40)]
    [InlineData("traffic", 100, 40)]
    [InlineData("uptime", 44, 14)]
    public void It_goes_on_and_begins_again_without_a_jump(string name, int width, int height)
    {
        LiveDashboard live = Start(name);
        List<string> pictures = [];
        for (int i = 0; i <= LiveDashboard.Period; i++, live.Next()) pictures.Add(live.DrawWithKeys(width, height).ToHtml(width));
        Assert.All(pictures.Zip(pictures.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.Equal(Time().Replace(pictures[0], ""), Time().Replace(pictures[^1], ""));
    }

    /// <summary>A column that gets wider for a larger number would push everything beside it to the side. It has the room from the beginning.</summary>
    [Theory]
    [InlineData("monitor", 124)]
    [InlineData("monitor", 44)]
    [InlineData("traffic", 80)]
    [InlineData("uptime", 80)]
    public void Nothing_moves_to_the_side_while_it_goes_on(string name, int width)
    {
        LiveDashboard seen = Start(name);
        for (int moment = 0; moment < LiveDashboard.Period; moment++, seen.Next())
        {
            LiveDashboard opened = Start(name); // it knows nothing about the pictures before
            for (int i = 0; i < moment; i++) opened.Next();
            Assert.Equal(Text(opened, width, 34), Text(seen, width, 34));
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Two_of_them_have_nothing_in_common(string name)
    {
        LiveDashboard one = Start(name), other = Start(name);
        string before = Text(other, 100, 40);
        for (int i = 0; i < 5; i++) one.Next();
        one.Press(Key(ConsoleKey.DownArrow));
        Assert.Equal(before, Text(other, 100, 40));
        Assert.NotEqual(before, Text(one, 100, 40));
    }

    [Fact]
    public void The_processes_move_sort_and_are_found()
    {
        LiveDashboard live = Start("monitor");
        Assert.Contains("❯ shop-web", Text(live, 80, 24));
        Assert.True(live.Press(Key(ConsoleKey.DownArrow)));
        Assert.Contains("❯ database", Text(live, 80, 24));

        live.Press(Key(ConsoleKey.LeftArrow));
        Type(live, "s");
        Assert.Contains("Name ▲", Text(live, 80, 24));
        live.Next(); // the order stays when new numbers come
        Assert.Contains("Name ▲", Text(live, 80, 24));

        Assert.False(live.IsTyping);
        Type(live, "/wor");
        Assert.True(live.IsTyping);
        string found = Text(live, 80, 24);
        Assert.Contains("/wor   2 of 16", found);
        Assert.DoesNotContain("database", found);
        live.Press(Key(ConsoleKey.Escape));
        Assert.False(live.IsTyping);
        Assert.Contains("❯ worker", Text(live, 80, 24)); // the user stays where the search has led
        Assert.Contains("15 of 16  sorted by Name ▲", Text(live, 80, 24));
    }

    [Theory]
    [InlineData("monitor")]
    [InlineData("traffic")]
    [InlineData("uptime")]
    public void It_stands_still_until_the_user_wants_more(string name)
    {
        LiveDashboard live = Start(name);
        string before = Text(live, 100, 40);
        Type(live, "p");
        string paused = Text(live, 100, 40);
        Assert.Equal(before.Replace("  ● live  ", "● paused  "), paused);
        for (int i = 0; i < 3; i++) live.Next();
        Assert.Equal(paused, Text(live, 100, 40));
        Type(live, "p");
        live.Next();
        Assert.Contains("● live", Text(live, 100, 40));
        Assert.NotEqual(before, Text(live, 100, 40));
    }

    [Fact]
    public void A_letter_of_a_search_is_no_command()
    {
        LiveDashboard live = Start("monitor");
        Type(live, "/p");
        string text = Text(live, 80, 24);
        Assert.Contains("/p   3 of 16", text);
        Assert.Contains("● live", text);
    }

    [Fact]
    public void Keys_without_a_meaning_do_nothing()
    {
        foreach (DashboardInfo info in LiveDashboard.All)
        {
            LiveDashboard live = info.Start();
            string before = Text(live, 100, 40);
            Assert.False(live.Press(Key(ConsoleKey.F5)), info.Name);
            if (info.Name is "traffic" or "uptime") Assert.False(live.Press(Key(ConsoleKey.DownArrow)), info.Name);
            Assert.Equal(before, Text(live, 100, 40));
        }

        Assert.Null(LiveDashboard.Find("nothing"));
        Assert.Same(LiveDashboard.All[0], LiveDashboard.Find("MONITOR"));
    }

    // ------------------------------------------------------------------ unusual numbers

    private static ComputerMoment Moment(double[] cores, Room[] memory, Room[] disks, params ProcessRow[] processes) => new(Noon, cores, memory, disks, 0, 0, processes);

    [Fact]
    public void A_computer_can_tell_less_or_more_than_usual()
    {
        Room memory = new("Used", 8e9, 16e9);
        ComputerMoment[] moments =
        [
            Moment([], [memory], []), // a system that tells almost nothing
            Moment([100], [memory], [new("/", 0, 0)], new ProcessRow("a very long name of a process 語", 1, 1, 1, 100)),
            Moment([.. Enumerable.Range(0, 128).Select(i => i * 0.8)], [memory, memory, memory, memory], [.. Enumerable.Range(0, 12).Select(i => new Room($"disk {i}", i * 1e12, 12e12))],
                [.. Enumerable.Range(0, 900).Select(i => new ProcessRow($"process {i}", i, i, i * 1e6, i / 9.0))]),
        ];
        foreach (ComputerMoment moment in moments)
        {
            SystemMonitor monitor = new SystemMonitor("a computer with a long name", "about it").Show(moment);
            foreach (int width in new[] { 1, 20, 44, 72, 124, 200 })
                foreach (int height in new[] { 1, 12, 34, 60 }) Fits($"{moment.Cores.Count} cores", monitor.Draw(width, height), width, height);
        }

        string text = Text(new SystemMonitor("one", "").Show(moments[0]).Draw(100, 30), 100, 30);
        Assert.Contains("Processor 0%", text);
        Assert.DoesNotContain("Cores", text); // no area without something in it
        Assert.Contains("Cores", Text(new SystemMonitor("one", "").Show(moments[1]).Draw(100, 30), 100, 30));
    }

    [Fact]
    public void The_same_moment_counts_once()
    {
        ComputerMoment quiet = Moment([0, 0], [new("Used", 1, 2)], []), busy = Moment([100, 50], [new("Used", 1, 2)], []);
        var once = new SystemMonitor("one", "").Show(quiet).Show(busy);
        var often = new SystemMonitor("one", "").Show(quiet).Show(busy).Show(busy).Show(busy); // a key draws the picture again
        Assert.Contains("Processor 75%", Text(once.Draw(80, 24), 80, 24));
        Assert.Equal(Text(once.Draw(80, 24), 80, 24), Text(often.Draw(80, 24), 80, 24));
    }

    private static string History(params Commit[] commits) =>
        Text(new GitHistory("shop", "main", _ => []).Show(Noon, commits).Draw(110, 40), 110, 40);

    [Fact]
    public void A_history_can_be_empty_short_or_strange()
    {
        Assert.Contains("0 commits", History());
        Assert.Contains("1 commits by 1 person ", History(new Commit("a1b2c3d", Noon, "Ann", "Begin")));
        string text = History(
            new Commit("a000000", Noon.AddSeconds(5), "Ann", "feat!: a clock that is ahead"),
            new Commit("a000001", Noon.AddMinutes(-7), "Ann", "Fix the clock"),
            new Commit("a000002", Noon.AddHours(-23), "語の人", "語 " + new string('x', 200)),
            new Commit("a000003", Noon.AddDays(-3), "Evan", "fix(clock): summer time"),
            new Commit("a000004", Noon.AddDays(-70), "Evan", ""),
            new Commit("a000005", Noon.AddDays(-800), "Evan", "first"));
        foreach (string ago in new[] { " now ", " 7 min ", " 23 h ", " 3 d ", " 2 mo ", " 2 y " }) Assert.Contains(ago, text);
        Assert.Contains("Wednesday 30 December 2026, 12:00", text);
    }

    [Theory]
    [InlineData("feat(table): group rows", "feat")]
    [InlineData("fix!: the clock", "fix")]
    [InlineData("Fix the clock", "fix")]
    [InlineData("docs: a guide", "docs")]
    [InlineData("", "")]
    public void The_kind_of_a_commit_is_its_first_word(string title, string kind) => Assert.Equal(kind, new Commit("a", Noon, "Ann", title).Kind);

    private static WebRequest Request(double secondsAgo, int answer = 200, double time = 20, string page = "/") => new(Noon.AddSeconds(-secondsAgo), "GET", page, answer, time, "10.0.0.7");

    [Fact]
    public void Requests_come_and_go_and_none_is_lost_in_a_pause()
    {
        WebTraffic traffic = new WebTraffic("shop").Show(Noon, []);
        foreach (int height in new[] { 1, 12, 34 }) Fits("no requests", traffic.Draw(100, height), 100, height);
        Assert.Contains("0 requests in 2 minutes", Text(traffic.Draw(100, 30), 100, 30));

        traffic.Show(Noon, [Request(200), Request(119), Request(1, 500, 90_000, "/slow"), Request(-3)]); // too old, just in time, very slow, from a clock that is ahead
        string text = Text(traffic.Draw(100, 30), 100, 30);
        Assert.Contains("3 requests in 2 minutes", text);
        Assert.Contains("/slow", text);
        Assert.Contains("90000", text);

        traffic.Pause();
        traffic.Show(Noon, [Request(1, page: "/in-the-pause")]);
        Assert.DoesNotContain("/in-the-pause", Text(traffic.Draw(100, 30), 100, 30));
        traffic.Pause();
        traffic.Show(Noon.AddSeconds(1), []);
        Assert.Contains("/in-the-pause", Text(traffic.Draw(100, 30), 100, 30));
        traffic.Show(Noon.AddMinutes(10), []);
        Assert.Contains("0 requests in 2 minutes", Text(traffic.Draw(100, 30), 100, 30));
    }

    /// <summary>With <c>--serve</c> other people see the pages, and what runs on this computer is not for them.</summary>
    [Fact]
    public void Guests_do_not_see_this_computer()
    {
        string Opened(string name)
        {
            Pages.Renew();
            var page = (DashboardPage)Pages.Find(name)!;
            page.Open();
            return Text(page.Draw(100, 30), 100, 30);
        }

        Assert.Contains(ThisComputer.Name, Opened("monitor"));
        DashboardPage.ShowsThisComputer = false;
        try
        {
            Assert.Contains("london-1", Opened("monitor"));
            Assert.Contains("shop  main, 6", Opened("commits"));
        }
        finally
        {
            DashboardPage.ShowsThisComputer = true;
        }
    }

    private static Answer Answers(int second, double time = 20) => new(Noon.AddSeconds(second), time);

    private static Answer Silent(int second) => new(Noon.AddSeconds(second), 5000, "no answer after 5 seconds");

    [Fact]
    public void Uptime_says_who_does_not_answer_and_what_happened()
    {
        Uptime uptime = new Uptime([new("Shop", "shop.example.com"), new("Mail", "mail.example.com")]).Show([Answers(0), Answers(0)]);
        string text = Text(uptime.Draw(100, 30), 100, 30);
        Assert.Contains("2 services  asked 1 time ", text);
        Assert.Contains("Everything answers.", text);

        uptime.Show([Answers(5), Silent(5)]).Show([Answers(10), Silent(10)]);
        text = Text(uptime.Draw(100, 30), 100, 30);
        Assert.Contains("Mail does not answer.", text);
        Assert.Contains("12:00:05 ● Mail: no answer after 5 seconds", text);
        Assert.DoesNotContain("12:00:10 ●", text); // it is still the same trouble
        Assert.Contains("33.3 %", text);

        uptime.Show([Silent(15), Silent(15)]);
        Assert.Contains("Shop, Mail do not answer.", Text(uptime.Draw(100, 30), 100, 30));

        uptime.Show([Answers(20), Answers(20, 900)]).Show([]); // the last one has no news
        text = Text(uptime.Draw(100, 30), 100, 30);
        Assert.Contains("Everything answers.", text);
        Assert.Contains("12:00:20 ● Mail answers again", text);
        Assert.Contains("asked 5 times", text);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(40)]
    public void Uptime_shows_one_service_or_very_many(int count)
    {
        Service[] services = [.. Enumerable.Range(1, count).Select(i => new Service($"Service with a long name {i}", $"service-{i}.example.com"))];
        var uptime = new Uptime(services);
        for (int i = 0; i < 1100; i++) uptime.Show([.. services.Select(_ => i % 50 == 0 ? Silent(i) : Answers(i, i))]);
        foreach (int width in new[] { 1, 20, 44, 72, 124, 200 })
            foreach (int height in new[] { 1, 12, 34, 60 }) Fits($"{count} services", uptime.Draw(width, height), width, height);
    }
}
