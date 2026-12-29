using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private static Option<string[]> Paths(string name, params string[] paths) => new(name, paths, "paths")
    {
        Above = $"string[] paths =\n[\n    {string.Join(",\n    ", paths.Chunk(3).Select(row => string.Join(", ", row.Select(CodeText.Quote))))},\n];",
    };

    private static Play[] Data =>
    [
        Play.Of("Table", k => Table.From(k.Items).Column("Name", x => x.Name).Column(k.Head(1), x => x.Group).Column(k.Head(2), x => x.Value))
            .Choice("Style", Looks<TableStyle>(typeof(TableStyles)), (t, style) => t.Style(style))
            .Data(DataSets.All)
            .Text("Title", "", (t, title) => t.Title(title))
            .Toggle("Sorted", t => t.SortByDescending(x => x.Value))
            .Toggle("Groups", t => t.GroupBy(x => x.Group))
            .Toggle("Totals", t => t.Totals())
            .Toggle("Row numbers", t => t.Numbered())
            .Toggle("Header", t => t.ShowHeader(false), on: true)
            .Toggle("Full width", t => t.Expand())
            .Number("Rows", 1, 6, (t, rows) => t.MaxRows(rows)),

        Play.Ask("DataGrid", "Item chosen", k => new DataGrid<Item>(k.Text("Question"), k.Items).Column("Name", x => x.Name).Column(k.Head(1), x => x.Group).Column(k.Head(2), x => x.Value))
            .Choice("Style", Looks<TableStyle>(typeof(TableStyles)), (g, style) => g.Style(style))
            .Data(DataSets.All)
            .Text("Question", "Which one?")
            .Toggle("Sorted by name", g => g.SortBy("Name"))
            .Toggle("High values", g => g.RowTone(x => x.Value > 90, Tone.Warning))
            .Toggle("Details", g => g.Details(x => new Pane(x.Name, x.Group).Title("Details"))),

        Play.Window("Tree", k => Tree.FromPaths(k.Pick<string[]>("Data")), t => t.Browse())
            .Choice("Style", Looks<TreeStyle>(typeof(TreeStyles)), (t, style) => t.Style(style))
            .Data(
            [
                Paths("A project", "src/Cart.cs", "src/Pages/Home.cs", "src/Pages/Pay.cs", "tests/CartTests.cs", "README.md"),
                Paths("Photos", "2025/winter/snow.jpg", "2025/winter/ice.jpg", "2026/beach.jpg", "2026/family/ann.jpg", "cat.png"),
                Paths("Regions", "Europe/England/London", "Europe/England/Leeds", "Europe/Austria/Vienna", "Asia/Japan/Tokyo"),
            ])
            .Text("Title", "", (t, title) => t.Title(title))
            .Toggle("Ascii", t => t.Ascii()),

        Play.Of("KeyValueList", k => new KeyValueList().Add("Server", "shop.example.com").Add("Uptime", k.Text("Uptime"), k.Pick<Tone>("Tone")).Add("Requests", "1,204,380"))
            .Choice("Style", Looks<KeyValueListStyle>(typeof(KeyValueListStyles)), (l, style) => l.Style(style))
            .Text("Uptime", "99.98 %")
            .Choice("Tone", Tones, "Success")
            .Text("Title", "", (l, title) => l.Title(title))
            .Number("Width", 20, 100, (l, columns) => l.Width(columns), step: 5),

        Play.Of("Calendar", k => new Calendar(k.Number("Year"), k.Number("Month")).Mark(5, Tone.Success, "Release").Mark(15, Tone.Error, "Audit").Range(20, 26, Tone.Warning, "Team holiday"))
            .Choice("Style", Looks<CalendarStyle>(typeof(CalendarStyles)), (c, style) => c.Style(style))
            .Number("Year", 2020, 2040, 2027)
            .Number("Month", 1, 12, 1)
            .Number("Months", 1, 12, (c, months) => c.Months(months), 1)
            .Toggle("Week numbers", c => c.WeekNumbers())
            .Choice("First day", Every<DayOfWeek>(), (c, day) => c.StartsOn(day), "Monday")
            .Toggle("List below", c => c.Legend(false), on: true),

        Play.Of("Timeline", k => new Timeline().Add("09:12", "Build started").Add("09:14", "Tests passed", "334 tests", Tone.Success).Add("09:20", k.Text("Last"), k.Text("Details"), k.Pick<Tone>("Tone")))
            .Choice("Style", Looks<TimelineStyle>(typeof(TimelineStyles)), (t, style) => t.Style(style))
            .Text("Last", "Deploy failed")
            .Text("Details", "No answer from db-2")
            .Choice("Tone", Tones, "Error")
            .Toggle("Horizontal", t => t.Horizontal())
            .Text("Title", "", (t, title) => t.Title(title)),
    ];
}
