using System.Runtime.CompilerServices;
using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private static IReadOnlyList<Option<Spot>> Spots => Every<Spot>();

    /// <summary>A long text that is made by one line of code.</summary>
    private static Option<string> Lines(string name, Func<int, string> line, [CallerArgumentExpression(nameof(line))] string code = "") =>
        new(name, string.Join('\n', Enumerable.Range(1, 59).Select(line)), "text")
        {
            Above = $"var lines = Enumerable.Range(1, 59).Select({code});\nstring text = string.Join('\\n', lines);",
        };

    private static Play[] Layout =>
    [
        Play.Of("Pane", k => new Pane(k.Text("Text")))
            .Choice("Style", Looks<PaneStyle>(typeof(PaneStyles)), (p, style) => p.Style(style))
            .Text("Text", "1,204 files copied, 3 will be copied again at 04:00.")
            .Text("Title", "", (p, title) => p.Title(title))
            .Choice("Title side", Sides, (p, side) => p.TitleAt(side))
            .Text("Footer", "", (p, footer) => p.Footer(footer))
            .Choice("Border", OrAuto(Tones), (p, tone) => p.Border(tone))
            .Number("Space inside", 0, 6, (p, columns) => p.Pad(columns, 1))
            .Toggle("Full width", p => p.Expand())
            .Number("Width", 12, 100, (p, columns) => p.Width(columns), step: 4),

        Play.Of("Columns", k => new Columns(
                new Pane("12 projects").Title("Build"),
                new Pane("334 passed\n2 skipped\n0 failed").Title("Tests"),
                new Pane("1.2 MB").Title("Package")))
            .Choice("Style", Looks<ColumnsStyle>(typeof(ColumnsStyles)), (c, style) => c.Style(style))
            .Number("Gap", 0, 12, (c, columns) => c.Gap(columns))
            .Toggle("Same height", c => c.SameHeight())
            .Toggle("In the middle", c => c.Middle())
            .Text("Title", "", (c, title) => c.Title(title))
            .Number("Width", 12, 100, (c, columns) => c.Width(columns), step: 4),

        Play.Keys("TabBar", k => new TabBar().Add("Overview", k.Text("Text")).Add("Load", new Gauge("CPU", 41)).Add("Settings", "Nothing to set."), (t, key) => t.HandleKey(key))
            .Choice("Style", Looks<TabBarStyle>(typeof(TabBarStyles)), (t, style) => t.Style(style))
            .Text("Text", "6 servers, 1 is off")
            .Number("Tab", 1, 3, (t, tab) => t.Select(tab - 1), 1),

        Play.Of("Layout", k => new Stack(
                new Badge("version", "2.0"),
                new Columns(
                    new StatCard("Orders", 1420).Change(6.8),
                    new ProgressBar("Backup", 78)).Gap(k.Number("Columns between"))))
            .Number("Columns between", 0, 12, 3)
            .Number("Rows between", 0, 4, (s, rows) => s.Gap(rows), 0)
            .Choice("Side", Sides, (s, side) => s.Align(side))
            .Number("Width", 20, 100, (s, columns) => s.Width(columns), step: 5)
            .Text("Title", "", (s, title) => s.Title(title)),

        Play.Of("Grid", k => new Grid().Row("10:39", "Backup of the database", "12 s").Row("10:41", "Copy to the other server", "184 s").Row("10:45", k.Text("Last"), "3 s"))
            .Choice("Style", Looks<GridStyle>(typeof(GridStyles)), (g, style) => g.Style(style))
            .Text("Last", "Delete old files")
            .Toggle("Wide middle", g => g.Columns(GridColumn.Auto, "*", GridColumn.Auto.Right()))
            .Number("Columns between", 0, 12, (g, columns) => g.Gap(columns))
            .Text("Title", "", (g, title) => g.Title(title))
            .Number("Width", 20, 100, (g, columns) => g.Width(columns), step: 5),

        Play.Of("Split", k => new Split("head", "main").Area("head", a => a.Size(1)).Area("main", a => a.Columns("menu", "content")).Area("menu", a => a.Size(k.Number("Menu")).Title("Menu")).Show("head", "Shop").Show("menu", "Orders\nReturns\nStock").Show("content", new BarChart().Add("London", 1280).Add("Leeds", 940)))
            .Choice("Style", Looks<SplitStyle>(typeof(SplitStyles)), (s, style) => s.Style(style))
            .Number("Menu", 8, 30, 14, step: 2)
            .Toggle("Menu is there", s => s.Area("menu", a => a.Hide()), on: true)
            .Number("Height", 4, 16, (s, rows) => s.Height(rows))
            .Number("Width", 20, 100, (s, columns) => s.Width(columns), step: 5),

        Play.Window("Pager", k => new Pager(k.Pick<string>("Text")), p => p.Show())
            .Choice("Style", Looks<PagerStyle>(typeof(PagerStyles)), (p, style) => p.Style(style))
            .Choice("Text",
            [
                Lines("A log", i => $"09:{i:00} {(i % 9 == 0 ? "WARN" : "INFO")}  GET /products/{100 + i * 37 % 900} took {8 + i * 13 % 90} ms"),
                .. Options.Texts("text", ("A README", Readme)),
            ])
            .Text("Title", "", (p, title) => p.Title(title))
            .Text("Search", "", (p, word) => p.Search(word))
            .Number("First line", 1, 50, (p, line) => p.StartAt(line), 1, step: 5)
            .Toggle("Long lines wrap", p => p.Wrap(false), on: true)
            .Toggle("Keys", p => p.ShowKeys(false), on: true),

        Play.Keys("Section", k => new Accordion().Add("What is it?", k.Text("Text"), open: true).Add("What does it cost?", "Nothing for the first month.").Add("Who made it?", "Five people in London."), (a, key) => a.HandleKey(key))
            .Choice("Style", Looks<SectionStyle>(typeof(SectionStyles)), (a, style) => a.Style(style))
            .Text("Text", "A shop for small companies.")
            .Toggle("Only one is open", a => a.OnlyOne())
            .Toggle("All are open", a => a.OpenAll())
            .Text("Title", "", (a, title) => a.Title(title)),

        Play.Of("Overlay", k => new Overlay(new Table("Server", "CPU").Style(TableStyles.Rounded).Expand()
                    .Row("api-1", 41.5).Row("api-2", 93.1).Row("worker-1", 12)
                    .Row("cache-1", 63.2).Row("db-1", 78.4))
                .Show(new Pane(k.Text("Text")).Title("Load"), k.Pick<Spot>("Place")))
            .Choice("Style", Looks<OverlayStyle>(typeof(OverlayStyles)), (o, style) => o.Style(style))
            .Text("Text", "api-2 is busy.")
            .Choice("Place", Spots)
            .Toggle("Quiet below", o => o.Dim())
            .Number("Width", 20, 100, (o, columns) => o.Width(columns), step: 5),

        Play.Program("FullScreen", k =>
            {
                int count = 0;
                UI.FullScreen(
                    () => new Stack(k.Text("Text"), $"You have pressed {count} keys.").InPane(k.Text("Title"), k.Changed("Style") ? k.Pick<PaneStyle>("Style") : null),
                    key => { count++; return key.Key != ConsoleKey.Q; });
            }, takesKeys: true)
            .Choice("Style", Looks<PaneStyle>(typeof(PaneStyles)))
            .Text("Title", "Hello")
            .Text("Text", "Press q to close this window."),
    ];
}
