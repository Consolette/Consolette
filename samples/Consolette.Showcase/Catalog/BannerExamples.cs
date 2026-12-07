using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Big letters.</summary>
public static class BannerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Banner", "One word", "One call, as big as the window allows.",
            () => new Banner("HELLO"), code: "UI.Banner(\"HELLO\");"),
        Example.Of("Banner", "Small letters", "They are a little lower than the big ones. Accents of many languages are there.",
            () => new Banner("Québec")),
        Example.Of("Banner", "A longer text", "The small font comes by itself, then the banner breaks between words.",
            () => new Banner("Everything is ready")),
        Example.Of("Banner", "Your own colors", "Two or more colors flow over the letters.",
            () => new Banner("SUNSET").Gradient("#ff5f6d", "#ff9966", "#ffd166")),
        Example.Of("Banner", "In the middle", "Align moves the letters in the window, Color takes a color or a tone.",
            () => new Banner("DONE").Align(TextAlignment.Center).Color(Tone.Success)),
        Example.Of("Banner", "A big number", "The small font and a banner inside of a pane.",
            () => new Banner("98.7 %").Font(BannerFonts.Small).Color(Tone.Success).InPane("Uptime")),
        Example.Of("Banner", "Several rows", "A new line starts a new row of letters.",
            () => new Banner("BUILD\n2.0").Style(BannerStyles.Braille)),
        .. Presets.Examples<BannerStyle>("Banner", typeof(BannerStyles), style => new Banner("Ready").Style(style)),
    ];
}

/// <summary>Words of other people.</summary>
public static class QuoteExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Quote", "Words and author", "The rows are about equally long, also in a wide window.",
            () => new Quote("Simple things should be simple, complex things should be possible.", "Alan Kay")),
        Example.Of("Quote", "With the source", "A book, a talk or a page.",
            () => new Quote("Stop the service before you copy the database, and start it again when the copy is checked.", "Operations handbook")
                .Source("page 12")
                .Style(QuoteStyles.Marks)),
        Example.Of("Quote", "Without an author", "For parts of a mail or a comment.",
            () => new Quote("The new version starts much faster. Thank you!").Style(QuoteStyles.Card)),
        Example.Of("Quote", "Colors in the words", "UI.Markup works here too.",
            () => new Quote(UI.Markup("Errors are <error>red</>, warnings are <warning>yellow</>, all other text stays <b>quiet</>."), "Style guide")),
        Example.Of("Quote", "Any component", "The bar goes along a list, a table or anything else.",
            () => new Quote(new KeyValueList().Add("Speed", "very good").Add("Help", "good"), "Ann, a customer")),
        .. Presets.Examples<QuoteStyle>("Quote", typeof(QuoteStyles),
            style => new Quote("Simple things should be simple, complex things should be possible.", "Alan Kay").Style(style)),
    ];
}

/// <summary>Which keys work.</summary>
public static class KeyHelpExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("KeyHelp", "Keys of a list", "A key and what it does. The last ones go away when the window is narrow.",
            () => new KeyHelp(("↑↓", "move"), ("Enter", "choose"), ("Esc", "back"))),
        Example.Of("KeyHelp", "All keys", "ShowAll uses several rows and columns when one row is not enough.",
            () => new KeyHelp(("↑↓", "move"), ("Enter", "open"), ("Space", "mark"), ("a", "mark all"), ("d", "delete"), ("r", "rename"), ("/", "search"), ("?", "help"), ("q", "quit"))
                .ShowAll()
                .Title("Keys")),
        Example.Of("KeyHelp", "From a list", "One key for every item.",
            () => KeyHelp.From(servers.DistinctBy(s => s.Region), s => s.Region[..1], s => s.Region).Style(KeyHelpStyles.Brackets)),
        Example.Of("KeyHelp", "Below a table", "The last row of a screen.",
            () => new Stack(
                Table.From(servers.Take(3)),
                new KeyHelp(("↑↓", "move"), ("Enter", "details"), ("q", "quit")).Style(KeyHelpStyles.Band))
                .Gap(1)),
        Example.Of("KeyHelp", "Your own look", "Start from a preset and change what you want.",
            () => new KeyHelp(("Ctrl+S", "save"), ("Ctrl+Q", "quit")).Style(KeyHelpStyles.Dots with { AfterKey = ": " })),
        .. Presets.Examples<KeyHelpStyle>("KeyHelp", typeof(KeyHelpStyles),
            style => new KeyHelp(("↑↓", "move"), ("Enter", "choose"), ("Esc", "back")).Style(style)),
    ];
}
