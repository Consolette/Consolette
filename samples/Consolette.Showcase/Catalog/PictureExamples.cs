using System.Reflection;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Drawings of pixels, lines and shapes.</summary>
public static class CanvasExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Canvas", "Lines and shapes", "A pixel is a square. Colors are names, tones of the theme or a UiColor.",
            () => new Canvas(48, 24)
                .Rect(0, 0, 48, 24, Tone.Muted)
                .Circle(12, 12, 8, Tone.Success)
                .Disc(12, 12, 3, Tone.Warning)
                .Line(24, 20, 44, 4)
                .Fill(34, 14, 9, 7, Tone.Error)
                .Text(24, 3, "48 × 24")),
        Example.Of("Canvas", "A curve", "Curve asks your function for the y of every x. Braille gives the finest line.",
            () => new Canvas(60, 20)
                .Line(0, 10, 59, 10, Tone.Muted)
                .Curve(x => 10 - 8 * Math.Sin(x / 6), Ink.Series(0))
                .Curve(x => 10 - 5 * Math.Cos(x / 4), Ink.Series(1))
                .Style(PixelStyles.Braille)),
        Example.Of("Canvas", "Colors that flow", "A gradient is a color too.",
            () => new Canvas(48, 16)
                .Disc(8, 8, 7, Gradient.Sunset)
                .Disc(24, 8, 7, Gradient.Ocean)
                .Disc(40, 8, 7, Gradient.Neon)),
        Example.Of("Canvas", "Pixel by pixel", "Paint asks a function for every pixel. UiColor.None leaves it empty.",
            () => new Canvas(32, 16).Paint((x, y) =>
                (x / 4 + y / 4) % 2 == 0 ? ThemeManager.Current.Accent : UiColor.None)),
        Example.Of("Canvas", "Through several points", "Path connects them, Expand uses the whole width.",
            () => new Canvas(61, 18)
                .Path(Tone.Accent, [.. load.Select((value, hour) => (hour * 4, 17 - (int)(value / 6)))])
                .Text(28, 0, "93 % at 14:00")
                .Style(PixelStyles.Quarter)
                .Expand()),
        .. Presets.Examples<PixelStyle>("Canvas", typeof(PixelStyles),
            style => new Canvas(32, 16)
                .Rect(0, 0, 32, 16, Tone.Muted)
                .Circle(9, 7, 5, Tone.Success)
                .Line(18, 12, 28, 3)
                .Fill(20, 9, 8, 4, Tone.Error)
                .Style(style)).Select(HasLetters),
    ];

    /// <summary>Two looks draw with letters. Nobody reads them, they are pixels.</summary>
    internal static Example HasLetters(Example look) =>
        look with { IsDrawing = look.Description is "PixelStyles.Letters" or "PixelStyles.Ascii" };
}

/// <summary>Pictures from files. A picture has its own colors, so one theme is enough for the page.</summary>
public static class PictureExamples
{
    // Read once: every example starts from a new Picture, because the methods change it.
    private static readonly byte[] File = Read("harbor.png");

    private static Picture Harbor => Picture.From(File);
    private static Picture Boat => Picture.From(Read("boat.gif"));

    public static IReadOnlyList<Example> All { get; } =
    [
        .. new[]
        {
            Example.Of("Picture", "Load a file", "PNG, JPEG, GIF and BMP, as wide as the window. Photos from a phone stand upright.",
                () => Harbor,
                code: """
                    Picture.Load("harbor.png").Print();
                    """),
            Example.Of("Picture", "With text beside it", "A picture is a component like all others. MaxHeight and Width are limits.",
                () => new Columns(
                    Harbor.MaxHeight(9),
                    new Stack(
                        UI.Markup("<b>Harbor</>"),
                        UI.Markup("<muted>144 × 96, painted by a program</>"))),
                code: """
                    new Columns(
                        Picture.Load("harbor.png").MaxHeight(9),
                        new Stack(
                            UI.Markup("<b>Harbor</>"),
                            UI.Markup("<muted>144 × 96, painted by a program</>")))
                        .Print();
                    """),
            Example.Of("Picture", "Tiles that are always full", "Cover fills exactly this box. What is too wide or too high is cut off at both sides.",
                () => new Columns(
                    Harbor.Cover(16, 7),
                    Harbor.Cut(76, 24, 44, 40).Cover(16, 7),
                    Harbor.Cover(30, 7)),
                code: """
                    new Columns(
                        Picture.Load("harbor.png").Cover(16, 7),
                        Picture.Load("harbor.png").Cut(76, 24, 44, 40).Cover(16, 7),
                        Picture.Load("harbor.png").Cover(30, 7))
                        .Print();
                    """),
            Example.Of("Picture", "Only a part", "Cut takes pixels, counted from the upper left corner. Here it is the boat.",
                () => Harbor.Cut(30, 46, 30, 32),
                code: """
                    Picture.Load("harbor.png").Cut(30, 46, 30, 32).Print();
                    """),
            Example.Of("Picture", "Turned", "By 90, 180 or 270 degrees to the right. A photo from a phone stands upright by itself.",
                () => Harbor.Turn(90).MaxHeight(16),
                code: """
                    Picture.Load("harbor.png").Turn(90).MaxHeight(16).Print();
                    """),
            Example.Of("Picture", "A dark logo in a dark terminal", "On puts a color behind the transparent parts. Without it this ring could hardly be seen.",
                () => Picture.From(24, 24, Ring).On("#ffe8c2"),
                code: """
                    Picture.Load("logo.png").On("#ffe8c2").Print();
                    """),
            Movie.Example("Picture", "A GIF that moves", "It moves in UI.Live. Print shows its first picture.",
                """
                UI.Live(Picture.Load("boat.gif").Width(36), () => Thread.Sleep(2400)); // your work
                """,
                wait => UI.Live(Boat.Width(36), () => wait(2.4)), still: 0, rows: 17),
            Example.Of("Picture", "Without colors", "Gray keeps only light and dark.",
                () => Harbor.Gray().Width(48),
                code: """
                    Picture.Load("harbor.png").Gray().Width(48).Print();
                    """),
            Example.Of("Picture", "Few colors", "Dither mixes everything from the colors you give, like an old print. Without colors it takes the ones of the theme.",
                () => Harbor.Dither(UiColor.Parse("#1b1464"), UiColor.Parse("#ff7a59"), UiColor.Parse("#ffe8c2")).Width(48),
                code: """
                    Picture.Load("harbor.png")
                        .Dither(UiColor.Parse("#1b1464"), UiColor.Parse("#ff7a59"), UiColor.Parse("#ffe8c2"))
                        .Width(48)
                        .Print();
                    """),
            Example.Of("Picture", "Real pixels or blocks", "A terminal that can draw pixels gets them, without a word from you. Blocks is for a program that must look the same everywhere. Describe is what a screen reader says.",
                () => Harbor.Width(30).Describe("A harbor in the evening"),
                code: """
                    UI.Pictures = PictureMode.Blocks;
                    Picture.Load("harbor.png").Width(30).Describe("A harbor in the evening").Print();
                    """),
            Example.Of("Picture", "From your own pixels", "A function gives the color of every pixel, for example of a map or a fractal.",
                () => Picture.From(24, 10, (x, y) =>
                    UiColor.Rgb((byte)(60 + x * 8), (byte)(170 - y * 14), (byte)(255 - x * 6)))
                    .Style(PixelStyles.Dots)),
        }.Concat(Presets.Examples<PixelStyle>("Picture", typeof(PixelStyles),
            style => Harbor.Width(48).Style(style)).Select(CanvasExamples.HasLetters).Select(e => e with
            {
                Description = e.Description,
                Code = $"Picture.Load(\"harbor.png\").Width(48).Style({e.Description}).Print();",
            }))
            .Select(e => e with { Theme = UiThemes.Aurora }),
    ];

    /// <summary>A dark ring with a dot, and nothing around it.</summary>
    private static UiColor Ring(int x, int y) =>
        Math.Sqrt((x - 11.5) * (x - 11.5) + (y - 11.5) * (y - 11.5)) is < 3 or (> 6 and < 10) ? UiColor.Rgb(27, 20, 60) : UiColor.None;

    private static byte[] Read(string name)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Consolette.Showcase.Catalog.{name}")!;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
}

/// <summary>QR codes.</summary>
public static class QrCodeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("QrCode", "An address", "Point a phone at the screen. The code is as small as the text allows.",
            () => new QrCode("https://example.com")),
        Example.Of("QrCode", "With a caption", "The caption stands in the middle below the code.",
            () => new QrCode("https://example.com/invite/42").Caption("Scan to join")),
        Example.Of("QrCode", "Beside a text", "Good for a login or an app that waits for a phone.",
            () => new Columns(
                new QrCode("https://example.com/login?code=K7-41"),
                new Stack(
                    UI.Markup("<b>Sign in with your phone</>"),
                    "1. Open the camera.",
                    "2. Point it at the code.",
                    UI.Markup("3. Compare the number <accent>K7-41</>.")))
                .Middle()),
        Example.Of("QrCode", "Can be read when it is dirty", "QrLevel.Highest repairs up to 30 percent. The code gets larger for that.",
            () => new QrCode("https://example.com").Level(QrLevel.Highest)),
        Example.Of("QrCode", "A small edge", "Readers want 4 empty modules around the code, most of them take 2.",
            () => new QrCode("WIFI:T:WPA;S:Office;P:green-tea-42;;").Quiet(2)),
        // Black and white is the same in every theme, and 37 pictures of each code would make the page slow.
        .. Presets.Examples<QrStyle>("QrCode", typeof(QrStyles), style => new QrCode("https://example.com").Style(style))
            .Select(e => e with { Theme = UiThemes.Aurora }),
    ];
}

/// <summary>Names of emoji in texts.</summary>
public static class EmojiExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Emoji", "Names in a text", "$\"…\" and UI.Markup know them.",
            () => UI.Markup(":rocket: Version 2.4.1 is online :tada:"),
            code: """
                UI.Say($":rocket: Version 2.4.1 is online :tada:");
                """),
        Example.Of("Emoji", "Everything else stays text", "Times, addresses and unknown names are never touched. A backslash keeps a name as text.",
            () => UI.Markup("""
                Started at 12:30:45 on 10.0.0.7:80
                :no_such_name: stays, and so does \:rocket:
                """)),
        Example.Of("Emoji", "In a list", "A small picture is found faster than a word.",
            () => new Stack(
                UI.Markup(":package: shop.zip     <muted>41 MB</>"),
                UI.Markup(":lock: Signature    <success>valid</>"),
                UI.Markup(":globe: 3 servers    <warning>1 waits</>"))),
        Example.Of("Emoji", "In your own code", "Find gives one picture, Replace changes a whole text.",
            () => new Pane(Emoji.Replace("Backup done :check:")).Title($"{Emoji.Find("floppy_disk")} Backup")),
        Example.Of("Emoji", "Some of the names", $"There are {Emoji.All.Count} of them. Emoji.All has the whole list.",
            () => new Grid()
                .Cells(4, [.. "check cross warning info rocket fire star sparkles gear wrench bulb bug lock key bell clock calendar chart folder memo package truck globe house heart tada trophy target coffee pizza cat dog"
                    .Split(' ')
                    .Select(name => UI.Line($"{Emoji.Find(name)} {name}"))])
                .Gap(3)),
        Example.Of("Emoji", "Switched off", "For terminals that cannot show them.",
            () => UI.Line(":rocket: stays as it is"),
            code: """
                UI.Emoji = false;
                UI.Say(":rocket: stays as it is");
                UI.Emoji = true;
                """),
    ];
}

/// <summary>Output as a file, and tests for your own program.</summary>
public static class ExportExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Export", "A program as a picture", "UI.Record collects everything that is written, also by Console.WriteLine. The picture is sharp in every size.",
            () => UI.Record(Report, 48).InPane("report.svg"),
            code: """
                Recording report = UI.Record(() =>
                {
                    Console.WriteLine("Checking 6 servers ...");
                    UI.Say($"<success>5</> are fine, <error>1</> is off");
                    BarChart.From(servers.Take(3), s => s.Name, s => s.Cpu).Print();
                }, width: 48);
                report.Save("report.svg", title: "check-servers");
                report.InPane("report.svg").Print();
                """),
        Example.Of("Export", "A program as a film", "The file plays by itself, for example in the README of your project: .svg without a script, or .cast for a player. Keys are typed like a person types them.",
            () => Scenes(UI.Film(Hello, keys => keys.Type("Ann").Wait(2).Enter().Wait(2).Down().Enter(), width: 24)),
            code: """
                void Hello()
                {
                    string name = UI.Ask("Your name?");
                    string? city = UI.Select("Which city?", ["London", "Durham", "Leeds"]);
                    UI.Ok($"{name} lives in {city}");
                }

                Film film = UI.Film(Hello, keys => keys.Type("Ann").Wait(2).Enter().Wait(2).Down().Enter(), width: 24);
                film.Save("hello.svg");
                film.Save("hello.cast");
                new Columns(
                    film.At(2).InPane("2 s"),
                    film.At(4.5).InPane("4.5 s"),
                    film.At(9).InPane("9 s")).Print();
                """),
        Example.Of("Export", "One component", "The ending of the file says how: .svg, .html, .md, .txt or .ansi.",
            () => new Stack(Table.From(servers.Take(3)), UI.Markup("<success>✓</> servers.svg, servers.html, servers.md")),
            code: """
                var table = Table.From(servers.Take(3));
                foreach (string file in new[] { "servers.svg", "servers.html", "servers.md" }) table.Save(file);
                table.Print();
                UI.Say($"<success>✓</> servers.svg, servers.html, servers.md");
                """),
        Example.Of("Export", "As a text", "ToText for logs and mails, ToAnsi with colors, ToHtml and ToSvg for pages.",
            () => UI.Line(Table.From(servers.Take(2)).Style(TableStyles.Markdown).ToText(60)),
            code: """
                string text = Table.From(servers.Take(2)).Style(TableStyles.Markdown).ToText(60);
                Console.WriteLine(text);
                """),
        Example.Of("Export", "Before and after", "A recording is a component, so two of them can stand side by side.",
            () => new Columns(
                UI.Record(() => UI.Ok("api-1 answers"), 24).InPane("Before"),
                UI.Record(() => UI.Error("api-1 is silent"), 24).InPane("After"))),
        Example.Of("Export", "Test your program", "UI.Test presses the keys and gives back what a user would see. It works in every test framework.",
            () => UI.Test(Hello, keys => keys.Type("Ann").Enter().Down().Enter(), width: 40).InPane("What the user saw"),
            code: """
                void Hello()
                {
                    string name = UI.Ask("Your name?");
                    string? city = UI.Select("Which city?", ["London", "Durham", "Leeds"]);
                    UI.Ok($"{name} lives in {city}");
                }

                Recording shown = UI.Test(Hello, keys => keys.Type("Ann").Enter().Down().Enter(), width: 40);
                bool passed = shown.Contains("Ann lives in Durham");
                shown.InPane("What the user saw").Print();
                """),
        Example.Of("Export", "Look between two keys", "See ends the test with a picture of the window when a text is not there.",
            () => UI.Test(Sure, keys => keys.See("Delete 3 files?").Type("y"), width: 40).InPane("What the user saw"),
            code: """
                void Sure()
                {
                    if (UI.Confirm("Delete 3 files?")) UI.Ok("3 files deleted");
                }

                UI.Test(Sure, keys => keys.See("Delete 3 files?").Type("y"), width: 40)
                    .InPane("What the user saw")
                    .Print();
                """),
    ];

    private static void Report()
    {
        Console.WriteLine("Checking 6 servers ...");
        UI.Say($"<success>5</> are fine, <error>1</> is off");
        BarChart.From(servers.Take(3), s => s.Name, s => s.Cpu).Print();
    }

    private static void Hello()
    {
        string name = UI.Ask("Your name?");
        string? city = UI.Select("Which city?", ["London", "Durham", "Leeds"]);
        UI.Ok($"{name} lives in {city}");
    }

    private static Columns Scenes(Film film) => new(film.At(2).InPane("2 s"), film.At(4.5).InPane("4.5 s"), film.At(9).InPane("9 s"));

    private static void Sure()
    {
        if (UI.Confirm("Delete 3 files?")) UI.Ok("3 files deleted");
    }
}
