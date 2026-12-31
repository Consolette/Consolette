using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Grids: rows and columns of components.</summary>
public static class GridExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Grid", "Rows and columns", "Every Row has its cells from the left to the right. A column is as wide as it needs.",
            () => new Grid()
                .Row("Project", "shop")
                .Row("Version", UI.Markup("2.4.1 <muted>from today</>"))
                .Row("Tests", UI.Markup("<success>334 passed</>, 2 skipped"))),
        Example.Of("Grid", "Cards of the same size", "Three columns share the width. In a narrow window everything stands in one column.",
            () => new Grid()
                .Columns("*", "*", "*")
                .Row(new Pane("1,420").Title("Orders"), new Pane("38").Title("Returns"), new Pane("4.7 of 5\n212 reviews").Title("Stars"))),
        Example.Of("Grid", "Widths and sides", "One column takes the rest, the last one goes to the right.",
            () => new Grid()
                .Columns(GridColumn.Size(8), GridColumn.Share(1), GridColumn.Auto.Right())
                .Row("10:39", "Backup of the database", UI.Markup("<success>12 s</>"))
                .Row("10:41", "Copy to the other server", UI.Markup("<warning>184 s</>"))
                .Row("10:45", "Delete old files", UI.Markup("<success>3 s</>"))),
        Example.Of("Grid", "Over several columns", "Span makes a cell wider. A cell that is alone in its row takes all of it.",
            () => new Grid()
                .Columns("*", "*", "*")
                .Row(new Pane("The shop is open.").Title("Today"))
                .Row(BarChart.From(servers, s => s.Name, s => s.Cpu).InPane("Load").Span(2), new Pane("6 servers\n1 is off").Title("London"))),
        Example.Of("Grid", "From a list", "Cells fills row after row.",
            () => new Grid().Cells(3, [.. servers.Select(s => new StatCard(s.Name, s.Cpu))]).Gap(4, 1)),
        Example.Of("Grid", "As many columns as fit", "Without a number the items go from the top to the bottom, as the names of files do.",
            () => new Grid().Cells(servers.SelectMany(s => new[] { s.Name, s.Region }).Distinct())),
        .. Presets.Examples<GridStyle>("Grid", typeof(GridStyles),
            style => new Grid()
                .Row("api-1", "London", "41.5 %")
                .Row("worker-1", "Durham", "12.0 %")
                .Row("cache-1", "Leeds", "63.2 %")
                .Style(style)),
    ];
}

/// <summary>Splits: a screen with areas.</summary>
public static class SplitExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Split", "Areas with names", "Name the areas, then put something into them. Do it again later and only that area changes.",
            () => new Split("head", "main", "foot")
                .Show("head", UI.Markup("<accent>Shop</>  10:41"))
                .Show("main", BarChart.From(servers, s => s.Name, s => s.Cpu))
                .Show("foot", UI.Markup("<muted>q quit   r refresh</>"))),
        Example.Of("Split", "Side by side", "An area can be divided again, as often as you want.",
            () => new Split("head", "main")
                .Area("main", main => main.Columns("menu", "content"))
                .Area("menu", menu => menu.Size(14).Title("Servers"))
                .Area("content", content => content.Title("Load"))
                .Show("head", UI.Markup("<accent>Shop</>  10:41"))
                .Show("menu", new Stack("api-1", "api-2", "worker-1"))
                .Show("content", BarChart.From(servers.Take(3), s => s.Name, s => s.Cpu))),
        Example.Of("Split", "Sizes", "Size is fixed, Share divides the rest, Min keeps an area readable. An empty area shows its name and size.",
            () => Split.Columns("left", "middle", "right")
                .Area("left", left => left.Size(16))
                .Area("middle", middle => middle.Share(2))
                .Area("right", right => right.Share(1).Min(12))
                .Width(60)
                .Height(7)),
        Movie.Played("Split", "Lines to move", "The user moves them, with the mouse or with Tab and the arrows. Two clicks or Enter bring the first size back.",
            """
            var screen = Split.Columns("servers", "right").Area("servers", a => a.Size(14)).Movable();
            screen["right"].Rows("load", "log");
            screen["servers"].Show(new Select<string>("Servers").Items(["api-1", "api-2", "db-1"]));
            screen["load"].Show(new BarChart().Add("api-1", 42).Add("api-2", 17).Add("db-1", 63));
            screen["log"].Title("Log").Show("10:41 api-2 is back");

            UI.FullScreen(screen, keys => keys.Mouse());
            """,
            Movable,
            (keys, look) => keys.Look(look).Drag(14, 3, 19, 3).Look(look).Drag(19, 3, 25, 3).Look(look)
                .Tab(2).Look(look).Up().Look(look).Up().Look(look).Enter().Look(look).Type("q"), still: 2),
        Example.Of("Split", "Hide an area", "The others get its room. Show brings it back.",
            () => new Split("head", "log", "foot")
                .Area("log", log => log.Hide())
                .Show("head", "Everything is fine.")
                .Show("foot", UI.Markup("<muted>l show the log</>"))),
        .. Presets.Examples<SplitStyle>("Split", typeof(SplitStyles),
            style => new Split("head", "main")
                .Area("main", main => main.Columns("menu", "content"))
                .Area("menu", menu => menu.Size(14).Title("Menu"))
                .Show("head", UI.Markup("<accent>Shop</>  10:41"))
                .Show("menu", "Orders\nReturns")
                .Show("content", UI.Markup("<success>1,420</> orders\n<warning>38</> returns"))
                .Style(style)),
    ];

    private static void Movable()
    {
        Split screen = Split.Columns("servers", "right").Area("servers", a => a.Size(14)).Movable();
        screen["right"].Rows("load", "log");
        screen["servers"].Show(new Select<string>("Servers").Items(["api-1", "api-2", "db-1"]));
        screen["load"].Show(new BarChart().Add("api-1", 42).Add("api-2", 17).Add("db-1", 63));
        screen["log"].Title("Log").Show("10:41 api-2 is back");
        UI.FullScreen(screen, keys => keys.Mouse());
    }
}

/// <summary>Programs that use the whole window.</summary>
public static class FullScreenExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("FullScreen", "The whole window in one call", "Q, Esc or Ctrl+C give the terminal back as it was. Also after an exception.",
            () => new Pane("Press q to close this window.").Title("Hello").Height(8).Expand(),
            code: """
                UI.FullScreen(() => new Pane("Press q to close this window.").Title("Hello"));
                """),
        new()
        {
            Component = "FullScreen", Name = "A clock", Description = "With \"every\" the picture is drawn again and again. Only what changed is written, so nothing flickers.",
            Build = _ => Clock(41),
            Steps = _ => Step.Round(1000, [.. Enumerable.Range(41, 5).Select(Clock)]),
            Code = """
                var start = new DateTime(2026, 5, 1, 10, 41, 40);
                int seconds = 0;
                UI.FullScreen(() => new Pane($"{start.AddSeconds(++seconds):HH:mm:ss}").Title("Clock"),
                    every: TimeSpan.FromSeconds(1));
                """,
        },
        new()
        {
            Component = "FullScreen", Name = "Own keys", Description = "Your function gets every key. When it returns false, the window closes.",
            Build = _ => Menu(1),
            Steps = _ => Step.Keys(Menu(0), Menu(1), Menu(2), Menu(1)),
            Code = """
                int row = 1;
                UI.FullScreen(
                    () => new Pane(new Stack([.. servers.Take(3).Select((s, i) =>
                        UI.Markup(i == row ? $"<accent>▶ {s.Name}</>" : $"  {s.Name}"))])).Title("Servers"),
                    key =>
                    {
                        if (key.Key == ConsoleKey.DownArrow) row = Math.Min(row + 1, 2);
                        if (key.Key == ConsoleKey.UpArrow) row = Math.Max(row - 1, 0);
                        return key.Key != ConsoleKey.Q;
                    });
                """,
        },
        new()
        {
            Component = "FullScreen", Name = "Parts that work", Description = "Lists, fields, tables and texts get their keys by themselves. Tab goes from one to the next, and the one with the keys has the main color.",
            Build = _ => Parts(keys => keys.Down()),
            Steps = _ => Step.Keys(Parts(_ => { }), Parts(keys => keys.Down()), Parts(keys => keys.Down().Tab().Down(4)), Parts(keys => keys.Down().Tab().Type("/error"))),
            Code = """
                var screen = Split.Columns("servers", "log").Area("servers", a => a.Size(16));
                screen["servers"].Title("Servers").Show(new Select<Server>().Items(servers, s => s.Name));
                screen["log"].Title("Log").Show(UI.Line(serverLog).Scroll());
                UI.FullScreen(() => screen, keys => keys.On("r", "reload", () => { }));
                """,
        },
        new()
        {
            Component = "FullScreen", Name = "Keys with names", Description = "Say a key once: it works, it stands in the last line, ? shows all keys, and Ctrl+P finds them by name.",
            Build = _ => Named(keys => keys.Type("+")),
            Steps = _ => Step.Keys(Named(_ => { }), Named(keys => keys.Type("+")), Named(keys => keys.Type("+?")), Named(keys => keys.Type("+").Press(ConsoleKey.P, with: ConsoleModifiers.Control))),
            Code = """
                int orders = 1420;
                UI.FullScreen(
                    () => new Pane(new StatCard("Orders", orders)).Title("Shop"),
                    keys => keys
                        .On("+", "add one", () => orders++)
                        .On("Ctrl+R", "load again", async () => { await Task.Delay(500); orders = 1420; }));
                """,
        },
        new()
        {
            Component = "FullScreen", Name = "Clicks", Description = "Mouse() is all: rows, tabs, columns, check marks and the names of the keys take clicks. OnClick makes a button of everything.",
            Build = _ => Clicks(keys => keys.Click("add one", times: 3)),
            Steps = _ => Step.Keys(Clicks(_ => { }), Clicks(keys => keys.Click("add one")), Clicks(keys => keys.Click("add one", times: 3)), Clicks(keys => keys.Click("add one", times: 3).Click("Stock")), Clicks(keys => keys.Click("add one", times: 3).Click("Stock").Click("Returns"))),
            Code = """
                int orders = 1420;
                var pages = new Select<string>("Show").Items(["Orders", "Stock", "Returns"]);
                UI.FullScreen(
                    () => new Stack(pages, new Pane($"{orders:N0} orders, add one").OnClick(() => orders++)),
                    keys => keys.Mouse());
                """,
        },
        new()
        {
            Component = "FullScreen", Name = "Mark with the mouse", Description = "The pointer marks a text that is typed. Two clicks take a word and three the line, and Ctrl+C copies it.",
            Build = _ => Marked(keys => keys.Drag("Evan", "Leeds")),
            Steps = _ => Step.Keys(Marked(_ => { }), Marked(keys => keys.Drag("Evan", "Evan")), Marked(keys => keys.Drag("Evan", "Leeds")), Marked(keys => keys.Click("order", times: 2)), Marked(keys => keys.Click("order", times: 3))),
            Code = """
                var notes = new TextArea("Notes").StartWith("Call Ann and Evan\nThey moved to Leeds\n\nCheck the order of March");
                UI.FullScreen(() => notes, keys => keys.Mouse());
                """,
        },
        Movie.Played("FullScreen", "Hints", "What something is for, beside the pointer that rests on it. The next one comes at once, and F1 shows the one of the active part.",
            """
            UI.FullScreen(
                () => new Columns(
                    new Pane("Load").OnClick(() => UI.Toast("Loaded")).Hint("Reads the file again"),
                    new Pane("Save").OnClick(() => UI.Toast("Saved")).Hint("Writes all changes into the file")),
                keys => keys.Mouse());
            """,
            Hints,
            (keys, look) => keys.Look(look).Point(3, 1).Wait(0.6).Look(look).Point(11, 1).Look(look).Click(11, 1).Look(look).Type("q"), still: 1),
        Example.Of("FullScreen", "Work that waits", "With \"await\" the picture follows the window while your code waits. Every thread can call Refresh.",
            () => Orders("Loading …"),
            code: """
                await UI.FullScreen(async screen =>
                {
                    screen.Show(new Pane("Loading …").Title("Orders"));
                    await Task.Delay(1000, screen.Stopped);
                    screen.Show(new Pane("1,420 orders").Title("Orders"));
                    await screen.ReadKeyAsync();
                });
                """) with
        {
            Steps = _ => Step.Work(1000, Orders("Loading …"), Orders("1,420 orders")),
        },
        Example.Of("FullScreen", "Your own loop", "Show, ReadKey, change one area, show again. The layout follows the size of the window by itself.",
            () => new Split("head", "main", "foot")
                .Area("head", head => head.Size(1))
                .Area("foot", foot => foot.Size(1))
                .Show("head", UI.Markup("<accent>Shop</>"))
                .Show("main", Table.From(servers).Style(TableStyles.Airy))
                .Show("foot", UI.Markup("<muted>s sort by load   q quit</>"))
                .Height(13),
            code: """
                var layout = new Split("head", "main", "foot")
                    .Area("head", head => head.Size(1))
                    .Area("foot", foot => foot.Size(1))
                    .Show("head", UI.Markup("<accent>Shop</>"))
                    .Show("main", Table.From(servers).Style(TableStyles.Airy))
                    .Show("foot", UI.Markup("<muted>s sort by load   q quit</>"));
                UI.FullScreen(screen =>
                {
                    while (true)
                    {
                        screen.Show(layout);
                        ConsoleKeyInfo key = screen.ReadKey();
                        if (key.Key == ConsoleKey.Q) return;
                        if (key.Key == ConsoleKey.S) layout.Show("main", Table.From(servers.OrderBy(s => s.Cpu)).Style(TableStyles.Airy));
                    }
                });
                """),
        Example.Of("FullScreen", "Ask something", "UI.Ask, UI.Select and UI.Confirm work below the picture.",
            () => new Stack(new Pane("api-1 restarts").Title("Servers").Expand(), UI.Line("Restart api-2 too? [y/N]")),
            code: """
                UI.FullScreen(screen =>
                {
                    screen.Show(new Stack(new Pane("api-1 restarts").Title("Servers").Width(40)));
                    bool both = UI.Confirm("Restart api-2 too?");
                    screen.Show(new Pane(both ? "both restart" : "only api-1 restarts").Title("Servers"));
                    screen.ReadKey();
                });
                """),
    ];

    /// <summary>The window after these keys, as a user sees it.</summary>
    private static UiComponent Window(Func<UiComponent> draw, Action<ScreenKeys> names, Action<UiKeys> keys)
    {
        UiComponent? shown = null;
        Action close = () => { };
        UI.Test(() =>
        {
            UI.FullScreen(draw, own =>
            {
                names(own);
                close = own.Close;
            });
        }, pressed =>
        {
            keys(pressed);
            pressed.Look(window =>
            {
                shown = window;
                close();
            }).Escape();
        }, 64, 13);
        return shown!;
    }

    private static UiComponent Parts(Action<UiKeys> keys)
    {
        var screen = Split.Columns("servers", "log").Area("servers", a => a.Size(16));
        screen["servers"].Title("Servers").Show(new Select<Server>().Items(servers, s => s.Name));
        screen["log"].Title("Log").Show(UI.Line(serverLog).Scroll());
        return Window(() => screen, names => names.On("r", "reload", () => { }), keys);
    }

    private static UiComponent Named(Action<UiKeys> keys)
    {
        int orders = 1420;
        return Window(() => new Pane(new StatCard("Orders", orders)).Title("Shop"), names => names.On("+", "add one", () => orders++).On("Ctrl+R", "load again", () => orders = 1420), keys);
    }

    private static UiComponent Clicks(Action<UiKeys> keys)
    {
        int orders = 1420;
        Select<string> pages = new Select<string>("Show").Items(["Orders", "Stock", "Returns"]);
        return Window(() => new Stack(pages, new Pane($"{orders:N0} orders, add one").OnClick(() => orders++)), names => names.Mouse(), keys);
    }

    private static UiComponent Marked(Action<UiKeys> keys)
    {
        TextArea notes = new TextArea("Notes").StartWith("Call Ann and Evan\nThey moved to Leeds\n\nCheck the order of March");
        return Window(() => notes, names => names.Mouse(), keys);
    }

    private static void Hints() => UI.FullScreen(
        () => new Columns(
            new Pane("Load").OnClick(() => UI.Toast("Loaded")).Hint("Reads the file again"),
            new Pane("Save").OnClick(() => UI.Toast("Saved")).Hint("Writes all changes into the file")),
        keys => keys.Mouse());

    private static UiComponent Orders(string text) => new Pane(text).Title("Orders").Height(5).Expand();

    private static UiComponent Clock(int second) => new Pane($"10:41:{second}").Title("Clock").Height(6).Expand();

    private static Pane Menu(int row) => new Pane(new Stack([.. servers.Take(3).Select((s, i) =>
        UI.Markup(i == row ? $"<accent>▶ {s.Name}</>" : $"  {s.Name}"))])).Title("Servers").Height(8).Expand();
}

/// <summary>More ways to put components beside and below each other. They stand on the page "Layout".</summary>
public static class PlacingExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Layout", "The same height", "SameHeight makes all panes of a row as high as the highest one.",
            () => new Columns(
                new Pane("api-1\napi-2\napi-3").Title("London"),
                new Pane("worker-1").Title("Durham"))
                .SameHeight()),
        Example.Of("Layout", "In the middle of the row", "Middle and Bottom say where a lower column stands.",
            () => new Columns(
                new Pane("one\ntwo\nthree"),
                UI.Line().Accent("→"),
                new Pane("three\ntwo\none"))
                .Middle()),
        Example.Of("Layout", "Two notes", "The text in the lower edge has its own side.",
            () => new Pane("12 deploys, 0 errors").Title("Today").Footer("10:41").FooterAt(TextAlignment.Right).Width(40).Expand()),
    ];
}
