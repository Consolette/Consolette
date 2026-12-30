using System.Diagnostics.CodeAnalysis;

namespace Consolette.Cli;

/// <summary>One thing that cui can do: the line to type, and its picture.</summary>
/// <param name="Section">The part of the help it belongs to.</param>
/// <param name="Command">The command.</param>
/// <param name="What">What it is good for, in some words.</param>
/// <param name="Line">The line to copy.</param>
/// <param name="Looks">The names for <c>--style</c>.</param>
/// <param name="Print">Prints the picture, with one of the looks or with the usual one.</param>
internal sealed record Sample(string Section, string Command, string What, string Line, Func<IEnumerable<string>> Looks, Action<string?> Print);

/// <summary>The samples behind <c>cui examples</c> and <c>cui styles</c>: every command has at least one.</summary>
internal static class Samples
{
    public static IReadOnlyList<Sample> All { get; } =
    [
        Draws("Data", "show", "The output of a command, in the way that fits it", "docker images | cui show",
            () => Known("REPOSITORY   TAG       IMAGE ID       CREATED       SIZE\npostgres     17        f49abb9855df   2 weeks ago   438MB\nnginx        1.27      a830707172e8   3 weeks ago   192MB\n")),
        Draws("Data", "show", "JSON as a table, when it is a list", "curl -s https://example.com/servers.json | cui show",
            () => Known("""[{"name":"web-1","town":"London","cpu":41},{"name":"mail","town":"Leeds","cpu":12}]""")),
        Runs<TableStyle>("Data", "table", "A table from words, CSV, JSON or a command", typeof(TableStyles), "Name,Region,Load", "api-1,London,41.5", "worker-1,Durham,12.0"),
        Runs("Data", "table", "Sorted, with a sum", "Item,Price", "Tea,3.20", "Coffee,4.10", "Cake,5.50", "--sort", "-Price", "--total", "--style", "Rounded"),
        Runs<KeyValueListStyle>("Data", "list", "Names and values", typeof(KeyValueListStyles), "Host=api-1", "Region=London", "Load=41%"),
        Runs<TreeStyle>("Data", "tree", "Paths or JSON as a tree", typeof(TreeStyles), "src/app/main.cs", "src/app/util.cs", "docs/index.md"),
        Runs<StatCardStyle>("Data", "card", "One important number", typeof(StatCardStyles), "Visitors", "12400", "--change", "8.2"),

        new("Charts", "chart", "Compare numbers", "cui chart api=41 worker=12 db=77", () => DataCommands.ChartLooks, look => Run(["chart", "api=41", "worker=12", "db=77"], look)),
        Runs("Charts", "chart", "Standing bars", "Mon=3", "Tue=7", "Wed=5", "Thu=9", "--standing"),
        Runs("Charts", "chart", "Parts of a whole", "Used=72", "Free=28", "--share"),
        Runs<SparklineStyle>("Charts", "spark", "A chart in one line", typeof(SparklineStyles), "3", "7", "4", "9", "12", "8", "10"),
        Runs<LineChartStyle>("Charts", "line", "How a number changes", typeof(LineChartStyles), "3", "7", "4", "9", "12", "8", "10", "14", "9"),
        Runs<GaugeStyle>("Charts", "gauge", "How full something is", typeof(GaugeStyles), "CPU=41", "Memory=78"),
        Runs<HistogramStyle>("Charts", "histogram", "How often numbers come", typeof(HistogramStyles), "12", "14", "15", "15", "16", "16", "17", "19", "25", "--unit", "ms", "--middle"),
        Runs<HeatmapStyle>("Charts", "heatmap", "Many numbers as colors", typeof(HeatmapStyles), "Day,8h,12h,16h,20h", "Mon,3,9,7,2", "Tue,5,12,8,1", "Wed,2,7,11,4"),
        Runs<CalendarStyle>("Charts", "calendar", "A month with marked days", typeof(CalendarStyles), "2026-12", "--mark", "2026-12-24=Party"),
        Runs<FlowChartStyle>("Charts", "flowchart", "Boxes and arrows", typeof(FlowChartStyles), "Build -> Test -> Deploy: ok", "Test -> Repair: failed"),

        Runs("Text", "say", "Text with colors", "Deploy <bold success>finished</> in <accent>12 s</>"),
        Runs("Text", "ok", "Something worked", "12 files copied"),
        Runs("Text", "warn", "Something needs attention", "The disk is almost full"),
        new("Text", "error", "Something failed, on the error stream", "cui error \"No connection\"", () => [], _ => UI.Error("No connection")),
        Runs<CalloutStyle>("Text", "note", "A message that nobody overlooks", typeof(CalloutStyles), "The certificate ends in 5 days."),
        Runs<PaneStyle>("Text", "pane", "A frame around text or output", typeof(PaneStyles), "The certificate ends in 5 days.", "--title", "web-1"),
        Runs<RuleStyle>("Text", "rule", "A line between two parts", typeof(RuleStyles), "Tests"),
        Runs<BadgeStyle>("Text", "badge", "Small labels", typeof(BadgeStyles), "build=passing", "stable"),
        Runs<ChipsStyle>("Text", "chips", "Words that wrap to the next row", typeof(ChipsStyles), "Travel", "Food", "Music", "Books", "--chosen", "Food"),
        Runs<ColumnsStyle>("Text", "columns", "Texts beside each other", typeof(ColumnsStyles), "The first text", "The second text"),
        Runs<BannerStyle>("Text", "banner", "Very large letters", typeof(BannerStyles), "Hello"),
        Runs<StepsStyle>("Text", "steps", "Where you are in a row of steps", typeof(StepsStyles), "Build", "Test", "Deploy", "--current", "Test"),
        Runs<TimelineStyle>("Text", "timeline", "What happened when", typeof(TimelineStyles), "08:30=Build", "08:42=Tests", "08:55=Deploy"),
        Draws<GuideStyle>("Text", "guide", "The lines of a script on one line", "cui guide start \"New project\"; cui guide ok \"12 files\"; cui guide end Ready", typeof(GuideStyles),
            look => new Guide("New project").Style(look).Run(g => g.Ok("12 files").End("Ready"))),
        Draws<LogStyle>("Text", "log", "A log with time and values", "cui log \"Server started\" port=5000 --category web", typeof(LogStyles), look =>
        {
            UiLog log = UI.Log.Copy().Style(look).From("web");
            log.Info("Server started", ("port", 5000));
            log.Warn("Slow answer", ("took", "2.1 s"));
        }),
        Runs<QuoteStyle>("Text", "quote", "A quotation", typeof(QuoteStyles), "Small steps, every day.", "--by", "Ann"),
        Runs<QrStyle>("Text", "qr", "A QR code for a phone", typeof(QrStyles), "Consolette"),
        Runs<PathStyle>("Text", "path", "A path with colors", typeof(PathStyles), "/home/ann/projects/shop/src/app.cs"),

        Draws<CodeStyle>("Files", "code", "Source code with colors", "cui code Sum.cs", typeof(CodeStyles),
            look => new CodeBlock("int total = 0;\nforeach (int n in numbers) total += n; // the sum\nConsole.WriteLine($\"Total: {total}\");", "cs").Title("Sum.cs").Style(look).Print()),
        Draws<JsonStyle>("Files", "json", "JSON with colors", "curl -s https://example.com/api.json | cui json", typeof(JsonStyles),
            look => JsonView.From("""{"name":"api","ready":true,"ports":[80,443],"owner":{"name":"Ann"}}""").Style(look).Print()),
        Draws<DiffStyle>("Files", "diff", "What changed", "git diff | cui diff", typeof(DiffStyles),
            look => DiffView.Of("timeout: 30\nretries: 2\nlog: info", "timeout: 45\nretries: 2\nlog: info\ncolor: auto").Style(look).Print()),
        Draws<MarkdownStyle>("Files", "markdown", "A Markdown page", "cui markdown README.md", typeof(MarkdownStyles),
            look => new Markdown("# Release\nWith **new** charts and `cui`.\n\n- faster\n- smaller").Style(look).Print()),
        Draws<PixelStyle>("Files", "picture", "A PNG picture", "cui picture logo.png --height 12", typeof(PixelStyles),
            look => Picture.From(48, 16, (x, y) => UiColor.Rgb((byte)(80 + x * 3), (byte)(60 + y * 8), (byte)(230 - x * 2))).Style(look).Print()),
        Draws<HexStyle>("Files", "hex", "The bytes of a file", "cui hex logo.png --rows 2 --find PNG", typeof(HexStyles),
            look => new HexView((byte[])[0x89, .. "PNG\r\n\u001a\n\0\0\0\rIHDR\0\0\u0004\0\0\0\u0002\0"u8]).Find("PNG"u8, "PNG").Style(look).Print()),
        Draws<PagerStyle>("Files", "pager", "A long text with search", "git log --color=always | cui pager", typeof(PagerStyles),
            look => new Pager(string.Join('\n', Enumerable.Range(1, 8).Select(i => $"08:{i:00} request {i} took {i * 7} ms"))).Title("app.log").Style(look).Print()),
        Draws("Files", "highlight", "Colors for any log", "tail -f app.log | cui highlight", () =>
        {
            UI.Highlight("2026-12-24 08:30 GET /api/orders took 23 ms from 10.0.0.7");
            UI.Highlight("2026-12-24 08:31 ERROR no answer after 30 s, retry=true");
        }),

        Asks<PromptStyle>("Ask", "ask", "A text", "name=$(cui ask \"Your name\" --default Ann)", typeof(PromptStyles), look => new TextBox("Your name").Default("Ann").Style(look).TryAsk(out _)),
        Asks<PromptStyle>("Ask", "write", "A long text", "cui write \"What did you change?\" | git commit -F -", typeof(PromptStyles),
            look => new TextArea("What did you change?").StartWith("Faster start\n\n- themes are made on demand").Style(look).TryAsk(out _)),
        Asks<ConfirmStyle>("Ask", "confirm", "Yes or no", "cui confirm \"Deploy to production?\" && ./deploy.sh", typeof(ConfirmStyles), look => new Confirm("Deploy to production?").Style(look).TryAsk(out _)),
        Asks<DialogStyle>("Ask", "dialog", "A text and buttons", "cui dialog \"Save the changes?\" \"2 files are not saved.\" -b Save -b Discard -b Cancel", typeof(DialogStyles),
            look => new Dialog("Save the changes?").Show("2 files are not saved.").Button("Save").Button("Discard").Button("Cancel").Style(look).TryAsk(out _)),
        Asks<SelectStyle>("Ask", "select", "One or several of a list", "env=$(cui select dev staging production --title \"Where to?\")", typeof(SelectStyles),
            look => new Select<string>("Where to?").Items("dev", "staging", "production").Style(look).TryAsk(out _)),
        Asks("Ask", "search", "One of very many", "git ls-files | cui search --title Open", () => new SearchBox<string>("Open").Items("src/app.cs", "src/shop.cs", "docs/start.md").Placeholder("type to search").TryAsk(out _)),
        Asks<SelectStyle>("Ask", "order", "The most important first", "cui order Speed Looks Price --title \"Most important first\"", typeof(SelectStyles),
            look => new Arrange<string>("Most important first").Items("Speed", "Looks", "Price").Style(look).TryAsk(out _)),
        Draws<TableStyle>("Ask", "pick", "A row of a table", "ps aux | cui pick --columns PID,%CPU,COMMAND --take PID", typeof(TableStyles), look => Still(() => Grid("Stop which one?").Style(look).TryAsk(out _), 8)),
        Draws<TableStyle>("Ask", "browse", "Move, sort and filter in a table", "cui browse --file servers.csv", typeof(TableStyles), look => Still(() => Grid("Servers").Style(look).Browse(), 8)),
        Draws("Ask", "file", "A file, with search or from folder to folder", "nano \"$(cui file ~/Projects)\"", () => Still(() => new SearchBox<string>("File").Items("readme.md", "src/app.cs", "src/shop.cs").Placeholder("type to search").TryAsk(out _))),
        Draws("Ask", "folder", "A folder to go to", "cd \"$(cui folder ~/Projects)\"", () => Still(() => new SearchBox<string>("Folder").Items("api", "shop", "shop/src").Placeholder("type to search").TryAsk(out _))),
        Asks<DatePickerStyle>("Ask", "date", "A day", "day=$(cui date \"Delivery\" --min today)", typeof(DatePickerStyles), look => new DatePicker("Delivery").Today(Day(8)).Start(Day(24)).Style(look).TryAsk(out _)),
        Asks<DatePickerStyle>("Ask", "dates", "The first and the last day", "set -- $(cui dates \"Holiday\" --most 14)", typeof(DatePickerStyles),
            look => new DateSpanPicker("Holiday").Today(Day(8)).Default(Day(24), Day(31)).Style(look).TryAsk(out _)),
        Asks<TimePickerStyle>("Ask", "time", "A time", "at=$(cui time \"Backup at\" --default 22:00 --step 15)", typeof(TimePickerStyles), look => new TimePicker("Backup at").Step(15).Default(new TimeOnly(22, 0)).Style(look).TryAsk(out _)),
        Asks<ColorPickerStyle>("Ask", "color", "A color", "accent=$(cui color \"Accent\" --default teal)", typeof(ColorPickerStyles), look => new ColorPicker("Accent").Default(UiColor.Teal).Style(look).TryAsk(out _)),
        Asks<SliderStyle>("Ask", "slide", "A number on a line", "volume=$(cui slide Volume --default 40 --step 5 --unit %)", typeof(SliderStyles), look => new Slider("Volume").Default(40).Step(5).Unit("%").Style(look).TryAsk(out _)),
        Asks<ToggleStyle>("Ask", "toggle", "Switches", "cui toggle Settings dark=on sounds backup=on", typeof(ToggleStyles),
            look => new Toggles("Settings").Add("dark", true).Add("sounds").Add("backup", true).Style(look).TryAsk(out _)),
        Asks<RatingStyle>("Ask", "rate", "Stars", "stars=$(cui rate \"How was it?\")", typeof(RatingStyles), look => new Rating("How was it?").Default(4).Style(look).TryAsk(out _)),
        Asks("Ask", "form", "Many things on one screen", "answers=$(cui form \"New project\" name port:number=8080 env=dev,staging docker=on) || exit; eval \"$answers\"",
            () => new Form("New project").Text("name", "Name").Number("port", "Port", box => box.Default(8080)).Select("env", "Env", ["dev", "staging"]).Toggle("docker", "Docker", true).TryAsk(out _)),

        Draws<SpinnerStyle>("Wait", "spin", "A command behind a spinner", "cui spin \"Loading packages\" -- npm install", typeof(SpinnerStyles), look => UI.Print(UI.Line(string.Join("  ", look.Frames)))),
        Draws<ProgressBarStyle>("Wait", "progress", "A bar that moves with every line", "./copy.sh | cui progress Copying --total 120", typeof(ProgressBarStyles), look => new ProgressBar("Copying", 62).Style(look).Print()),
        Draws<TimeCounterStyle>("Wait", "countdown", "How much time is left", "cui countdown 5m Break && ./next.sh", typeof(TimeCounterStyles), look => new TimeCounter("Break").Down(TimeSpan.FromMinutes(5)).At(TimeSpan.FromSeconds(100)).Style(look).Print()),
        Draws("Wait", "together", "Many commands at the same time", "ls *.png | cui together Shrinking -- convert {} small/{}", () =>
        {
            new ProgressBar("Shrinking", 62).Print();
            UI.Muted("  sea.png");
            UI.Muted("  tree.png");
        }),

        Draws("Tool", "copy", "Into the clipboard, also through ssh", "git rev-parse HEAD | cui copy", () => UI.Ok("Copied")),
        Draws("Tool", "notify", "A message on the desktop", "make; cui notify \"The build is done\"", () => new Pane("The build is done").Title("cui").Print()),
        Draws("Tool", "terminal", "What the terminal can do", "cui terminal", () => UI.Print(UI.Terminal)),
        Runs("Tool", "themes", "Colors for everything", "Dracula", "Nord", "Paper"),
    ];

    // ------------------------------------------------------------------ the ways to draw one

    /// <summary>The picture is what the line prints.</summary>
    private static Sample Runs<TStyle>(string section, string command, string what, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets, params string[] words) where TStyle : class =>
        new(section, command, what, Line(command, words), () => Names<TStyle>(presets), look => Run([command, .. words], look));

    private static Sample Runs(string section, string command, string what, params string[] words) =>
        new(section, command, what, Line(command, words), () => [], look => Run([command, .. words], look));

    /// <summary>The line needs a file, time or another program, so the picture is drawn here.</summary>
    private static Sample Draws<TStyle>(string section, string command, string what, string line, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets, Action<TStyle> draw) where TStyle : class =>
        new(section, command, what, line, () => Names<TStyle>(presets), look => draw(Styles.Of<TStyle>(presets).First(s => look is null || s.Key == look).Value!));

    private static Sample Draws(string section, string command, string what, string line, Action draw) => new(section, command, what, line, () => [], _ => draw());

    /// <summary>The picture is the question before the first key.</summary>
    private static Sample Asks<TStyle>(string section, string command, string what, string line, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets, Action<TStyle> ask) where TStyle : class =>
        Draws<TStyle>(section, command, what, line, presets, look => Still(() => ask(look)));

    private static Sample Asks(string section, string command, string what, string line, Action ask) => Draws(section, command, what, line, () => Still(ask));

    private static IEnumerable<string> Names<TStyle>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets) where TStyle : class => Styles.Of<TStyle>(presets).Select(s => s.Key);

    private static string Line(string command, string[] words) => $"cui {command} {string.Join(' ', words.Select(word => word.Contains(' ') || word.Contains('<') ? $"\"{word}\"" : ShellText.Quote(word)))}";

    /// <summary>What "cui show" makes of a text. In a narrow window columns stay as they are.</summary>
    private static void Known(string text)
    {
        if (KnownText.Find(text, Program.Width) is { } known) Program.Print(known);
        else Program.Raw(text.TrimEnd('\n'));
    }

    private static void Run(string[] words, string? look)
    {
        int code = Program.Run(look is null ? words : [.. words, "--style", look]);
        if (code != 0) throw new InvalidOperationException($"The sample \"{string.Join(' ', words)}\" ended with {code}.");
    }

    /// <param name="ask">Asks the question.</param>
    /// <param name="rows">The height of the window, for what fills it.</param>
    private static void Still(Action ask, int rows = 24)
    {
        Recording? shown = null;
        UI.Test(ask, keys => keys.Look(window => shown = window).Escape(), Math.Min(80, UI.Output.Width), rows);
        Program.Print(shown!);
    }

    private static DateOnly Day(int day) => new(2026, 12, day);

    private static DataGrid<string[]> Grid(string title)
    {
        string[][] rows = [["412", "12.5", "node"], ["98", "3.1", "postgres"], ["1207", "0.4", "sshd"]];
        return new DataGrid<string[]>(title, rows).Column("PID", row => row[0], c => c.Right()).Column("CPU", row => row[1], c => c.Right()).Column("COMMAND", row => row[2]);
    }
}
