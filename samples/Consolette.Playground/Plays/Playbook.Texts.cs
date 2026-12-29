using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private const string Readme = """
        # Backup tool

        Copies your files to a **second place** every night, *fast* and quiet.

        1. Choose a folder with `backup add`
        2. Read the [manual](https://example.com/manual)

        > [!TIP]
        > Try it first with a small folder.

        | Folder | Files |
        |:-------|------:|
        | Photos | 8,311 |
        | Mail   | 1,204 |
        """;

    private static Play[] Texts =>
    [
        Play.Of("Text", k => UI.Line("Connected to ").Styled(k.Text("Server"), k.Pick<Tone>("Tone")).Text(" in 23 ms"))
            .Text("Server", "db-prod")
            .Choice("Tone", Tones, "Accent")
            .Toggle("Values in color", t => t.Highlight())
            .Toggle("One row", t => t.Shorten()),

        Play.Of("Rule", k => new Rule(k.Text("Title")))
            .Choice("Style", Looks<RuleStyle>(typeof(RuleStyles)), (r, style) => r.Style(style))
            .Text("Title", "Release 2.0")
            .Number("Width", 10, 100, (r, columns) => r.Width(columns), step: 5),

        Play.Of("Callout", k => k.Pick<Func<string, Callout>>("Kind")(k.Text("Text")))
            .Choice("Style", Looks<CalloutStyle>(typeof(CalloutStyles)), (c, style) => c.Style(style))
            .Choice<Func<string, Callout>>("Kind",
            [
                new("Info", text => Callout.Info(text), "Callout.Info"), new("Tip", text => Callout.Tip(text), "Callout.Tip"), new("Success", text => Callout.Success(text), "Callout.Success"),
                new("Warning", text => Callout.Warning(text), "Callout.Warning"), new("Error", text => Callout.Error(text), "Callout.Error"),
            ], "Warning")
            .Text("Text", "The certificate of shop.example.com ends in 5 days. Renew it before Friday.")
            .Text("Title", "", (c, title) => c.Title(title))
            .Number("Width", 20, 100, (c, columns) => c.Width(columns), step: 5),

        Play.Of("Banner", k => new Banner(k.Text("Text")))
            .Text("Text", "Ready")
            .Choice("Style", Looks<BannerStyle>(typeof(BannerStyles)), (b, style) => b.Style(style))
            .Choice("Font", OrAuto(Looks<BannerFont>(typeof(BannerFonts))), (b, font) => b.Font(font))
            .Choice("Colors", OrAuto(Looks<Gradient>(typeof(Gradient))), (b, colors) => b.Gradient(colors))
            .Choice("Side", Sides, (b, side) => b.Align(side)),

        Play.Of("Quote", k => new Quote(k.Text("Text"), k.Text("Author")))
            .Choice("Style", Looks<QuoteStyle>(typeof(QuoteStyles)), (q, style) => q.Style(style))
            .Text("Text", "Simple things should be simple, complex things should be possible.")
            .Text("Author", "Alan Kay")
            .Text("Source", "", (q, source) => q.Source(source)),

        Play.Of("KeyHelp", k => new KeyHelp(
                ("↑↓", "move"), ("Enter", "open"), ("Space", "mark"), ("a", "mark all"),
                ("d", "delete"), ("/", "search"), ("q", "quit")))
            .Choice("Style", Looks<KeyHelpStyle>(typeof(KeyHelpStyles)), (h, style) => h.Style(style))
            .Toggle("Show all", h => h.ShowAll())
            .Text("Title", "", (h, title) => h.Title(title))
            .Number("Width", 20, 100, (h, columns) => h.Width(columns), step: 5),

        Play.Of("StatusBar", k => new StatusBar().Left(k.Text("State"), k.Pick<Tone>("Tone")).Left("main").Left("3 files").Right("UTF-8").Right("Ln 12, Col 4").Right("12:45"))
            .Choice("Style", Looks<StatusBarStyle>(typeof(StatusBarStyles)), (b, style) => b.Style(style))
            .Text("State", "READY")
            .Choice("Tone", Tones, "Success")
            .Number("Width", 10, 100, (b, columns) => b.Width(columns), step: 5),

        Play.Of("Badge", k => new Badge(k.Text("Label"), k.Text("Value"), k.Pick<Tone>("Tone")).Add("coverage", "87%", Tone.Warning).Add("bugs", "2", Tone.Error))
            .Choice("Style", Looks<BadgeStyle>(typeof(BadgeStyles)), (b, style) => b.Style(style))
            .Text("Label", "build")
            .Text("Value", "passing")
            .Choice("Tone", Tones, "Success")
            .Text("Title", "", (b, title) => b.Title(title)),

        Play.Of("Chips", k => new Chips(k.Words("Texts")))
            .Choice("Style", Looks<ChipsStyle>(typeof(ChipsStyles)), (c, style) => c.Style(style))
            .Text("Texts", "Travel Food Music Sport Books Films")
            .Text("Selected", "", (c, text) => c.Selected(text))
            .Toggle("One more", c => c.Add("beta", Tone.Info))
            .Number("Rows", 1, 4, (c, rows) => c.MaxRows(rows))
            .Number("Width", 10, 100, (c, columns) => c.Width(columns), step: 5),

        Play.Of("BulletList", k => new BulletList().Add("Fruit", fruit => fruit.Add("Apple").Add("Pear", done: true)).Add(k.Text("Item")).Add("Tea", done: k.On("Tea is here")).Add("Bread"))
            .Choice("Style", Looks<BulletListStyle>(typeof(BulletListStyles)), (l, style) => l.Style(style))
            .Text("Item", "Coffee")
            .Toggle("Tea is here")
            .Text("Marks", "", (l, marks) => l.Marks(marks))
            .Number("First number", 1, 20, (l, number) => l.Start(number))
            .Number("Gap", 0, 3, (l, rows) => l.Gap(rows))
            .Text("Title", "", (l, title) => l.Title(title))
            .Number("Width", 10, 100, (l, columns) => l.Width(columns), step: 5),

        Play.Of("Emoji", k => UI.Markup(k.Text("Text")))
            .Text("Text", ":rocket: Version 2.4.1 is online :tada:")
            .Toggle("Values in color", t => t.Highlight()),

        Play.Of("Markdown", k => new Markdown(k.Pick<string>("Text")))
            .Choice("Style", Looks<MarkdownStyle>(typeof(MarkdownStyles)), (m, style) => m.Style(style))
            .Choice("Text", Options.Texts("text",
                ("A README", Readme),
                ("Tasks", "- [x] Write the code\n- [ ] Write the tests\n  1. small ones\n  2. big ones\n\n> A backup that nobody tested is not a backup."),
                ("An answer", "## Answer\n\nThe port is `8080` and not **80**. Change it in:\n\n```json\n{ \"port\": 8080 }\n```")))
            .Toggle("Addresses", m => m.Addresses())
            .Number("Width", 30, 100, (m, columns) => m.Width(columns), step: 5),

        Play.Of("Toast", k => new Toast(k.Text("Text"), k.Pick<Tone>("Tone")))
            .Choice("Style", Looks<ToastStyle>(typeof(ToastStyles)), (t, style) => t.Style(style))
            .Text("Text", "3 files were saved")
            .Choice("Tone", Tones, "Success")
            .Text("Title", "", (t, title) => t.Title(title))
            .Text("Sign", "", (t, sign) => t.Sign(sign))
            .Number("Seconds", 1, 20, (t, seconds) => t.Stays(TimeSpan.FromSeconds(seconds)))
            .Lives(k => k.Pick<ToastStyle>("Style").ShowsTime, toast => toast.At(Spot.TopLeft).Show()),

        Play.Of("TextPath", k => new TextPath(k.Text("Path")))
            .Choice("Style", Looks<PathStyle>(typeof(PathStyles)), (p, style) => p.Style(style))
            .Text("Path", "/home/ann/shop/src/Payments/Checkout.cs")
            .Number("Line", 1, 999, (p, number) => p.Line(number))
            .Text("Separator", "", (p, separator) => p.Separator(separator))
            .Number("Width", 12, 100, (p, columns) => p.Width(columns), step: 4),
    ];
}
