using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The table on the whole window: UI.Browse, UI.Pick, UI.PickMany and their builders.</summary>
public sealed class DataGridTests
{
    private sealed record Server(string Name, string Region, double Load, int? Users, bool Online);

    private static readonly Server[] Servers =
    [
        new("srv-1", "London", 41.5, 12, true), new("srv-10", "Leeds", 7, null, true),
        new("srv-2", "London", 93.25, 1480, false), new("Ålesund", "Wien", 55, 3, true),
    ];

    private static readonly Server[] Many = [.. Enumerable.Range(1, 500).Select(i => new Server($"srv-{i}", i % 3 == 0 ? "London" : "Leeds", i * 7 % 100, i, i % 2 == 0))];

    /// <summary>The still picture, without the spaces at the end of the rows.</summary>
    private static string Text(UiComponent component, int width = 60) =>
        string.Join("\n", component.ToText(width).Split('\n').Select(line => line.TrimEnd()));

    private static void Still(string expected, UiComponent component, int width = 60) => Assert.Equal(expected.Replace("\r\n", "\n"), Text(component, width));

    private static DataGrid<Server> Grid() => new("Server", Servers);

    private static string Names(IEnumerable<Server> servers) => string.Join(" ", servers.Select(s => s.Name));

    /// <summary>The window while a grid is asked, after these keys.</summary>
    private static string Window(Action ask, Action<UiKeys> press, int width = 80, int height = 12)
    {
        string seen = string.Empty;
        UI.Test(() => Assert.Throws<OperationCanceledException>(ask), keys =>
        {
            press(keys);
            keys.Look(window => seen = window.Text).Press(ConsoleKey.C, with: ConsoleModifiers.Control);
        }, width, height);
        return string.Join("\n", seen.Split('\n').Select(line => line.TrimEnd()));
    }

    private static void WindowIs(string expected, Action ask, Action<UiKeys> press, int width, int height) =>
        Assert.Equal(expected.Replace("\r\n", "\n"), Window(ask, press, width, height));

    // ------------------------------------------------------------------ pictures

    [Fact]
    public void It_shows_the_columns_of_the_type_like_a_table() => Still("""
        ? Server
          Name     Region      Load    Users  Online
          ────────────────────────────────────────────
        ❯ srv-1    London     41.50       12  ✓
          srv-10   Leeds       7.00        –  ✓
          srv-2    London     93.25     1480  ✗
          Ålesund  Wien       55.00        3  ✓
        1 of 4    Enter take   Esc cancel   type to filter   Ctrl+S sort by Name
        """, Grid(), 80);

    [Fact]
    public void The_order_and_the_filter_can_be_set_before() => Still("""
        ? Server
          Name     Region    ▼ Load    Users  Online
          ────────────────────────────────────────────
        ❯ srv-2    London     93.25     1480  ✗
          srv-1    London     41.50       12  ✓
        1 of 2 from 4  sorted by Load ▼  filter: lon    Enter take   Esc show all
        """, Grid().SortByDescending("Load").Filter("lon"), 80);

    [Fact]
    public void A_grid_to_choose_rows_has_check_marks() => Still("""
        ? Server
            Name     Region      Load    Users  Online
            ────────────────────────────────────────────
        ❯ ■ srv-1    London     41.50       12  ✓
          □ srv-10   Leeds       7.00        –  ✓
          ■ srv-2    London     93.25     1480  ✗
          □ Ålesund  Wien       55.00        3  ✓
        2 chosen  1 of 4    Space choose   Enter done   Esc cancel   type to filter
        """, new MultiDataGrid<Server>("Server", Servers).Preselect(s => s.Region == "London"), 80);

    [Fact]
    public void A_look_with_a_frame_keeps_the_marks_outside() => Still("""
            ╭─────────┬────────┬────────╮
            │ Name    │ Region │   Load │
            ├─────────┼────────┼────────┤
        ❯ □ │ srv-1   │ London │ 41.5 % │
          □ │ srv-10  │ Leeds  │  7.0 % │
          □ │ srv-2   │ London │ 93.3 % │
          □ │ Ålesund │ Wien   │ 55.0 % │
            ╰─────────┴────────┴────────╯
        0 chosen  1 of 4    Space choose   Enter done
        """, new MultiDataGrid<Server>(Servers).Column("Name", s => s.Name).Column("Region", s => s.Region, c => c.Width(6))
            .Column("Load", s => s.Load, c => c.Format("0.0 '%'")).Style(TableStyles.Rounded), 50);

    [Fact]
    public void Ascii_looks_are_ascii()
    {
        string text = new MultiDataGrid<Server>("Server", [Servers[0], Servers[2]]).Style(TableStyles.Ascii).SortBy("Load").Details(s => new KeyValueList().Add("Name", s.Name)).ToText(100);
        Assert.All(text.Where(c => c != '\n'), c => Assert.InRange(c, ' ', '~'));
        Assert.Contains("> [ ] | srv-1", text);

        // The look of a list gives the marks: the pointer, the check marks and the color of the row.
        SelectStyle[] looks = [SelectStyles.Pointer, SelectStyles.Bar, SelectStyles.Filled, SelectStyles.Soft, SelectStyles.Radio, SelectStyles.Inline, SelectStyles.Ascii];
        Assert.Equal(looks.Length, looks.Select(style => Shown.Cells(new MultiDataGrid<Server>(Servers).Style(style))).Distinct().Count());
    }

    [Fact]
    public void Every_look_of_a_table_works()
    {
        foreach (TableStyle style in TableStyles.All)
        {
            string text = new MultiDataGrid<Server>(Many).Style(style).Press(ConsoleKey.DownArrow).ToText(80);
            string[] rows = [.. text.Split('\n').Where(row => row.Contains("srv-"))];
            Assert.Equal(10, rows.Length);
            Assert.Single(rows, row => row.StartsWith(style.Ascii ? "> " : "❯ ", StringComparison.Ordinal) && row.Contains("srv-2 "));
            foreach (int width in new[] { 1, 2, 5, 9, 14, 23, 24, 40, 200 })
            {
                var grid = new MultiDataGrid<Server>("Server", Many).Style(style);
                var buffer = ScreenBuffer.Create(width, 30);
                Assert.Equal(30, grid.RenderComponent(buffer, 0, 0, width, 30)); // it fills the area
            }
        }
    }

    [Fact]
    public void Stripes_move_with_the_rows()
    {
        UiColor BackOf(DataGrid<Server> grid, string name)
        {
            var buffer = ScreenBuffer.Create(80, 14);
            grid.RenderComponent(buffer, 0, 0, 80, 14);
            int row = Enumerable.Range(0, 14).First(y => Shown.Row(buffer, y).Contains(name + " "));
            return buffer.ReadCell(4, row).Style.Background;
        }

        DataGrid<Server> grid = new DataGrid<Server>(Many).Style(TableStyles.Zebra);
        UiColor before = BackOf(grid, "srv-8"), other = BackOf(grid, "srv-7");
        Assert.NotEqual(before, other);
        for (int i = 0; i < 12; i++) grid.Press(ConsoleKey.DownArrow);
        Assert.Equal(before, BackOf(grid, "srv-8"));
        Assert.Equal(other, BackOf(grid, "srv-7"));
    }

    [Fact]
    public void No_data_and_no_match_say_so()
    {
        Still("""
              Name    Region    Load    Users    Online
              ───────────────────────────────────────────
              (no data)
            Enter take   Esc cancel   type to filter   ? all keys
            """, new DataGrid<Server>([]));
        Assert.Contains("  Nothing matches \"xyz\"\n0 of 4  filter: xyz    Enter take   Esc show all", Text(Grid().Filter("xyz")));
    }

    [Fact]
    public void Texts_numbers_and_types_without_properties_have_one_column()
    {
        Still("""
              Value
              ───────
            ❯ one
              two
            1 of 2    Enter take   Esc cancel   type to filter
            """, new DataGrid<string>(["one", "two"]));
        Assert.Contains("❯       7", Text(new DataGrid<int>([7, 12])));
        Assert.Contains("Value", Table.From(["one", "two"]).ToText()); // a table shows the texts too, not only how long they are
        Assert.Contains("❯ 2026-01-02", Text(new DataGrid<DateOnly>([new(2026, 1, 2)])));
        Assert.Contains("❯ System.Object", Text(new DataGrid<object>([new()])));
    }

    [Fact]
    public void Wide_characters_new_lines_and_long_texts_stay_in_one_row()
    {
        Server[] odd = [new("日本語のサーバー", "東京", 1, 2, true), new("a very long name of a server that goes on and on", "x\ny", double.NaN, int.MaxValue, false)];
        Still("""
              Name                 Region      Load
              ─────────────────────────────────────
            ❯ 日本語のサーバー     東京         1.0
              a very long name o…  x y          NaN
            1 of 2  3 of 5 columns    Enter take   Esc cancel
            """, new DataGrid<Server>(odd), 50);
        for (int width = 1; width < 60; width++) Assert.True(RowKitWidth(new DataGrid<Server>(odd), width) <= width);
    }

    private static int RowKitWidth(UiComponent component, int width) => component.Measure(width).Width;

    [Fact]
    public void A_text_with_line_breaks_keeps_its_words_apart()
    {
        // The column is as wide as the whole text, also when no other text is as long.
        foreach (Func<string, object> look in (Func<string, object>[])[text => text, text => UI.Line().Accent(text)])
        {
            Still("""
                  Text          Next
                  ────────────────────
                ❯ first second  x
                1 of 1    Enter take   Esc cancel   type to filter   Ctrl+S sort by Text
                """, new DataGrid<string>(["first\nsecond"]).Column("Text", look).Column("Next", _ => "x"), 80);
        }
    }

    [Fact]
    public void A_component_in_a_cell_shows_its_first_row()
    {
        string text = Text(new DataGrid<Server>(Servers).Column("Name", s => s.Name)
            .Column("Load", s => s.Load, c => c.Show(s => new Gauge().Add("", s.Load))).Column("State", s => s.Online, c => c.Show(s => new Stack("up", "since May"))));
        Assert.Contains("▰", text);
        Assert.Contains("up", text);
        Assert.DoesNotContain("since May", text);
    }

    [Fact]
    public void Colors_say_something()
    {
        DataGrid<Server> grid = new DataGrid<Server>(Servers).Column("Name", s => s.Name).Column("Load", s => s.Load, c => c.ToneWhen(s => s.Load > 90, Tone.Error))
            .RowTone(s => !s.Online, Tone.Muted).Filter("srv");
        string ansi = grid.ToAnsi(60);
        UiTheme theme = UI.Theme;
        Assert.Contains(StyleSequence.For(new UiStyle().Color(theme.ErrorStyle.Foreground), ColorMode.TrueColor).Sequence[2..^1], ansi);
        Assert.Contains(StyleSequence.For(RowMarks(theme), ColorMode.TrueColor).Sequence[^12..], ansi); // the matches

        static UiStyle RowMarks(UiTheme theme) => new UiStyle().Color(theme.WarningStyle.Foreground);
    }

    // ------------------------------------------------------------------ the window

    [Fact]
    public void It_uses_the_whole_window_and_the_last_line_says_where_you_are() => WindowIs("""
        Servers
          Name     Region      Load    Users  Online
          ────────────────────────────────────────────
          srv-1    London     41.50       12  ✓
        ❯ srv-10   Leeds       7.00        –  ✓
          srv-2    London     93.25     1480  ✗
          Ålesund  Wien       55.00        3  ✓


         2 of 4    Enter details   q close   type to filter   Ctrl+S sort by Name
        """, () => UI.Browse("Servers", Servers), keys => keys.Down(), 80, 10);

    [Fact]
    public void A_low_window_loses_the_frame_then_the_line_then_the_header()
    {
        void Is(string expected, int height) => WindowIs(expected, () => new DataGrid<Server>("Server", Servers).Style(TableStyles.Rounded).Ask(), keys => keys.Down(), 50, height);

        Is("""
            ? Server
              Name     Region      Load    Users  Online
              ────────────────────────────────────────────
              srv-1    London     41.50       12  ✓        ┃
            ❯ srv-10   Leeds       7.00        –  ✓        ┃
              srv-2    London     93.25     1480  ✗        │
             2 of 4    Enter take   Esc cancel   ? all keys
            """, 7);
        Is("""
            ? Server
              Name     Region      Load    Users  Online
              srv-1    London     41.50       12  ✓        ┃
            ❯ srv-10   Leeds       7.00        –  ✓        │
             2 of 4    Enter take   Esc cancel   ? all keys
            """, 5);
        Is("""
            ? Server
              srv-1    London     41.50       12  ✓        ┃
            ❯ srv-10   Leeds       7.00        –  ✓        │
             2 of 4    Enter take   Esc cancel   ? all keys
            """, 4);
        Is("""
            ? Server
            ❯ srv-10   Leeds       7.00        –  ✓        ┃
            """, 2);
        Is("❯ srv-10   Leeds       7.00        –  ✓        ┃", 1);
    }

    [Fact]
    public void Every_size_of_a_window_works()
    {
        foreach (int width in new[] { 1, 3, 7, 8, 12, 20, 27, 28, 60 })
        {
            foreach (int height in new[] { 1, 2, 3, 5, 9, 30 })
            {
                UI.Test(() => Assert.False(new MultiDataGrid<Server>("Server", Many).Style(TableStyles.Rounded).Details(s => s.Name).TryAsk(out _)),
                    keys => keys.Down(3).Right(3).Press(ConsoleKey.S, with: ConsoleModifiers.Control).Type("lon").Tab().Press(ConsoleKey.D, with: ConsoleModifiers.Control).Press(ConsoleKey.F1).Up(2)
                        .Press(ConsoleKey.F1).Press(ConsoleKey.End).Up(3).Escape().Escape().Escape(), width, height);
                UI.Test(() => new MultiDataGrid<Server>("Server", Many).Filter(false).Style(TableStyles.Rounded).Details(s => s.Name).Ask(),
                    keys => keys.Down(3).Right(3).Type("s").Type("/lon").Enter().Space().Type("d?").Up(2).Type("?").Press(ConsoleKey.End).Up(3).Escape().Enter(), width, height);
            }
        }
    }

    [Fact]
    public void Columns_that_do_not_fit_come_with_the_arrows_and_the_first_one_stays()
    {
        WindowIs("""
              Name     Region      Load
              ─────────────────────────
            ❯ srv-1    London     41.50
              srv-10   Leeds       7.00
              srv-2    London     93.25
              Ålesund  Wien       55.00

             1 of 4    Enter details
            """, () => UI.Browse(Servers), keys => keys.Right(2), 30, 8);
        WindowIs("""
              Name       Users  Online
              ──────────────────────────
            ❯ srv-1         12  ✓
              srv-10         –  ✓
              srv-2       1480  ✗
              Ålesund        3  ✓

             1 of 4    Enter details
            """, () => UI.Browse(Servers), keys => keys.Right(9), 30, 8);
        Assert.Contains("Name     Region", Window(() => UI.Browse(Servers), keys => keys.Right(9).Left(9), 30, 8));
    }

    // ------------------------------------------------------------------ keys

    [Fact]
    public void Enter_takes_the_row()
    {
        Server? chosen = null;
        Recording shown = UI.Test(() => chosen = UI.Pick("Server", Servers), keys => keys.Down(2).Enter());
        Assert.Same(Servers[2], chosen);
        Assert.Equal("✓ Server  srv-2", shown.Text);
        Assert.NotNull(shown.FullScreen);
    }

    [Fact]
    public void The_arrows_and_the_page_keys_move()
    {
        void At(string name, params ConsoleKey[] keys)
        {
            var grid = new DataGrid<Server>(Many);
            foreach (ConsoleKey key in keys)
            {
                grid.Press(key);
                grid.RenderComponent(ScreenBuffer.Create(80, 23), 0, 0, 80, 23); // 20 rows of data
            }

            Assert.Equal(name, grid.CurrentItem!.Name);
        }

        At("srv-1", ConsoleKey.UpArrow);
        At("srv-3", ConsoleKey.DownArrow, ConsoleKey.DownArrow);
        At("srv-500", ConsoleKey.End, ConsoleKey.DownArrow);
        At("srv-1", ConsoleKey.End, ConsoleKey.Home);
        At("srv-39", ConsoleKey.Home, ConsoleKey.PageDown, ConsoleKey.PageDown);
        At("srv-20", ConsoleKey.Home, ConsoleKey.PageDown, ConsoleKey.PageDown, ConsoleKey.PageUp);
        At("srv-20", ConsoleKey.Home, ConsoleKey.Spacebar);
        At("srv-500", ConsoleKey.PageDown, ConsoleKey.End, ConsoleKey.PageDown);
    }

    [Fact]
    public void Control_s_sorts_up_then_down_then_not_at_all()
    {
        DataGrid<Server> grid = Grid();
        grid.Press(ConsoleKey.S, ConsoleModifiers.Control);
        Assert.Equal("Ålesund srv-1 srv-2 srv-10", Names(grid.VisibleItems)); // the numbers in a name count as numbers
        grid.Press(ConsoleKey.S, ConsoleModifiers.Control);
        Assert.Equal("srv-10 srv-2 srv-1 Ålesund", Names(grid.VisibleItems));
        grid.Press(ConsoleKey.S, ConsoleModifiers.Control);
        Assert.Equal("srv-1 srv-10 srv-2 Ålesund", Names(grid.VisibleItems));
        grid.Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).Press(ConsoleKey.S, ConsoleModifiers.Control);
        Assert.Equal("Ålesund srv-1 srv-2 srv-10", Names(grid.VisibleItems)); // nobody knows the users of srv-10: it comes last
        grid.Press(ConsoleKey.S, ConsoleModifiers.Control);
        Assert.Equal("srv-2 srv-1 Ålesund srv-10", Names(grid.VisibleItems)); // here too
    }

    [Fact]
    public void Enter_on_the_head_of_a_column_sorts()
    {
        Server? chosen = null;
        UI.Test(() => chosen = UI.Pick(Servers), keys => keys.Up().Right(2)
            .See("Enter sort by Load").Enter().See("▲ Load").Enter().See("▼ Load").Down().Enter());
        Assert.Equal("srv-2", chosen!.Name);
    }

    [Fact]
    public void Slash_filters_while_you_type()
    {
        Server? chosen = null;
        UI.Test(() => chosen = UI.Pick("Server", Servers), keys => keys
            .Type("/lon").See("/lon").See("2 of 4").Down().Type(" 93").See("1 of 4").Enter());
        Assert.Equal("srv-2", chosen!.Name);

        DataGrid<Server> grid = Grid().Type("/åle"); // accents do not matter
        Assert.Equal("Ålesund", Names(grid.VisibleItems));
        grid.Press(ConsoleKey.Backspace).Press(ConsoleKey.Backspace).Press(ConsoleKey.Backspace);
        Assert.Equal(4, grid.VisibleItems.Count);
        Assert.Equal("Ålesund", grid.CurrentItem!.Name); // the cursor stays on its row
    }

    [Fact]
    public void The_texts_are_searched_as_they_are_shown()
    {
        var grid = new DataGrid<Server>(Servers).Column("Name", s => s.Name).Column("Load", s => s.Load, c => c.Format("0.00 '%'"))
            .Column("State", s => s.Online, c => c.Show(s => s.Online ? UI.Line().Success("up") : UI.Line().Error("down")));
        Assert.Equal("srv-2", Names(grid.Filter("93.25").VisibleItems));
        Assert.Equal("srv-2", Names(grid.Filter("down").VisibleItems));
        Assert.Empty(grid.Filter("true").VisibleItems);
        Assert.Empty(grid.Filter("%up").VisibleItems); // a word stands in one cell
    }

    [Fact]
    public void Escape_goes_back_one_step_at_a_time()
    {
        bool answered = true;
        Recording shown = UI.Test(() => answered = new DataGrid<Server>("Server", Servers).TryAsk(out _), keys => keys
            .Type("?").See("── Keys").Escape().Type("/lon").Escape().See("1 of 4").Type("/lon").Escape().Up().See("sort by").Escape().Escape());
        Assert.False(answered);
        Assert.Equal("✗ Server  cancelled", shown.Text);
    }

    [Fact]
    public void Q_closes_and_is_a_letter_in_the_filter()
    {
        UI.Test(() => UI.Browse(Servers), keys => keys.Type("/q").See("0 of 4").Escape().Type("q"));
        UI.Test(() => new DataGrid<Server>(Servers).Filter(false).Browse(), keys => keys.Type("/q").See("0 of 4").Enter().See("filter: q").Type("q"));
        UI.Test(() => Assert.False(Grid().Filter(false).TryAsk(out _)), keys => keys.Type("q"));
        UI.Test(() => Assert.False(Grid().TryAsk(out _)), keys => keys.Type("q").See("0 of 4").Escape().See("1 of 4").Escape());
    }

    [Fact]
    public void Space_chooses_and_control_a_chooses_all_that_is_visible()
    {
        IReadOnlyList<Server> chosen = [];
        Recording shown = UI.Test(() => chosen = UI.PickMany("Servers", Servers), keys => keys
            .Down().Space().Type("/lon").Press(ConsoleKey.A, with: ConsoleModifiers.Control).See("3 chosen").Escape().Press(ConsoleKey.End).Space().Enter());
        Assert.Equal("srv-1 srv-10 srv-2 Ålesund", Names(chosen));
        Assert.Equal("✓ Servers  srv-1, srv-10, srv-2, Ålesund", shown.Text);
    }

    [Fact]
    public void At_least_and_at_most_so_many_rows()
    {
        IReadOnlyList<Server> chosen = [];
        UI.Test(() => chosen = new MultiDataGrid<Server>(Servers).Min(1).Max(2).Ask(), keys => keys
            .Enter().See("✗ Please choose at least one").Space().Down().Space().Down().Space().See("2 chosen, at most 2").Enter());
        Assert.Equal("srv-1 srv-10", Names(chosen));
        Shown.Is("✓ (nothing)", new MultiDataGrid<Server>(Servers).Press(ConsoleKey.Enter));
    }

    [Fact]
    public void Details_stand_beside_the_table_or_below_it()
    {
        static UiComponent About(Server s) => UI.Line($"{s.Name} stands in {s.Region}");

        string wide = Window(() => new DataGrid<Server>(Servers).Details(About).Ask(), keys => keys.Down(), 100, 12);
        Assert.Contains("Online     │ srv-10 stands in Leeds\n", wide);
        string narrow = Window(() => new DataGrid<Server>(Servers).Details(About).Ask(), keys => keys.Down(), 50, 14);
        Assert.Contains("── srv-10 ────────────────────────────────────────\nsrv-10 stands in Leeds\n 2 of 4", narrow);
        string low = Window(() => new DataGrid<Server>(Servers).Details(About).Ask(), keys => keys.Down(), 50, 9);
        Assert.DoesNotContain("stands in", low);
        Assert.DoesNotContain("stands in", Window(() => new DataGrid<Server>(Servers).Details(About).Ask(), keys => keys.Press(ConsoleKey.D, with: ConsoleModifiers.Control), 100, 12));
    }

    [Fact]
    public void Enter_shows_the_full_texts_while_browsing()
    {
        string text = Window(() => UI.Browse(Servers), keys => keys.Down(2).Enter(), 100, 12);
        Assert.Contains("│ Name ····· srv-2\n", text);
        Assert.Contains("│ Load ····· 93.25\n", text);
    }

    [Fact]
    public void Escape_closes_the_details_that_the_user_has_opened_and_then_the_table()
    {
        UI.Test(() => UI.Browse(Servers), keys => keys.Down(2).Enter().See("Name ····· srv-2").See("Esc back")
            .Escape().Look(window => Assert.DoesNotContain("····", window.Text)).Escape(), 100, 12);
        // The last step goes back first, so the filter is still there when it was typed before, and goes when it was typed later.
        UI.Test(() => UI.Browse(Servers), keys => keys.Type("/srv").Enter().See("Name ····· srv-1").See("Esc back")
            .Escape().See("3 of 4").See("Esc show all").Escape().See("1 of 4").Escape(), 100, 12);
        UI.Test(() => UI.Browse(Servers), keys => keys.Enter().See("Esc back").Type("/srv").See("Name ····· srv-1").See("Esc show all")
            .Escape().See("1 of 4").See("Name ····· srv-1").See("Esc back").Escape().Escape(), 100, 12);
        bool answered = true;
        UI.Test(() => answered = Grid().TryAsk(out _), keys => keys.Press(ConsoleKey.D, with: ConsoleModifiers.Control).See("Esc back")
            .Escape().See("Esc cancel").Escape(), 100, 12);
        Assert.False(answered);
    }

    [Fact]
    public void Escape_closes_the_table_when_no_details_were_opened_or_seen()
    {
        // The program shows these, so they are a part of the picture.
        UI.Test(() => new DataGrid<Server>(Servers).Details(s => $"about {s.Name}").Browse(), keys => keys.See("about srv-1").Escape(), 100, 12);
        // This window has no room for them, and here is no row that could have some.
        UI.Test(() => UI.Browse(Servers), keys => keys.Enter().Look(window => Assert.DoesNotContain("····", window.Text)).Escape(), 40, 8);
        UI.Test(() => UI.Browse(Array.Empty<Server>()), keys => keys.Enter().Escape(), 100, 12);
    }

    [Fact]
    public void The_cursor_starts_at_the_default_and_a_check_can_refuse()
    {
        Server? chosen = null;
        UI.Test(() => chosen = Grid().Default(Servers[2]).Validate(s => s.Online, "This server is down").Ask(), keys => keys
            .See("❯ srv-2").Enter().See("✗ This server is down").Down().Enter());
        Assert.Equal("Ålesund", chosen!.Name);
        chosen = null;
        UI.Test(() => chosen = Grid().Default(Servers[1]).Timeout(TimeSpan.Zero).Ask());
        Assert.Equal("srv-10", chosen!.Name);
    }

    [Fact]
    public void On_your_own_screen_it_can_be_only_for_looking()
    {
        DataGrid<Server> grid = new DataGrid<Server>("Servers", Servers).ViewOnly();
        Assert.StartsWith("Servers\n", Text(grid)); // no question mark
        grid.Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter);
        Assert.False(grid.IsAnswered);
        Assert.Contains("srv-10 ─", Text(grid)); // Enter shows the details
        grid.Type("/lon").Press(ConsoleKey.Escape);
        Assert.Contains("── srv-", Text(grid)); // Esc takes back the last step: the filter, then the details
        Assert.DoesNotContain("── srv-", Text(grid.Press(ConsoleKey.Escape)));
        Assert.False(grid.IsCancelled);
        Assert.True(grid.Press(ConsoleKey.Escape).IsCancelled);
        Assert.False(grid.Reset().IsCancelled);
    }

    [Fact]
    public void It_can_be_asked_again_and_reads_the_list_again()
    {
        List<Server> list = [.. Servers];
        var grid = new DataGrid<Server>("Server", list);
        UI.Test(() =>
        {
            Assert.Equal("srv-10", grid.Ask().Name);
            list.RemoveAt(0);
            Assert.Equal("srv-10", grid.Ask().Name);
        }, keys => keys.Down().Enter().Enter());
    }

    [Fact]
    public void It_is_a_field_of_a_form()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("Deploy").Question("Name", new TextBox("Name")).Question("Server", new DataGrid<Server>("Server", Servers)).Ask(),
            keys => keys.Type("web").Tab().See("❯ srv-1").Down().Type("/lon").See("/lon").Tab().Enter());
        Assert.Equal("srv-1", answers!.Get<Server>("Server").Name);
    }

    [Fact]
    public void Several_rows_can_be_a_field_of_a_form_too()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("Deploy").Question("Servers", new MultiDataGrid<Server>("Servers", Servers)).Question("Name", new TextBox("Name")).Ask(),
            keys => keys.Space().Down().Down().Space().Tab().Type("web").Enter().Enter());
        Assert.Equal("srv-1 srv-2", Names(answers!.Items<Server>("Servers")));
        Assert.Equal("web", answers.Text("Name"));
    }

    [Fact]
    public void The_async_versions_give_the_same_answers()
    {
        Server? one = null;
        IReadOnlyList<Server> some = [];
        UI.Test(() =>
        {
            one = UI.PickAsync("Server", Servers).GetAwaiter().GetResult();
            some = UI.PickManyAsync("Servers", Servers).GetAwaiter().GetResult();
        }, keys => keys.Down().Enter().Space().Down().Space().Enter());
        Assert.Equal("srv-10", one!.Name);
        Assert.Equal("srv-1 srv-10", Names(some));
    }

    [Fact]
    public void It_can_stand_in_an_area_and_in_a_frame()
    {
        string text = new Split("left", "right").Show("left", new DataGrid<Server>(Many)).Show("right", "side").Height(12).ToText(100);
        Assert.Equal(12, text.Split('\n').Length);
        Assert.Contains("srv-3 ", text); // the upper half has room for three rows
        Assert.DoesNotContain("srv-4 ", text);
        Assert.Contains("❯ srv-1 ", Grid().InPane("Servers").ToText(80));
    }

    [Fact]
    public void A_wrong_name_of_a_column_is_an_error_with_the_right_names()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Grid().SortBy("Size").ToText());
        Assert.Contains("\"Size\"", error.Message);
        Assert.Contains("\"Region\"", error.Message);
    }

    [Fact]
    public void A_finished_table_can_be_browsed_too()
    {
        Table table = Table.FromCsv("Name,Size\nb,10\na,9\nc,100\n");
        string text = Window(() => UI.Browse(table), keys => keys.Right().Press(ConsoleKey.S, with: ConsoleModifiers.Control), 40, 8);
        Assert.Matches("(?s)▲ Size.*a +9.*b +10.*c +100", text);
        string toned = Window(() => UI.Browse(new Table("A", "B").Row("x", 1).Highlight(Tone.Error).Section("more").Row(new TableCell("both").Span(2)).Title("T")), _ => { }, 40, 8);
        Assert.StartsWith("T\n", toned);
        Assert.Contains("both", toned);
        Assert.DoesNotContain("more", toned);
    }

    // ------------------------------------------------------------------ without a terminal

    [Fact]
    public void In_a_pipe_browse_prints_a_normal_table()
    {
        string printed = UI.Capture(() => new DataGrid<Server>("Servers", Servers).SortBy("Load").Filter("srv").Style(TableStyles.Rounded).Browse());
        Assert.Equal(UI.Capture(() => Table.From(new[] { Servers[1], Servers[0], Servers[2] }).Style(TableStyles.Rounded).Title("Servers").Print()), printed);
        Assert.DoesNotContain("❯", printed);
        Assert.Contains("srv-500", UI.Capture(() => UI.Browse(Many))); // all rows, not one page
    }

    [Fact]
    public void In_a_pipe_a_line_names_the_row()
    {
        string log = PipeTests.With("srv-2\n2\nsrv-1, Ålesund\nåle\n", () =>
        {
            Assert.Equal("srv-2", UI.Pick("Server", Servers).Name);
            Assert.Equal("srv-10", UI.Pick("Server", Servers).Name); // the number in the list
            Assert.Equal("srv-1 Ålesund", Names(UI.PickMany("Servers", Servers)));
            Assert.Equal("Ålesund", UI.Pick("Server", Servers).Name); // the start is enough when only one row has it
        });
        Assert.Equal("✓ Server  srv-2\n✓ Server  srv-10\n✓ Servers  srv-1, Ålesund\n✓ Server  Ålesund\n", log);

        string Error(string input, Action ask)
        {
            string message = string.Empty;
            PipeTests.With(input, () => message = Assert.Throws<InvalidOperationException>(ask).Message);
            return message;
        }

        Assert.Contains("\"Server\" needs an answer, but there is no terminal", Error("", () => UI.Pick("Server", Servers)));
        Assert.Contains("\"Question\" needs an answer, but there is no terminal", Error("", () => UI.PickMany(Servers)));
        Assert.Contains("\"mars\"", Error("mars\n", () => UI.Pick("Server", Servers)));
        Assert.Contains("at least 2", Error("srv-1\n", () => new MultiDataGrid<Server>("Servers", Servers).Min(2).Ask()));
    }

    [Fact]
    public void It_opens_over_a_full_screen_and_the_picture_comes_back()
    {
        Server? chosen = null;
        Recording shown = UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Show(() => "My dashboard");
            screen.ReadKey();
            chosen = UI.Pick("Server", Servers);
            screen.ReadKey();
        }), keys => keys.See("My dashboard").Enter().See("❯ srv-1").Down().Enter().See("My dashboard").Enter());
        Assert.Equal("srv-10", chosen!.Name);
        Assert.Equal(string.Empty, shown.Text);
    }

    [Fact]
    public void Nobody_is_asked_when_there_is_nothing_to_choose_from()
    {
        Recording shown = UI.Test(() => Assert.False(new DataGrid<Server>("Server", []).WhenEmpty("No servers yet.").TryAsk(out _)));
        Assert.Equal("✗ Server  No servers yet.", shown.Text);
        UI.Test(() => Assert.Contains("\"Server\" has no rows", Assert.Throws<InvalidOperationException>(() => UI.Pick("Server", Array.Empty<Server>())).Message));
        IReadOnlyList<Server> chosen = [.. Servers];
        UI.Test(() => chosen = UI.PickMany(Array.Empty<Server>()));
        Assert.Empty(chosen);

        // Somebody who only looks sees the empty table, and a key of the program can bring new rows.
        UI.Test(() => UI.Browse(Array.Empty<Server>()), keys => keys.See("(no data)").Enter().Down().Type("s").Escape().Escape());
        Server? taken = null;
        UI.Test(() => taken = new DataGrid<Server>([]).On("F5", "reload", grid => grid.Replace(Servers)).Ask(), keys => keys.See("(no data)").See("F5 reload").Press(ConsoleKey.F5).See("❯ srv-1").Enter());
        Assert.Same(Servers[0], taken);
    }

    [Fact]
    public void Thousands_of_rows_are_sorted_filtered_and_drawn_at_once()
    {
        var random = new Random(7);
        Server[] big = [.. Enumerable.Range(0, 100_000).Select(i => new Server($"srv-{i}", i % 9 == 0 ? "London" : "Leeds", random.NextDouble() * 100, i, true))];
        var grid = new DataGrid<Server>(big);
        grid.ToText();
        // Drawing must not depend on the number of rows.
        Speed.AssertFast(1000, () =>
        {
            for (int i = 0; i < 50; i++) grid.Press(ConsoleKey.PageDown).ToText();
        });
        Speed.AssertFast(3000, () =>
        {
            grid = new DataGrid<Server>(big);
            grid.Press(ConsoleKey.S, ConsoleModifiers.Control).Type("lon 99").ToText();
        });
        Assert.All(grid.VisibleItems, s => Assert.Equal("London", s.Region));
        Assert.Equal(grid.VisibleItems.OrderBy(s => s.Users).Select(s => s.Name), grid.VisibleItems.Select(s => s.Name));
    }

    [Fact]
    public void Values_of_every_kind_have_the_order_that_people_expect()
    {
        static string Order(params object?[] values) => string.Join(" ", GridOrderOf(values));
        static IEnumerable<string> GridOrderOf(object?[] values)
        {
            var grid = new DataGrid<object?[]>(values.Select(v => new[] { v })).Column("V", v => v[0]).SortBy("V");
            return grid.VisibleItems.Select(v => v[0]?.ToString() ?? "null");
        }

        Assert.Equal("1 2 10 null", Order(10, null, 2, 1));
        Assert.Equal("0.5 2 10", Order(10m, 0.5, 2));
        Assert.Equal("9 10 1,000", Order("10", "1,000", "9"));
        Assert.Equal("a2 A10 b", Order("b", "A10", "a2"));
        Assert.Equal("False True", Order(true, false));
        Assert.Equal("Monday Friday", Order(DayOfWeek.Friday, DayOfWeek.Monday));
        Assert.Equal("1.2 1.10", Order(new Version(1, 10), new Version(1, 2)));
        Assert.Equal("(1, b) (2, a)", Order((2, "a"), (1, "b")));
        Assert.Equal("5 x ", Order("x", 5, ""));
    }
}
