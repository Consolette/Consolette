using Consolette.Playground.Dashboards;
using Consolette.Rendering;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// The pictures of README.md: --pictures docs/images. They are drawn by the library itself, so they never show something
/// that it cannot do. A test compares them with the files.
/// </summary>
public static class ReadmePictures
{
    private const int Wide = 104;

    public static IReadOnlyList<(string Name, string Svg)> All =>
    [
        ("screen", Draw("A system monitor", UiThemes.Aurora, Wide, () => new Place(LiveDashboard.Find("monitor")!.Start().Draw(Wide, 33)).Height(33))),
        ("tables", Draw("Tables", UiThemes.Aurora, Wide, Tables)),
        ("charts", Draw("Charts", UiThemes.TokyoNight, Wide, Charts)),
        ("questions", Draw("Questions", UiThemes.Mocha, Wide, Questions)),
        ("work", Draw("Work that runs", UiThemes.Aurora, Wide, Work)),
        ("code", Draw("Code, changes and data", UiThemes.Nord, Wide, Code)),
        ("art", Draw("Art from text", UiThemes.Aurora, Wide, Art)),
        ("themes", Draw("One line of code changes all colors", UiThemes.Aurora, Wide, Themes)),
    ];

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach ((string name, string svg) in All.Concat(ReadmeLogo.All).Append(("icon", SquareLogo.Svg))) File.WriteAllText(Path.Combine(folder, name + ".svg"), svg);
        ReadmeFilm.Take().Save(Path.Combine(folder, ReadmeFilm.Name + ".svg"), "A release in the terminal: questions, progress and a chart");
    }

    private static string Draw(string title, UiTheme theme, int width, Func<UiComponent> build)
    {
        using IDisposable scope = ThemeManager.Use(theme);
        return build().ToSvg(width, title);
    }

    private static Stack Tables() => new(
        new Columns(
            Table.From(SampleData.servers).Style(TableStyles.RoundedZebra).Title("Servers"),
            new Table("Plan", "Price", "Users").Style(TableStyles.Minimal).Row("Free", 0, 1).Row("Team", 12, 25).Row("Company", 49, "no limit").Title("Plans")).Gap(4),
        "",
        Table.From(SampleData.sales.Take(12)).GroupBy(s => s.City).Totals().Style(TableStyles.Heavy));

    private static Stack Charts() => new(
        new LineChart()
            .Add("CPU", 12, 18, 35, 71, 92, 84, 60, 41, 38, 52, 47, 30)
            .Add("Memory", 38, 39, 41, 44, 45, 47, 48, 48, 52, 55, 54, 51)
            .Limit(80, "limit").Unit("%").Height(9),
        "",
        new Columns(
            new BarChart().Add("London", 92).Add("Leeds", 74).Add("Durham", 61).Add("Bolton", 38).Add("Lewes", 27).Style(BarChartStyles.Gradient).Title("Orders"),
            new Stack(new Gauge("Disk", 72).Style(GaugeStyles.Arc), new Sparkline(3, 5, 4, 8, 6, 9, 12, 11, 15, 13, 18).Label("Load")),
            new ShareChart().Add("Shop", 46).Add("App", 31).Add("Phone", 23).Title("From")).Gap(4));

    private static Columns Questions() => new Columns(
        new Stack(
            new Select<string>("Where should it run?").Items("Frankfurt", "Dublin", "Stockholm", "Paris").Describe(city => city switch { "Frankfurt" => "12 ms", "Dublin" => "31 ms", "Stockholm" => "28 ms", _ => "19 ms" }),
            "",
            new Slider("Memory").Range(1, 64).Default(16).Unit("GB"),
            "",
            new Toggles("Extras").Add("Backups every night", true).Add("Alarm by mail", true).Add("Public address"),
            "",
            new Rating("How was the setup?").Default(4)),
        new DatePicker("When should it start?").Default(new DateOnly(2026, 12, 31)).Today(new DateOnly(2026, 12, 29))).Gap(6);

    private static Stack Art() => new(
        new Banner("Ship it").Style(BannerStyles.Slant with { Gradient = true }),
        "",
        new Columns(
            new Banner("Ready").Gradient(Gradient.Sunset).Style(BannerStyles.Shadow),
            new Banner("2.0").Color(Tone.Success).Style(BannerStyles.Depth)).Gap(6),
        "",
        new Columns(
            new Banner("Good morning").Style(BannerStyles.Thin),
            new Banner("98.7 %").Font(BannerFonts.Small).Color(Tone.Warning)).Gap(8));

    private static Stack Work() => new(
        new DeployPage().Preview(Wide, 20));

    private static Columns Code() => new Columns(
        new CodeBlock("""
            var app = UI.App("shop", "Manages a small shop");

            app.Command("add", "Adds an item", c => c
                .Argument<string>("name", "What to add")
                .Option("price|p", "The price", 9.90m)
                .Do((name, price) =>
                    UI.Ok($"{name} costs {price}")));

            return app.Run(args);
            """, "csharp").Style(CodeStyles.Pane).Title("Program.cs"),
        new Stack(
            DiffView.Of("port = 8080\nhost = \"localhost\"\nlog = true", "port = 9090\nhost = \"localhost\"\nlog = false").Title("config.toml"),
            "",
            JsonView.From("""{"id":1041,"tags":["new","paid"],"total":129.9}"""))).Gap(3);

    private static Grid Themes()
    {
        UiTheme[] shown = [UiThemes.Mocha, UiThemes.TokyoNight, UiThemes.Gruvbox, UiThemes.Daybreak, UiThemes.Nord, UiThemes.Dracula];
        var grid = new Grid().Columns(GridColumn.Share(), GridColumn.Share(), GridColumn.Share());
        foreach (UiTheme[] row in shown.Chunk(3)) grid.Row([.. row.Select(theme => new Themed(theme, Sample(theme)))]);
        return grid;
    }

    private static Pane Sample(UiTheme theme) => new Pane(
        new BarChart().Add("Orders", 72).Add("Visits", 48).Add("Errors", 12).Style(BarChartStyles.Line),
        UI.Line("").Success("✓ paid ").Warning("! open ").Error("✗ late")).Title(theme.Name);

    /// <summary>A component in a theme of its own, on the background of that theme.</summary>
    private sealed class Themed(UiTheme theme, UiComponent content) : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth) => (availableWidth, content.Measure(availableWidth).Height);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            using IDisposable scope = ThemeManager.Use(theme);
            buffer.Fill(x, y, width, height, new System.Text.Rune(' '), UiStyle.Plain.On(theme.Background).Color(theme.Text));
            var own = ScreenBuffer.Create(width, height);
            content.RenderComponent(own, 0, 0, width, height);
            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    Cell cell = own.ReadCell(column, row);
                    if (cell.Rune.Value == 0) continue;
                    buffer.WriteCell(x + column, y + row, cell.Rune, cell.Style.Over(UiStyle.Plain.On(theme.Background).Color(theme.Text)), cell.IsContinuation);
                }
            }

            return height;
        }
    }
}
