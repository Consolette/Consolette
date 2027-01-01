# What Consolette can do

One line of code for every task. Each line was compiled and run. **State** says how complete it is: *yes*, *partly* or *no*, with the reason.

The lines use these names. Everything else in them is the library.

```csharp
using Consolette;

var servers = new[]
{
    new { Name = "api-1", Zone = "London", Cpu = 41.5, Since = new DateOnly(2026, 12, 3) },
    new { Name = "db-1", Zone = "Leeds", Cpu = 93.2, Since = new DateOnly(2026, 12, 14) },
};
string[] names = ["London", "Leeds", "Durham"];
var error = new InvalidOperationException("The disk is full", new IOException("0 bytes left"));
string json = """{"id":7,"tags":["new","paid"]}""";
```

## Text and colors

| What | How | State |
|---|---|---|
| Tags for colors and effects | `UI.Say($"<b>Ready</> in <success>23 ms</>")` | yes |
| Values inside a text are never read as tags | `UI.Say($"Copied <b>{names[0]}</>")` | yes, also as address or color of a tag: `<link={url}>` |
| Numbers inside a text | `UI.Say($"{servers[0].Cpu} percent")` | yes, 1,234.5 and 0.0042; `{x:0.000}` shows more |
| Numbers and dates the way the user writes them | `UI.Culture = System.Globalization.CultureInfo.GetCultureInfo("en-GB")` | yes; without it always 1,234.5 and 2026-12-31 |
| Sizes, times, large numbers, money | `UI.Say($"{48_200_000:bytes} in {83:duration}, {12_400:short} readers, {9.5:money €}")` | yes, also with `UI.Text` and in tables and charts |
| A text exactly as it is | `UI.Say("<b> stays as it is")` | yes, everywhere: tags and formats are read only in `$"…"` |
| The same in every title, question, cell and message | `new Pane($"Free <b>{48_200:bytes}</>").Title($"Disk <muted>{names[0]}</>").Print()` | yes, a test names every public method that would take a bare string |
| Tags in a text from a file | `UI.Markup("<success>Ready</>").Print()` | yes |
| Write without ending the line | `UI.Write("Copying ... "); UI.Say("done")` | yes, also in colors; it does not wrap |
| A sign that would be a tag | `UI.Say($@"\<b> makes a text bold")` | yes |
| Emoji by name | `UI.Say($":rocket: Started")` | yes, 511 names; `UI.Emoji = false` switches it off |
| Links to click | `UI.Say($"<link=https://example.com>Manual</>")` | partly: a pipe or a file gets only the word, not the address |
| Bold, dim, italic, underline, strike, reverse | `UI.Say("old", UiStyle.Plain.Strike().Dim())` | yes |
| Double or wavy underline | – | no |
| Any color, also as background | `UI.Say($"<#ff8800>hot</> <white on red> stop </>")` | yes, it takes the nearest color that the terminal has, and with only 16 colors the one with the same hue |
| Color that flows from one to another | `UI.Say($"<gradient=ocean>From sky to sea</>")` | yes |
| A line built step by step | `UI.Line("Took ").Success("23 ms").Muted(" cached").Print()` | yes |
| Long texts break between words | `new Pane("A long text finds its rows by itself").Width(20).Print()` | yes |
| One row, the end is cut with "…" | `UI.Line("This stays in one row in every window").Shorten().Print()` | yes |
| Text in the middle or on the right | `UI.Line("Welcome").Center().Print()` | yes, every row by itself |
| 34 color themes | `UI.Theme = UiThemes.Nord` | yes |
| Your own theme from one color | `UI.Theme = UiTheme.From(UiColor.Teal)` | yes, `UiTheme.From("#e4572e", "#10203a")` also takes your background |
| A theme in a file | `UiThemes.Nord.Save("nord.json"); UI.Theme = UiTheme.Load("nord.json")` | yes, a file with one color is enough |
| A theme with other colors | `UI.Theme = UiThemes.Nord with { Accent = UiColor.Orange }` | yes |
| A theme for one part | `using (ThemeManager.Use(UiThemes.Paper)) UI.Heading("Report")` | yes, only for the code in it; other threads and requests keep theirs |
| Your own tag names | `UI.Tags.Add("price", Tone.Success)` | yes, a color, a style or several tags |

## Messages and small parts

| What | How | State |
|---|---|---|
| Good, bad and careful | `UI.Ok("Build finished"); UI.Warn("Two warnings"); UI.Error("No connection")` | yes, also `UI.Info`; tags work in `$"..."` |
| Heading and line | `UI.Heading("Release 2.0"); UI.Rule("Changes")` | yes |
| A box with a hint | `Callout.Tip("Press Tab to complete a word").Print()` | yes |
| Labels | `new Badge("build", "passed", Tone.Success).Add("beta").Print()` | yes |
| Tags and filters | `new Chips("Travel", "Food", "Music").Selected("Food").Print()` | yes, they wrap to the next row |
| Names with values | `new KeyValueList().Add("Server", "api-1").Add("Port", 5000).Print()` | yes, a value can be any component |
| All values of one object | `KeyValueList.From(servers[0]).Print()` | yes, with the names that a form shows, also from `[Display]` |
| One important number | `new StatCard("Load", 71).Unit("%").Change(12.5).Trend(3, 5, 4, 8).Print()` | yes |
| Quote | `new Quote("Simple is hard.", "Ann").Print()` | yes |
| What happened when | `new Timeline().Add("08:00", "Start").Add("09:30", "Deploy", Tone.Success).Print()` | yes |
| Where you are in a process | `new Steps("Cart", "Address", "Payment").Current("Address").Print()` | yes |
| Tabs | `new TabBar().Add("Sales", "12 orders").Add("Stock", "3 items").Print()` | yes |
| The keys of a program | `new KeyHelp(("↑↓", "move"), ("Enter", "open"), ("q", "quit")).Print()` | yes; in a window the list is made from the keys that work: `UI.FullScreen(draw, keys => …)` |
| Short facts at both ends of a line | `new StatusBar("main").Left("READY", Tone.Success).Right("12:45").Print()` | yes, in a narrow window the parts in the middle go first |
| Calendar with marked days | `new Calendar(2026, 12).Mark(24, Tone.Success, "Holiday").Print()` | yes, also several months, week numbers, ranges, other languages |
| Days from a list | `Calendar.From(servers, s => s.Since, s => s.Name).Style(CalendarStyles.Planner).Print()` | yes |
| List with points or numbers | `UI.List("London", "Leeds")` | yes, 10 looks: points, numbers, letters, checks and more |
| Lists in lists, of your own types | `new BulletList().Add("London", l => l.Add("Old town")).Add("Leeds", done: true).Style(BulletListStyles.Checks).Print()` | yes, `BulletList.From(tasks, t => t.Name, done: t => t.IsDone)` too |

## Tables

| What | How | State |
|---|---|---|
| A list as a table | `UI.Table(servers)` | yes, also texts, numbers, tuples, dictionaries, lists and `dynamic` |
| Rows by hand | `new Table("Name", "CPU").Row("api-1", 41.5).Row("db-1", null).Print()` | yes, more values than headers get columns without a name |
| Own columns | `Table.From(servers).Column("Server", s => s.Name).Column("CPU", s => s.Cpu, c => c.Format("0.0")).Print()` | yes, also `Bytes`, `Duration`, `Short` and `Money` |
| 38 looks | `Table.From(servers).Style(TableStyles.Rounded).Print()` | yes, also your own with `TableStyles.Rounded with { Zebra = true }` |
| Colors for a cell or a row | `Table.From(servers).RowTone(s => s.Cpu > 90, Tone.Error).Print()` | yes |
| Sort and filter | `Table.From(servers).Where(s => s.Cpu > 10).SortByDescending(s => s.Cpu).Print()` | yes, with several `Where` a row must fit all of them |
| Groups | `Table.From(servers).GroupBy(s => s.Zone).Print()` | yes |
| Sums | `Table.From(servers).Totals().Print()` | yes, not for names that end with `Id`; take others out with `c => c.NoTotal()` |
| Row numbers, only the first rows | `Table.From(servers).Numbered().MaxRows(1).Print()` | yes |
| Everything in a cell | `new Table("Zone", "Load").Row("Leeds", new ProgressBar("", 40)).Print()` | yes, also tables, charts and pictures |
| One cell over several columns | `new Table("A", "B", "C").Row(new TableCell("Total").Span(2).Right(), 12).Print()` | yes |
| One cell over several rows | – | no |
| Headings between rows, lines, a last row | `new Table("Item", "Price").Section("Fruit").Row("Apple", 3).Line().Footer("Sum", 3).Print()` | yes |
| Width, share of the width, alignment | `new Table().Column("A", c => c.Width(8)).Column("B", c => c.Share(2).Center()).Row(1, 2).Expand().Print()` | yes |
| Title and note | `new Table("Name", "CPU").Row("api-1", 41.5).Title("Servers").Caption("today").Print()` | yes, `TitleAt` puts the title in the middle or on the right |
| Narrow windows | `Console.WriteLine(Table.From(servers).ToText(20))` | yes, long texts wrap, then every row becomes a small list |
| Rows of a database | `Table.From(new System.Data.DataTable()).Print()` | yes, also from a reader: `Table.From(command.ExecuteReader())` |
| CSV and JSON | `Table.FromCsv("name;cpu\napi-1;41.5").Print()` | yes, a file with `Table.FromCsv(File.ReadAllText("sales.csv"))`; `Table.FromJson` too |
| Change it while it is shown | `UI.Live(new Table("Job", "State").Row("Build", "wait"), () => { })` | yes, with `Set`, `Row`, `Insert`, `Remove` and `Clear` |
| Markdown | `Table.From(servers).Style(TableStyles.Markdown).Print()` | yes |

## Charts

| What | How | State |
|---|---|---|
| Bars | `BarChart.From(servers, s => s.Name, s => s.Cpu).Unit("%").Print()` | yes, also `BarChart.From(dictionary)`; every chart takes `decimal` too |
| Several values for each bar | `new BarChart().Series("2025", "2026").Add("Leeds", 3, 5).Stacked().Print()` | yes, without `Stacked` they stand below each other |
| Negative values, sorted, only the largest | `new BarChart().Add("May", -4).Add("June", 9).Sorted().Top(5).Print()` | yes |
| Upright bars | `ColumnChart.From(servers, s => s.Name, s => s.Cpu).Print()` | yes, with more values than columns neighbors share one |
| Parts of a whole | `new ShareChart().Add("Used", 72).Add("Free", 28).Print()` | yes, with `Set`, `Sorted` and `Unit` |
| Lines with axes | `new LineChart().Add("CPU", 12, 35, 71, 60).Limit(80, "limit").Print()` | yes, also over time and as an area |
| Points | `new ScatterChart().Add("Tests", (1, 2), (3, 5), (6, 4)).Trend().Print()` | yes |
| Colored grid | `Heatmap.From(new double[,] { { 1, 5 }, { 7, 2 } }).Rows("Mon", "Tue").Print()` | yes |
| A whole year | `Heatmap.Year(2026, day => day.Day).Print()` | yes |
| One value with a limit | `new Gauge("Disk", 72).Style(GaugeStyles.Arc).Print()` | yes |
| A chart in one row | `new Sparkline(3, 5, 4, 8, 6).Label("Load").Print()` | yes |
| How often values come (histogram) | `new Histogram(1.2, 1.9, 2.1, 2.4, 3.3).Unit(" kg").MarkMiddle().Print()` | yes, it finds round steps by itself |
| Boxes and arrows | `new FlowChart().Link("Build", "Test").Link("Test", "Deploy", "ok").Print()` | yes, a list when the window is too narrow for boxes |
| A flow chart written in Mermaid | `FlowChart.FromMermaid("flowchart LR\nA[Cart] --> B{Paid?}").Print()` | partly: graph and flowchart; frames around groups are not drawn, only their boxes |
| Pie, log axis, second axis | – | no |

## Layout

| What | How | State |
|---|---|---|
| Frame | `new Pane("12 deploys", "0 errors").Title("Today").Footer("live").Print()` | yes, 20 looks |
| Side by side | `new Columns(new Pane("left"), new Pane("right")).Print()` | yes, below each other in a narrow window |
| Many short texts in even columns | `new Columns(names).Auto().Print()` | yes, as many columns as fit |
| Below each other | `new Stack("one", new Pane("two")).Gap(1).Print()` | yes |
| As many columns as fit | `new Grid().Cells(servers, s => s.Name).Print()` | yes, from the top to the bottom as `ls` does it |
| Rows and columns | `new Grid().Columns(12, "*").Row("Name", "api-1").Row("Zone", "Leeds").Print()` | yes |
| Parts of a window with names | `new Split("title", "main").Area("title", a => a.Size(1)).Show("title", "Shop").Height(6).Print()` | yes, parts can hide and show again |
| Middle, right, space around | `new Place("Ready").Center().Middle().Height(5).Print()` | yes |
| Tree | `new Tree("shop").Add("src", n => n.Leaf("a.cs", "b.cs")).Leaf("readme").Print()` | yes |
| Tree from data | `Tree.FromPaths(["src/a.cs", "src/b.cs"]).Print()` | yes, an item below itself ends with ↺ |
| Everything in everything | `new Pane(new Columns(new Tree("a").Leaf("b"), new Badge("ok"))).Print()` | yes, questions and progress too |
| Your own component, made of others | `new Pane(new Lamp("Office", true)).Print()` | yes |
| Your own component, drawn with a pen | `new Pane(new Stairs(4)).Print()` | yes, lines that meet get the right corners |
| Your own frame | `new Pane("12 ships").Style(PaneStyle.From("◆═◆", "║ ║", "◆═◆")).Print()` | yes; a table takes only the lines of the library |
| Your own method of `UI` | `UI.Lamp("Office")` | yes, with `extension(UI)` |

`Lamp` and `Stairs` are components of your own. [Make your own](EXTENDING.md) shows more, also questions, spinners and languages:

```csharp
public sealed class Lamp(string room, bool on) : UiPart
{
    protected override UiComponent Build() => on ? UI.Line(room).Success(" ● on") : UI.Line(room).Muted(" ○ off");
}

public sealed class Stairs(int steps) : UiDrawing
{
    protected override void Draw(Pen pen)
    {
        for (int i = 0; i < steps; i++) pen.Box(i * 3, steps - 1 - i, 4, 2 + i);
    }
}

public sealed class Dice() : CustomPrompt<int>("Your number")
{
    private int _number = 1;

    protected override bool Key(ConsoleKeyInfo key)
    {
        if (key.KeyChar is < '1' or > '6') return false;
        _number = key.KeyChar - '0';
        return true;
    }

    protected override UiComponent Draw() => $"[ {_number} ]";

    protected override string? Check(out int number) => (number = _number) > 0 ? null : "Press 1 to 6";
}

public static class MyUi
{
    extension(UI)
    {
        public static void Lamp(string room) => new Lamp(room, true).Print();
    }
}
```

## Code, data and errors

| What | How | State |
|---|---|---|
| Code in colors | `UI.Code("var x = 1; // one", "csharp")` | yes, 30 languages |
| Your own language for code | `CodeLanguages.Add("hcl", l => l.Keywords("resource module").Comments("#"))` | yes, `Like("csharp")` starts with a known one |
| Line numbers, marked lines, notes | `new CodeBlock("int a;\nint b;", "csharp").LineNumbers().Highlight(2).Note(2, 5, "not used").Print()` | yes |
| JSON | `UI.Json(json)` | yes, a mistake gets a mark; into a pipe or a file it stays valid JSON |
| JSON of an object | `UI.Json(servers[0])` | yes, names as on the web and enums as words, or your own `JsonSerializerOptions`; a native program gives `MyJson.Default.Server` too |
| Any object with everything in it | `UI.Dump(servers)` | yes, with depth, hidden names and circles |
| What changed | `UI.Diff("port = 8080", "port = 9090")` | yes, also side by side, by word and from a patch |
| Markdown | `UI.Markdown("# Title\n\n- **one**\n- two")` | yes |
| Markdown that arrives in parts | `string answer = await UI.Markdown(names.ToAsyncEnumerable())` | yes, finished paragraphs move up, only the last one is drawn again |
| Pictures in Markdown | `new Markdown("![Our logo](logo.png)").Pictures(".").Print()` | partly: PNG, JPEG, GIF and BMP files in a folder, never from the web |
| Table of contents | `new Markdown("# Shop\n## Start\n## End").Contents().Print()` | yes, as a tree |
| Bytes | `new HexView(new byte[40]).Mark(4, 2, "size").Print()` | yes, with marks, and equal rows are one |
| Errors | `UI.Error(error)` | yes, your own lines first and all inner errors; lines that repeat are counted |
| Every error that nobody catches | `UI.CatchErrors(e => e.Hide("Shop.Generated"))` | yes, exit code 1, and the terminal is given back |
| Errors with the code around the line | `new ExceptionView(error).Code().Print()` | yes, when the source is there |
| Paths that become shorter | `new TextPath("/Users/ann/projects/shop/src/Order.cs").Width(24).Print()` | yes |
| Colored output of another program | `UI.Ansi("\e[31mred\e[0m").InPane("git").Print()` | yes |
| The same without its colors | `string text = UI.Ansi("\e[31mred\e[0m").PlainText` | yes, blanks and tabs stay |

## Big letters and pictures

| What | How | State |
|---|---|---|
| Big letters | `UI.Banner("Hello")` | yes, smaller letters in a narrow window |
| Colors and looks | `new Banner("12:45").Style(BannerStyles.Shadow).Gradient(Gradient.Sunset).Print()` | yes: slanted, raised, with depth, thin lines, a shadow in any direction and more |
| A title that moves | `new Banner("Ship it").Style(BannerStyles.Slant).Play()` | yes: a light, letter after letter or flowing colors; a pipe gets the finished picture |
| Other letters | `new Banner("Hi").Font(BannerFonts.Small).Print()` | yes, `BannerFont.Load("name.flf")` reads a font file |
| Lines, circles, curves | `new Canvas(30, 12).Circle(8, 6, 5).Line(16, 10, 28, 2, Tone.Success).Print()` | yes |
| A picture from code | `Picture.From(24, 12, (x, y) => UiColor.Rgb((byte)(x * 10), (byte)(y * 20), 120)).Print()` | yes |
| A picture from a file | `Picture.Load("logo.png").Print()` | partly: PNG, JPEG, GIF and BMP, no WebP; photos stand upright, with 256 or 16 colors they are mixed from dots |
| Part, turn, tile and background of a picture | `Picture.Load("logo.png").Turn(90).Cover(20, 6).On("#ffffff").Print()` | yes; `Cut(x, y, width, height)` in pixels |
| A GIF that moves | `UI.Live(Picture.Load("boat.gif"), () => Thread.Sleep(300))` | yes, and all of it is in the window; a pipe gets its first picture |
| Looks of a picture | `Picture.Load("logo.png").Style(PixelStyles.Quarter).Print()` | yes; without a look every character gets the block that fits best |
| Pictures in a full window | `UI.FullScreen(() => new Pane(Picture.Load("logo.png")).Title("Logo"))` | yes: with real pixels where the terminal knows them, also while the page scrolls and below a dialog; blocks in tmux, through SSH, in a browser and while a picture changes |
| QR code | `new QrCode("https://example.com").Print()` | yes |

## While your program works

| What | How | State |
|---|---|---|
| Spinner with a result | `UI.Status("Connecting", () => Thread.Sleep(50))` | yes, `await` works too |
| Quiet bars where the content will be | `UI.Live(live => { live.Show(new Skeleton(3)); live.Show("ready"); })` | yes, also in the shape of a component: `Skeleton.Of` |
| Spinner that leaves no line | `UI.Status("Connecting", status => status.LeaveNothing())` | yes |
| Spinner that you end yourself | `using (var status = UI.Status("Connecting")) status.Ok("Connected")` | yes |
| Progress bar | `UI.Progress("Copying", 3, task => { for (int i = 0; i < 3; i++) task.Advance(); })` | yes |
| Several tasks, also below another task | `UI.Progress(p => { p.Add("Copy", 10).Value(10); p.Add("Pack", 5).Fail("no space"); })` | yes, with failed, skipped and a warning |
| Sizes for a download | `UI.Progress(p => p.Bytes().Add("app.zip", 48_200_000).Value(48_200_000))` | yes, with the speed and the time that is left |
| Other columns | `UI.Progress(p => p.Columns(c => c.Name().Bar().Bytes().Speed()).Add("Load", 100).Value(100))` | yes |
| Go through a list | `foreach (string name in UI.Track("Copying", names)) Thread.Sleep(5)` | yes |
| A loop in a loop | `foreach (string zone in UI.Track("Zones", names)) foreach (var server in UI.Track(zone, servers)) Thread.Sleep(2)` | yes, the inner line goes away at its end |
| Many items at the same time | `await UI.Together("Loading", names, (name, stop) => Task.Delay(5, stop), most: 2)` | yes, with results in the order of the items |
| Good and failed pieces in one bar | `UI.Progress("Test", 100, task => task.Advance(97).Advance(3, Tone.Error))` | yes, with the sum at the end |
| Keys while it runs | `UI.Progress(p => p.On("s", "stop", () => { }).Add("Copy", 1).Advance())` | yes |
| Read a file or a download | `new MemoryStream(new byte[9000]).TrackRead("Download").CopyTo(Stream.Null)` | yes, `UI.Download(address, path)` does it in one line |
| Write a file or an upload | `new MemoryStream(new byte[9000]).CopyTo(new MemoryStream().TrackWrite("Upload", 9000))` | yes |
| Give the progress to other code | `UI.Progress("Copy", 3, task => { IProgress<double> report = task; report.Report(3); })` | yes |
| Another program | `UI.Run("Checking the version", "dotnet", "--version")` | yes, with its last lines; after an error with all of them |
| Steps of a job | `new TaskList().Add("Restore", () => { }).Add("Test", () => { }).Retry(2).Run()` | yes, groups, at the same time, skip, stop |
| Take back what was done when a later step fails | `new TaskList().Add("Copy", () => { }).Undo(() => { }).Add("Upload", () => { }).Retry(3, TimeSpan.FromSeconds(2)).Run()` | yes |
| Any picture that changes | `UI.Live(live => { live.Show("one"); live.Show(new Pane("two")); })` | yes; a picture that is higher than the window is cut while it moves and whole at the end |
| Write while something moves | `UI.Live("working", () => Console.WriteLine("a line above"))` | yes, also a text without a line end, and in a handler for Ctrl+C |
| Ask while something moves | `UI.Status("Working", () => UI.Confirm("Go on?"))` | yes |
| Progress in the tab or taskbar | `UI.TabProgress = true` | yes, by itself in the terminals that can do it |
| The tab says that the program works, waits for an answer, is done or went wrong | `if (UI.Terminal.HasTabState) UI.Status("Backup", () => { })` | yes, by itself in the terminals that want to know it, for example iTerm2; after an error with the reason |
| The title of the window | `UI.WindowTitle = $"Backup {40}%"` | yes, the old one comes back at the end, also after Ctrl+C and after an error |
| 23 spinners | `new Spinner("Loading").Style(SpinnerStyles.Moon).Print()` | yes |
| Your own icons that move | `UI.Status("Loading", status => status.Spinner("◐", "◓", "◑", "◒"))` | yes: signs, emoji and words, also in a progress, a list of steps and `cui spin` |
| Your own icons at the end | `UI.Status("Loading", status => status.Signs("🎉", "🚧", "💥"))` | yes: good, with a warning, with an error; also in a progress and a list of steps |
| Your own spinner as a style | `new Spinner("Loading").Style(SpinnerStyle.From("<", "^", ">", "v")).Print()` | yes |
| Your own progress column | `UI.Progress(p => { p.Columns(c => c.Name().Show(t => new Badge($"{t.Progress:0}"))); p.Add("Copy", 9).Value(9); })` | yes, any component |
| How long some work takes | `UI.Time("Build", () => { })` | yes, the time runs beside the text and one line stays; also with a result and with `await` |
| The parts of the work | `UI.Time("Build", time => { time.Lap("Restore"); time.Lap("Compile"); })` | yes |
| A stopwatch | `new TimeCounter("Training").Tenths().Pause().Start().Lap("Round 1").Stop().Print()` | yes, 9 looks; it moves by itself in a live picture and in a full screen |
| How much time is left | `UI.Countdown("The server starts again", TimeSpan.FromSeconds(2), TimeCounterStyles.Ring)` | yes, it waits and leaves nothing |
| A call at the end of a countdown | `new TimeCounter("Tea").Down(TimeSpan.FromMinutes(4)).OnEnd(() => UI.Ok("The tea is ready")).Print()` | yes |
| A card with a time that runs | `new StatCard("Running for", new TimeCounter()).Print()` | yes |

## Log

| What | How | State |
|---|---|---|
| Lines with time, level and values | `UI.Log.Info("Server started", ("port", 5000))` | yes |
| Errors, categories, fixed values | `UI.Log.From("Orders").With("id", 7).Error("Not paid", error)` | yes |
| Lowest level, other looks | `UI.Log.Copy().Level(LogKind.Warning).Style(LogStyles.Pills).Warn("Slow")` | yes |
| Lines for programs | `UI.Log.Copy().Style(LogStyles.Json).Info("Paid", ("id", 7))` | yes, JSON, or `name=value` with `LogStyles.Fields` |
| Inside another component | `new LogView(5).Add(LogKind.Info, "Started").InPane("Log").Print()` | yes, without a number as high as its area; `.Scroll()` goes up to the last 10,000 lines |
| Logging of .NET (`ILogger`) | – | yes, with the package `Consolette.Logging`: `builder.Logging.AddConsolette()` |
| Into a file | `UI.Log.Copy().AlsoTo("app.log").Info("Saved")` | yes, text or JSON lines, also several logs and programs into the same file; files are not split by day or size |

## Questions

`Member` is a class of the program:

```csharp
public sealed class Member
{
    public string Name { get; set; } = "";
    public int Age { get; set; } = 18;
    public DayOfWeek Training { get; set; }
}
```

| What | How | State |
|---|---|---|
| A text | `string name = UI.Ask("Name")` | yes, with all usual keys for editing |
| Default, hint, check | `UI.Ask("Name", "Ann", validate: x => x.Length < 2 ? "Too short" : null)` | yes |
| Numbers, dates and other types | `int port = UI.Ask("Port", 8080)` | yes, also 1,234.50, 1.234,50 and 28.12.2026; what is not clear, for example 3/4/2026, is refused with a message |
| Limits, steps and a unit | `new NumberBox<decimal>("Price").Range(0, 100).Step(0.5m).Unit("€").Ask()` | yes |
| Suggestions and older answers | `new TextBox("City").Suggest(names).History(new List<string>()).Ask()` | yes, as a list, for the word at the cursor too |
| Suggestions with a text beside them | `new TextBox("Command").Suggest(("add", "Adds an item"), ("list", "Shows all items")).Ask()` | yes, your own objects too: `Suggest(items, x => x.Name, x => x.Help)` |
| Older answers after the end of the program | `new TextBox("Query").History("shop").Ask()` | yes, the last 500 in the folder of the user, Ctrl+R searches |
| Code in colors while typing | `new TextBox("Query").Language("sql").Ask()` | yes, `TextArea` too |
| A line below the field | `new TextBox("Name").Preview(x => $"{x.Length} letters").Ask()` | yes, any component |
| Take back what was typed | `new TextBox("Title").Ask()` | yes, in every text: Ctrl+_ or Alt+Z, on Windows also Ctrl+Z; Alt+Shift+Z does it again |
| Mark, copy and cut what is typed | `new TextBox("Title").StartWith("Release notes").Ask()` | yes, in every text: Shift and an arrow, Ctrl+A twice for all of it, then Ctrl+C, Ctrl+X, Ctrl+V |
| Only certain answers | `new TextBox("City").OneOf(names).Ask()` | yes |
| A pattern such as 9999-99 | `new TextBox("Phone").Pattern("+353 ## ### ####").Ask()` | yes, # is a digit, ? a letter, * both |
| A check that takes time | `new TextBox("User").ValidateAsync(async x => { await Task.Delay(1); return null; }).Ask()` | yes |
| Password | `UI.AskPassword()` | yes |
| A new password | `string secret = new PasswordBox("New password").Twice().Peek().Ask()` | yes, Ctrl+T shows it |
| Yes or no | `UI.Confirm("Deploy now?", defaultToYes: true)` | yes, one key is enough |
| Before something that cannot be undone | `UI.Confirm("Delete the database?", mustType: "prod")` | yes, keys from before the question do not count |
| Press any key, with a time limit | `UI.WaitForKey("Restarting, a key stops it", TimeSpan.FromSeconds(10))` | yes, in a pipe it goes on at once |
| One of a list, typing filters | `UI.Select("City", names, "Leeds")` | yes, the last text is where it starts |
| The values of an enum | `UI.Select("Day", DayOfWeek.Friday)` | yes, also `UI.SelectMany<DayOfWeek>("Days")` |
| A text for an empty list | `new Select<string>("City").Items(names).WhenEmpty("No cities yet.").TryAsk(out _)` | yes, nobody is asked then |
| Two questions at the same time | `await Task.WhenAll(Task.Run(() => UI.Ask("Name")), Task.Run(() => UI.Ask("City")))` | yes, one after the other, in the order in which they came |
| Your own keys in a list | `new Select<string>("City").Items(names).On("Ctrl+D", "delete", (list, x) => list.Remove(x)).Ask()` | yes, in tables too |
| Groups and folders that open | `new Select<string>("Folder").Items(".").Children(Directory.GetDirectories).Folded().Ask()` | yes, typing finds closed items too |
| A new item from the typed text | `new MultiSelect<string>("Tags").Items(names).OrNew(x => x).Ask()` | yes |
| Bring items into an order | `UI.Arrange("Most important first", names)` | yes |
| Groups, texts, closed items | `new Select<string>("City").Items(names).Describe(x => "UK").Disable(x => x == "Leeds" ? "full" : null).Ask()` | yes |
| Keys and a preview | `new Select<string>("City").Items(names).Shortcuts().Preview(x => new Pane(x)).Ask()` | yes |
| Several of a list | `new MultiSelect<string>("Cities").Items(names).Min(1).Max(2).Ask()` | yes, groups too |
| Search in many items | `UI.Search("City", names)` | yes |
| Items from a server | `new SearchBox<string>("City").Source(async (text, stop) => { await Task.Delay(1, stop); return names; }).Ask()` | yes, the user goes on typing |
| A row of a table | `var server = UI.Pick("Which server?", servers)` | yes, 100,000 rows too; typing filters, Ctrl+S sorts |
| Several rows of a table | `var some = UI.PickMany("Restart", servers)` | yes |
| A day, days, a time | `DateOnly day = UI.PickDate("Delivery")` | yes, also `PickDates`, `PickTime` and `PickDateTime` |
| A number on a line, two numbers | `int volume = UI.Slide("Volume", 0, 100)` | yes, `UI.SlideRange` for from and to |
| A switch, several switches | `new Toggles("Settings").Add("Dark", true).Add("Sounds").Ask()` | yes, `UI.Toggle` for one |
| Stars | `int stars = UI.Rate("How was it?")` | yes |
| A color | `UiColor color = UI.PickColor("Accent")` | yes |
| A file or a folder | `string file = UI.PickFile("Picture", "*.png")` | yes, with a preview; `UI.PickFiles` and `UI.PickFolder` |
| A long text | `new TextArea("Notes").Ask()` | yes, with undo, a selection, and the editor of the user on Ctrl+O |
| A chat | `new TextArea("You").EnterSends().Ask()` | yes, Ctrl+J, Alt+Enter or Shift+Enter starts a new line |
| Paste a long text | `new TextArea("Article").Ask()` | yes, a million letters in less than a second; no letter or line end of it is a key, in a full screen too |
| Form | `new Form("User").Text("name", "Name").Number("age", "Age").Ask()` | yes |
| Pages, and a way back | `new Form("App").Page("Basics").Text("name", "Name").Page("Place").Text("city", "City").Ask()` | yes, each page is checked before the next one |
| A field only when it is needed | `new Form("App").Toggle("web", "Web?").Text("host", "Host").When(a => a.Yes("web")).Ask()` | yes, pages too |
| A list that depends on an answer | `new Form("Trip").Select("city", "City", names).Select("part", "Part", a => a.Text("city").Split('a')).Ask()` | yes |
| Fill a class or a record of your own | `Member member = UI.Fill<Member>("New member")` | yes, the types choose the questions; `[Required]`, `[Range]`, `[Display]`, `[Compare]` and `IValidatableObject` are used, `[Flags]` are chosen one by one, and a list of simple values is a line with commas |
| Change an object, only some properties | `new Form<Member>("Profile", new Member()).Text(m => m.Name).Select(m => m.Training).Ask()` | yes, a record comes back as a new one |
| Your own question | `new Dice().Default(3).Validate(n => n < 6, "Too high").Ask()` | yes, three methods, `Dice` is shown above |
| Your own words, keys and time limit | `new Confirm("Go?").Yes("Ship it").No("Wait").Timeout(TimeSpan.FromSeconds(9)).Default(true).Ask()` | yes |
| Cancel without an exception | `if (new TextBox("Name").TryAsk(out string? answer)) UI.Ok(answer)` | yes |
| Without blocking, with a stop signal | `await UI.AskAsync("Name", cancellationToken: CancellationToken.None)` | yes |
| Answers from a pipe | `echo Ann \| shop` | yes, one line for each question; what is missing is asked on the terminal |

## The whole window

| What | How | State |
|---|---|---|
| A picture until q is pressed | `UI.FullScreen(() => new Pane("Hello").Expand())` | yes, follows the size of the window |
| Draw again every second | `UI.FullScreen(() => new Pane("Hello"), every: TimeSpan.FromSeconds(1))` | yes |
| Your own keys | `UI.FullScreen(s => { do s.Show("Press x"); while (s.ReadKey().Key != ConsoleKey.X); })` | yes |
| Keys with names | `UI.FullScreen(() => "Hello", keys => keys.On("r", "reload", () => UI.Toast("Loaded")))` | yes: said once, they work, stand in the last line, `?` shows all and Ctrl+P finds them |
| Several parts that work | `UI.FullScreen(new Stack(new Select<string>("Page").Items(["a", "b"]), new TextBox("Name")))` | yes, Tab goes from one to the next; your own parts too, with `IKeyTaker` |
| Scroll something in an area | `new Split("log").Show("log", UI.Line("a long text").Scroll()).Print()` | yes, every component |
| With `await` | `await UI.FullScreen(async s => { s.Show("Loading"); await Task.Delay(9, s.Stopped); s.Show("Ready"); await s.ReadKeyAsync(); })` | yes, and every thread can ask for a new picture with `Refresh` |
| What moves by itself | `UI.FullScreen(() => new Stack(new Spinner("Loading"), new ProgressBar("Reading").NoEnd(), new Skeleton(3)))` | yes: a spinner, a bar without an end, a skeleton and a clock move while nobody presses a key |
| Steps that run in a window | `await UI.FullScreen(async s => { var steps = new TaskList().Add("Build", () => { }); s.Show(steps.InPane("Deploy")); await steps.RunAsync(); await s.ReadKeyAsync(); })` | yes, a `Progress` too: the picture follows the work |
| A board with live data | `var load = new LineChart(); using var clock = new Timer(_ => load.Add("CPU", 40), null, 0, 500); UI.FullScreen(load)` | yes: every thread can change a chart, a table, a log, a grid, a bar, a progress, steps or what an area shows, and the picture follows |
| Rows that get new values while somebody looks | `new DataGrid<string>(names).Id(name => name).Replace(names).Print()` | yes: `Id` says what a row is known by, for example its number, and the cursor, the marks and the check marks go with it |
| Give the terminal to another program | `UI.FullScreen(() => "notes", keys => keys.On("e", "edit", () => { using (UI.Pause()) System.Diagnostics.Process.Start("vi")?.WaitForExit(); }))` | yes: it gets every key and Ctrl+C, and then the window is there as before; the same while something moves |
| Clicks | `UI.FullScreen(() => new Select<string>("Page").Items(["a", "b"]), keys => keys.Mouse())` | yes: rows, tabs, heads of columns, check marks, branches, days, sliders, stars, fields, buttons and the names of the keys; two clicks are Enter, and the wheel scrolls what is below the pointer |
| Click on something of your own | `UI.FullScreen(() => new Pane("Reload").OnClick(() => UI.Toast("Loaded")), keys => keys.Mouse())` | yes, on every component |
| Do something with the row that was clicked | `UI.FullScreen(new DataGrid<string>(names).OnClick(name => UI.Toast(name)), keys => keys.Mouse())` | yes, one click is enough |
| Do something with Enter | `UI.FullScreen(new Select<string>("Page").Items(names).OnAnswer(page => UI.Toast(page), "open"))` | yes, with every question: two clicks do the same, the question stays, and the last line says "Enter open" |
| A menu with the right button | `UI.FullScreen(() => new Pane("Orders").OnMenu(menu => menu.Add("Export", () => UI.Toast("Saved"))), keys => keys.Mouse())` | yes, on every component: it opens at the pointer, and with Shift+F10 at the cursor |
| A menu for every row | `UI.FullScreen(new Select<string>("Page").Items(names).OnMenu((menu, page) => menu.Add("Open", () => UI.Toast(page)).Line().Add("Delete", "Del", () => { }, Tone.Error)), keys => keys.Mouse())` | yes, in lists, trees and tables, filled anew each time |
| A hint beside the pointer | `UI.FullScreen(() => new Pane("Reload").Hint("Loads the data again"), keys => keys.Mouse())` | yes, on every component: after half a second, and F1 shows the one of the active part |
| Lines that the user can move | `UI.FullScreen(() => Split.Columns("files", "text").Movable(), keys => keys.Mouse())` | yes, between the areas of a `Split`: with the mouse, or with Tab and the arrows; `Sizes` keeps them for the next time |
| Mark typed text with the mouse | `UI.FullScreen(() => new TextArea("Notes").StartWith("Call Ann"), keys => keys.Mouse())` | yes: pull the pointer over it, two clicks take a word and three the line, Shift and a click everything up to there |
| Move, sort and filter in a table | `UI.Browse(servers)` | yes |
| Read a long entry of a table to its end | `new DataGrid<string>(names).Details(name => $"All about {name}").Browse()` | yes: Enter shows it beside the table or below it, and when it is longer than that, the next Enter on the whole window, where it scrolls and `/` searches in it |
| Copy rows of a table into a spreadsheet | `UI.Browse("Servers", servers)` | yes: Shift and the arrows, Ctrl+A or the mouse mark them, Ctrl+C copies them with tabs between the cells; `MarkedItems` has them for a key of your own |
| Open and close a tree with the keys | `UI.Browse(Tree.FromPaths(["src/a.cs", "src/b.cs"]))` | yes: → opens, ← closes, `+` and `-` do it with all; in every other window too, without a line of code |
| Open and close JSON or an object | `UI.Browse(JsonView.From(json).Depth(1))` | yes, also what `Depth` and `MaxItems` have left out; `new ObjectView(servers).Browse()` is the same |
| Fold from the program | `JsonView.From(json).Fold("tags").Print()` | yes; `tree.Find("src")?.Fold()`, `FoldAll()`, and `OnToggle` and `OnChoose` say what the user does |
| Read a long text | `UI.Pager("Manual", new Markdown("# Manual"))` | yes, with search, and `o` shows the headings of a Markdown text |
| Read a text that grows | `new Pager().Follow().Add("Started").Show()` | yes, it says how many new lines there are; `await UI.Pager(lines)` takes an `IAsyncEnumerable<string>` |
| A table that grows | `new DataGrid<string>([]).Follow().Add("Started").Browse()` | yes, from every thread; it stays at the newest row until the user goes up, then it counts the new ones |
| Ask from a key or from another thread | `UI.FullScreen(() => "Hello", keys => keys.On("n", "new", () => UI.Ask("Name")))` | yes, in the last rows of the picture; Esc goes back to it. What others print comes after the window |
| A question on top of the picture | `UI.Dialog("Delete it?", "This cannot be undone.", tone: Tone.Error)` | yes, dialogs on dialogs too |
| A short message in the corner | `UI.Toast("Saved")` | yes |
| A list of all commands | `UI.Palette(p => p.Add("Save", "Ctrl+S", () => { }))` | yes, typing filters; on a full screen Ctrl+P opens it |
| Parts that open and close | `new Accordion().Add("Network", "ok", open: true).Add("Disk", "72 %").Print()` | yes, one alone is a `Section` |
| A setup on one line | `UI.Guide("New project", g => g.Ok("Folder made"))` | yes |

## Save and test

| What | How | State |
|---|---|---|
| Save a component | `new Pane("12 deploys").Save("today.svg")` | yes: svg, html, md, txt, ansi. No png |
| Save everything that is printed | `UI.Record(() => { UI.Heading("Report"); UI.Table(servers); }).Save("report.html")` | yes, also with `await` |
| A film that plays by itself | `UI.Film(() => UI.Ok("Saved")).Save("saved.svg")` | yes: svg without a script, or cast; with typed keys. No gif |
| Text or HTML for your own code | `string html = new Pane("Hello").ToHtml()` | yes, also `ToText`, `ToAnsi`, `ToSvg` |
| Test with keys | `UI.Test(() => UI.Ok(UI.Ask("Name")), keys => keys.Type("Ann").Enter()).Contains("Ann")` | yes; `keys.Wait(3)` lets three seconds pass at once |
| Test what moves | `new MemoryScreen(60, 10).Run(() => UI.Progress("Copy", 4, t => t.Advance(4)))` | yes |

## Programs with commands

| What | How | State |
|---|---|---|
| Commands, arguments, options | `UI.App("shop", "A shop").Command("add", "Adds", c => c.Argument<string>("name", "Name").Option("count\|n", "How many", 1).Do((name, count) => UI.Ok(name))).Run(["add", "pear", "-n", "3"])` | yes, up to 8 values with their types |
| Yes/no, counted, repeated, pairs | `UI.App("a", "A").Flag("force\|f", "No question").Count("verbose\|v", "More").Do((f, v) => UI.Ok($"{f} {v}")).Run(["-fvv"])` | yes, `--no-force` too |
| Checks | `UI.App("a", "A").Option("port", "Port", 80).Range(1, 65535).Do(p => UI.Ok($"{p}")).Run(["--port", "443"])` | yes, also files, folders and a fixed list |
| Value from the environment | `UI.App("a", "A").Option("token", "Token", "none").FromEnvironment("SHOP_TOKEN").Do(t => UI.Ok(t)).Run([])` | yes |
| Commands in commands | `UI.App("a", "A").Command("user", "Users", u => u.Command("list", "All", c => c.Do(() => UI.Ok("Ann")))).Run(["user", "list"])` | yes |
| Help, version, "Did you mean" | `UI.App("a", "A").Version("1.2").Do(() => { }).Run(["--help"])` | yes |
| Tab completion | `Console.WriteLine(UI.App("a", "A").Do(() => { }).CompletionScript("zsh"))` | yes: zsh, bash, fish, PowerShell |
| Its own shell | `UI.App("a", "A").Command("list", "All", c => c.Do(() => UI.Ok("Ann"))).Shell("a> ").Run([])` | yes, with suggestions, colors, history and help |
| Exit codes, errors, Ctrl+C | `UI.App("a", "A").OnError(e => 3).Do(() => 0).Run([])` | yes |
| Test a command line | `UI.App("a", "A").Do(() => UI.Ok("done")).Test("").Output.Contains("done")` | yes |
| Data for other programs | `UI.App("a", "A").Json().Command("list", "All", c => c.Do(() => UI.Table(["Name"], [["Ann"]]))).Run(["list", "--json"])` | yes: tables, lists, trees and objects; everything else goes to the error stream |
| A description for other programs | `UI.App("a", "A").Json().Command("add", "Adds", c => c.Option("count", "How many", 1).Do(n => { })).Run(["--help", "--json"])` | yes: every command, what each value can be, examples and exit codes |
| Tools for AI agents | `UI.App("a", "A").Mcp().Command("list", "All", c => c.ReadOnly().Do(() => UI.Ok("Ann"))).Run(["mcp"])` | yes: every command is a tool of the Model Context Protocol, `ReadOnly()` says that one changes nothing |

## Terminals, pipes and build servers

| What | How | State |
|---|---|---|
| Plain text in a pipe or a file | `shop list \| less` | partly: tables keep 80 columns and long texts break into rows, set `COLUMNS=200` for more |
| Moving parts become short lines | `CI=true shop deploy` | yes |
| Colors on or off | `NO_COLOR=1 shop list` | partly: a build server gets no colors without `FORCE_COLOR=1` |
| Colors of the terminal | `UI.Output = UiOutput.Console.WithColors(ColorMode.TrueColor)` | partly: Windows and some terminals over ssh get only 16 colors by themselves; an error is red there too, but a theme is made of those 16 |
| Only ASCII characters | `UI.Theme = UiThemes.Classic.WithAsciiGlyphs()` | yes, every component; you switch it on yourself |
| Words and no drawings, for a screen reader | `UI.Plain = true` | yes, every component, and a window says after a key only what is new; `ACCESSIBLE=1` does it from outside |
| The same for an AI agent in a terminal | `UI.Say(UI.Terminal.Agent ?? "a person")` | yes, by itself: a moving picture would be hundreds of lines for it; in a pipe, in tmux and in a test nothing changes |
| Another word in the texts of the library | `UI.Words["move"] = "go"` | yes, every text; [WORDS.md](WORDS.md) has them all |
| The texts of the library in another language | `UI.Words.Add("es", new() { ["move"] = "mover" })` | yes, you bring the words; `UI.Language = "es"` turns them on, `"auto"` takes the language of the user |
| Light or dark by itself | `UI.Theme = UiThemes.Auto` | yes, it asks the terminal; not over ssh |
| What the terminal can do | `UI.Terminal.Print()` | yes |
| Copy to the clipboard | `if (UI.Copy("abc")) UI.Muted("Copied")` | yes, in terminals that can do it, over ssh too |
| A message on the desktop | `UI.Notify("Backup", "1,204 files are safe")` | yes, in terminals that can do it, and only when nobody looks at the window |
| Call somebody who has waited long | `UI.NotifyAfter = TimeSpan.FromSeconds(30)` | yes, when the program is done, goes wrong or asks something; `CONSOLETTE_NOTIFY=30` does it for every program |
| From a script without C# | `cui ask "Name"` | yes, `cui` works in zsh, bash, fish and PowerShell, with questions, forms, tables, charts, logs and a pager. `cui examples` shows each with a picture |
| The output of another program | `cui show servers.csv` | yes, also `docker ps \| cui show`: columns, CSV and lists in JSON become a table, patches and other JSON get colors, and every other text stays |
| Tables for the commands you use every day | `cui init zsh --keys --show df,ps` | yes, in zsh, bash, fish and PowerShell; in a pipe and in a file nothing changes |
| Rows from a script under headings | `cui table --file hosts.csv --group region` | yes, also with `--total` |
| Objects of PowerShell | – | yes, `Get-ChildItem \| Show-UI` has the columns that PowerShell shows, and `Select-UI` gives the chosen objects back |
| Write to the error stream | `UI.WriteTo(UiOutput.Error, () => UI.Error("No connection"))` | yes |
| Write into a stream or a writer of your own | `UI.WriteTo(UiOutput.To(new StringWriter(), width: 60), () => UI.Table(servers))` | yes, like a pipe: every line stays |
| A program in the browser, for several people at the same time | `await UI.Serve(() => UI.Ok("Hello"))` | yes, on a phone too, and the program does not change; `server => server.Network()` lets other computers in, see [In the browser](GUIDE.md#in-the-browser) |
| A terminal over another connection, for example ssh | `UI.WriteTo(UiOutput.Terminal(new MemoryStream(), new MemoryStream()), () => UI.Ok("Hello"))` | yes, with questions, what moves and a full screen; the server itself is your part. Through `sshd` every program works as it is, see [Through SSH](GUIDE.md#through-ssh) |
| macOS and Linux | – | yes, tested in real terminals |
| Windows | – | partly: the tests run there, but no one has looked at it in a real window |
| One small file without .NET | `dotnet publish -c Release -r osx-arm64 -p:PublishAot=true` | yes, 1.7 MB for one line, 2.4 MB with a table, see [Small programs](GUIDE.md#small-programs) |
| .NET versions | – | .NET 10 only |
| NuGet package | `dotnet add package Consolette` | yes |
