using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private static IReadOnlyList<Option<double[]>> Values => Numbers("values",
        ("A busy day", [12, 18, 25, 41, 38, 52, 70, 93, 88, 61, 45, 47, 40, 28, 19, 22]),
        ("Goes up", [3, 4, 4, 6, 9, 8, 13, 17, 22, 21, 30, 38]),
        ("A year in Oslo", [-8, -6, -1, 5, 11, 15, 17, 16, 11, 6, 0, -5]));

    private static Option<(double, double)[]> Points(string name, params (double X, double Y)[] points) => new(name, points, "points")
    {
        Above = $"(double, double)[] points =\n[\n    {string.Join(",\n    ", points.Chunk(8).Select(row => string.Join(", ", row.Select(p => $"({CodeText.Number(p.X)}, {CodeText.Number(p.Y)})"))))},\n];",
    };

    private static Option<double[,]> Matrix(string name, double[,] values)
    {
        var rows = Enumerable.Range(0, values.GetLength(0)).Select(row =>
            "    { " + string.Join(", ", Enumerable.Range(0, values.GetLength(1)).Select(column => CodeText.Number(values[row, column]))) + " },");
        return new Option<double[,]>(name, values, "values") { Above = $"double[,] values =\n{{\n{string.Join('\n', rows)}\n}};" };
    }

    private static Play[] Charts =>
    [
        Play.Of("Charts", k => BarChart.From(k.Items, x => x.Name, x => x.Value))
            .Choice("Style", Looks<BarChartStyle>(typeof(BarChartStyles)), (c, style) => c.Style(style))
            .Data(DataSets.All)
            .Toggle("Sorted", c => c.Sorted())
            .Text("Unit", "", (c, unit) => c.Unit(unit))
            .Toggle("Percent", c => c.Percent())
            .Number("Only the largest", 1, 6, (c, bars) => c.Top(bars))
            .Text("Title", "", (c, title) => c.Title(title))
            .Number("Width", 20, 100, (c, columns) => c.Width(columns), step: 5),

        Play.Of("ColumnChart", k => ColumnChart.From(k.Items, x => x.Name, x => x.Value))
            .Choice("Style", Looks<ColumnChartStyle>(typeof(ColumnChartStyles)), (c, style) => c.Style(style))
            .Data(DataSets.All)
            .Number("Height", 2, 16, (c, rows) => c.Height(rows))
            .Text("Unit", "", (c, unit) => c.Unit(unit))
            .Text("Title", "", (c, title) => c.Title(title))
            .Number("Width", 20, 100, (c, columns) => c.Width(columns), step: 5),

        Play.Of("LineChart", k => new LineChart().Add(k.Text("Name"), k.Pick<double[]>("Data")))
            .Choice("Style", Looks<LineChartStyle>(typeof(LineChartStyles)), (c, style) => c.Style(style))
            .Data(Values)
            .Text("Name", "Load")
            .Toggle("Second line", c => c.Add("Plan", 20, 25, 30, 35, 40, 45, 50, 55, 60))
            .Number("Height", 2, 16, (c, rows) => c.Height(rows))
            .Number("Limit", -10, 100, (c, value) => c.Limit(value, "limit"), step: 10)
            .Choice("Names", Every<ChartLegend>(), (c, place) => c.Legend(place))
            .Text("Unit", "", (c, unit) => c.Unit(unit))
            .Text("Title", "", (c, title) => c.Title(title)),

        Play.Of("ScatterChart", k => new ScatterChart().Add(k.Text("Name"), k.Pick<(double, double)[]>("Data")))
            .Choice("Style", Looks<ScatterChartStyle>(typeof(ScatterChartStyles)), (c, style) => c.Style(style))
            .Data(
            [
                Points("Size and time", [.. Enumerable.Range(1, 32).Select(i => ((double)(i * 37 % 100), (double)(20 + i * 37 % 100 + i * 53 % 29)))]),
                Points("Two groups", (1, 3), (2, 4), (3, 4), (2, 3), (6, 9), (7, 8), (8, 9.5), (7, 9)),
                Points("A circle", [.. Enumerable.Range(0, 24).Select(i => (Math.Round(Math.Cos(i * Math.PI / 12) * 10, 1), Math.Round(Math.Sin(i * Math.PI / 12) * 10, 1)))]),
            ])
            .Text("Name", "Orders")
            .Toggle("Trend", c => c.Trend())
            .Number("Limit", 0, 150, (c, value) => c.Limit(value, "too slow"), step: 10)
            .Number("Height", 3, 16, (c, rows) => c.Height(rows))
            .Text("Unit", "", (c, unit) => c.Unit(unit)),

        Play.Of("Histogram", k => new Histogram(k.Pick<double[]>("Data")))
            .Choice("Style", Looks<HistogramStyle>(typeof(HistogramStyles)), (h, style) => h.Style(style))
            .Data(Numbers("times",
                ("Answer times", [48, 52, 55, 57, 58, 61, 61, 63, 64, 66, 67, 69, 70, 71, 72, 74, 78, 81, 83, 88, 94, 103, 118, 142, 171]),
                ("Two groups", [2, 3, 3, 4, 4, 4, 5, 5, 6, 17, 18, 18, 19, 19, 19, 20, 20, 21, 22]),
                ("Weights", [1.2, 1.9, 2.1, 2.4, 2.6, 2.7, 3.1, 3.3, 3.3, 4.2, 5.8])))
            .Number("Steps", 2, 30, (h, steps) => h.Steps(steps))
            .Number("Height", 2, 16, (h, rows) => h.Height(rows))
            .Toggle("Middle", h => h.MarkMiddle())
            .Number("Limit", 0, 200, (h, value) => h.Mark(value, "limit"), step: 10)
            .Toggle("Summary", h => h.Summary())
            .Text("Unit", "", (h, unit) => h.Unit(unit)),

        Play.Of("Heatmap", k => Heatmap.From(k.Pick<double[,]>("Data")).Rows("Mon", "Tue", "Wed", "Thu", "Fri").Columns("08", "10", "12", "14", "16", "18"))
            .Choice("Style", Looks<HeatmapStyle>(typeof(HeatmapStyles)), (h, style) => h.Style(style))
            .Data(
            [
                Matrix("Visitors", new double[,] { { 12, 31, 48, 40, 35, 9 }, { 15, 36, 52, 47, 30, 11 }, { 9, 28, 61, 55, 38, 14 }, { 17, 40, 66, 58, 41, 20 }, { 14, 33, 45, 29, 12, 4 } }),
                Matrix("Warm and cold", new double[,] { { -8, -3, 2, 4, 1, -2 }, { -6, -1, 5, 7, 3, -1 }, { -2, 3, 9, 11, 6, 2 }, { -1, 4, 8, 10, 7, 0 }, { -5, 0, 3, 5, 2, -4 } }),
            ])
            .Text("Unit", "", (h, unit) => h.Unit(unit))
            .Toggle("Legend", h => h.Legend(false), on: true)
            .Text("Title", "", (h, title) => h.Title(title)),

        Play.Of("Gauge", k => new Gauge(k.Text("Name"), k.Number("Value")))
            .Choice("Style", Looks<GaugeStyle>(typeof(GaugeStyles)), (g, style) => g.Style(style))
            .Text("Name", "Disk")
            .Number("Value", 0, 200, 72, step: 4)
            .Text("Unit", "", (g, unit) => g.Unit(unit))
            .Toggle("Zones", g => g.Zones((70, Tone.Warning), (90, Tone.Error)))
            .Number("Largest value", 100, 200, (g, high) => g.Range(0, high), 100, step: 20)
            .Text("Title", "", (g, title) => g.Title(title)),

        Play.Of("Sparkline", k => new Sparkline(k.Pick<double[]>("Data")))
            .Choice("Style", Looks<SparklineStyle>(typeof(SparklineStyles)), (s, style) => s.Style(style))
            .Data(Values)
            .Text("Label", "", (s, label) => s.Label(label))
            .Toggle("Numbers", s => s.ShowNumbers())
            .Number("Width", 8, 100, (s, columns) => s.Width(columns), step: 4),

        Play.Of("StatCard", k => new StatCard(k.Text("Name"), k.Number("Value")).Change(k.Number("Change"), k.On("Down is good")))
            .Choice("Style", Looks<StatCardStyle>(typeof(StatCardStyles)), (c, style) => c.Style(style))
            .Text("Name", "Orders")
            .Number("Value", 0, 9999, 1420, step: 10)
            .Number("Change", -100, 100, 7)
            .Toggle("Down is good")
            .Toggle("Trend", c => c.Trend(820, 932, 901, 934, 1290, 1330, 1420))
            .Text("Note", "", (c, note) => c.Note(note))
            .Toggle("Full width", c => c.Expand()),

        Play.Of("FlowChart", k => FlowChart.FromMermaid(k.Pick<string>("Text")))
            .Choice("Style", Looks<FlowChartStyle>(typeof(FlowChartStyles)), (f, style) => f.Style(style))
            .Choice("Text", Options.Texts("text",
                ("An order", "flowchart TD\n  A([Order]) --> B{In stock?}\n  B -->|yes| C[Pack]\n  B -->|no| D[Buy]\n  D --> C\n  C --> E([Send])"),
                ("A build", "flowchart LR\n  Build --> Test\n  Test -->|ok| Deploy\n  Test -->|failed| Fix"),
                ("The way back", "flowchart LR\n  Write --> Review\n  Review -->|good| Merge\n  Review -->|change it| Write")))
            .Toggle("Down", f => f.Down())
            .Toggle("Across", f => f.Across())
            .Text("Test leads to", "", (f, name) => f.Link("Test", name))
            .Number("Width", 20, 100, (f, columns) => f.Width(columns), step: 5),
    ];
}
