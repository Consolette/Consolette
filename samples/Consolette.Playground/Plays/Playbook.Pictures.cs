using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private static Option<Func<int, int, UiColor>> Painted(string name, Func<int, int, UiColor> pixel, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(pixel))] string code = "") =>
        new(name, pixel, code);

    private static Play[] Pictures =>
    [
        Play.Of("Canvas", k => new Canvas(48, 20).Rect(0, 0, 48, 20, Tone.Muted).Circle(12, 10, k.Number("Radius"), k.Pick<Tone>("Tone")).Line(24, 16, 44, 3).Fill(34, 11, 8, 6, Tone.Error))
            .Choice("Style", Looks<PixelStyle>(typeof(PixelStyles)), (c, style) => c.Style(style))
            .Number("Radius", 1, 9, 7)
            .Choice("Tone", Tones, "Success")
            .Toggle("A curve", c => c.Curve(x => 10 - 7 * Math.Sin(x / 6), Tone.Info))
            .Text("Text", "", (c, text) => c.Text(26, 3, text))
            .Toggle("Full width", c => c.Expand()),

        Play.Of("Picture", k => Picture.From(48, 24, k.Pick<Func<int, int, UiColor>>("Pixels")))
            .Choice("Style", Looks<PixelStyle>(typeof(PixelStyles)), (p, style) => p.Style(style))
            .Choice("Pixels",
            [
                Painted("Evening", (x, y) => UiColor.Rgb((byte)(60 + x * 4), (byte)(170 - y * 6), (byte)(255 - x * 3))),
                Painted("Rings", (x, y) => UiColor.Rgb((byte)(128 + 127 * Math.Sin((x - 24) * (x - 24) / 40.0 + (y - 12) * (y - 12) / 40.0)), 90, 200)),
                Painted("Squares", (x, y) => (x / 6 + y / 6) % 2 == 0 ? UiColor.Rgb(255, 158, 61) : UiColor.Rgb(35, 48, 77)),
            ])
            .Toggle("Gray", p => p.Gray())
            .Toggle("Turned", p => p.Turn(90))
            .Toggle("Only a part", p => p.Cut(12, 6, 24, 12))
            .Toggle("In a tile", p => p.Cover(24, 6))
            .Toggle("Three colors", p => p.Dither("#1b1464", "#ff7a59", "#ffe8c2"))
            .Number("Rows", 2, 24, (p, rows) => p.MaxHeight(rows))
            .Number("Width", 8, 100, (p, columns) => p.Width(columns), step: 4),

        Play.Of("QrCode", k => new QrCode(k.Text("Text")))
            .Choice("Style", Looks<QrStyle>(typeof(QrStyles)), (q, style) => q.Style(style))
            .Text("Text", "https://example.com")
            .Text("Caption", "", (q, caption) => q.Caption(caption))
            .Choice("Repairs", Every<QrLevel>(), (q, level) => q.Level(level), "Medium")
            .Number("Edge", 0, 6, (q, modules) => q.Quiet(modules), 4),
    ];

    private static Play[] More =>
    [
        Play.Program("App", k => UI.App("shop", "Manages a small shop")
                .Command("add", "Adds an item", c => c
                    .Argument<string>("name", "Name of the item")
                    .Option("count|n", "How many", 1).Range(1, 100)
                    .Do((name, count) => UI.Ok($"{count} x {name}")))
                .Command("list", "Shows all items", c => c
                    .Do(() => UI.Table(["Item", "Count"], [["Apple", 3], ["Pear", 12]])))
                .RunHere(k.Words("Command line")))
            .Text("Command line", "add pear -n 3"),

        Play.Nothing("Browser", "A program that is a page needs a computer of its own, so there is nothing to change here. Copy an example and start it: the first line that it shows is the address."),

        Play.Program("Themes", k =>
            {
                using (ThemeManager.Use(k.Pick<UiTheme>("Theme")))
                {
                    UI.Heading("Acme services");
                    UI.Ok(k.Text("Text"));
                    UI.Warn("One server is slow");
                    UI.Error("worker-2 does not answer");
                    new ProgressBar("Backup", 78).Style(ProgressBarStyles.Gradient).Print();
                    new BarChart().Add("api-1", 41.5).Add("api-2", 93.1).Add("db-1", 78.4).Print();
                }
            })
            .Choice("Theme", Themes, "Aurora")
            .Text("Text", "Deploy finished"),

        Play.Program("Your own", k =>
            {
                using (ThemeManager.Use(UiTheme.From(k.Text("Color"))))
                {
                    new Pane(new Gauge("CPU", k.Number("CPU")), UI.Line().Muted("One color makes the theme, three texts make the frame."))
                        .Title("api-1")
                        .Style(PaneStyle.From(k.Text("Top"), k.Text("Middle"), k.Text("Bottom")))
                        .Print();
                }
            })
            .Text("Color", "#e4572e")
            .Text("Top", "*~*")
            .Text("Middle", "| |")
            .Text("Bottom", "*~*")
            .Number("CPU", 0, 100, 72, step: 5),

        Play.Program("Languages", k =>
            {
                UI.Words.Add("es", new() { ["move"] = k.Text("move"), ["choose"] = k.Text("choose"), ["and {0} more rows"] = k.Text("more rows") });
                UI.Language = "es";
                Table.From(Enumerable.Range(1, k.Number("Rows"))).Column("No", n => n).MaxRows(3).Print();
                UI.Select("Which city?", ["London", "Leeds", "Durham"]);
            }, takesKeys: true)
            .Text("move", "mover")
            .Text("choose", "elegir")
            .Text("more rows", "y {0} {0|fila|filas} más")
            .Number("Rows", 1, 30, 8),

        Play.Of("Terminal", k => UI.Line(k.Text("Line")).Highlight())
            .Text("Line", "2026-03-14 10:41:12 WARN /var/log/shop.log is 1.2 GB, 91% full, ask 10.0.0.7:5432")
            .Text("Your word", "", (t, word) => t.Highlight(word, Tone.Error))
            .Toggle("One row", t => t.Shorten()),

        Play.Program("Export", k =>
            {
                var chart = new BarChart().Add("London", 1280).Add("Leeds", 940);
                if (k.On("Text")) UI.Say(chart.ToText(k.Number("Width")));
                if (k.On("HTML")) UI.Say(chart.ToHtml(k.Number("Width")));
                if (k.On("SVG")) UI.Say(chart.ToSvg(k.Number("Width")));
                if (k.On("Markdown")) UI.Say(new Table("City", "Sold").Row("London", 1280).Row("Leeds", 940).Style(TableStyles.Markdown).ToText(k.Number("Width")));
            })
            .Toggle("Text", on: true)
            .Toggle("HTML")
            .Toggle("SVG")
            .Toggle("Markdown")
            .Number("Width", 20, 80, 40, step: 5),

        Play.Nothing("Recipes", "A recipe has nothing to change here. Its page shows the whole way, and every component in it has a page of its own where you can try it."),
    ];
}
