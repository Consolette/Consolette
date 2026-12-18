
namespace Consolette.Showcase.Catalog;

/// <summary>Lines of text: messages, headings and several colors in one line.</summary>
public static class TextExamples
{
    /// <summary>The signs of UI.Ok and the others.</summary>
    private static readonly StatusStyle Signs = new() { Info = "i", Success = "✓", ColorMessage = true };

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Text", "Messages", "One call per message. Each kind has its own mark and color.",
            () => new Stack(Lines.Ok("Build finished"), Lines.Warn("Two warnings in the log"), Lines.Error("Deploy step failed")),
            code: """
                UI.Ok("Build finished");
                UI.Warn("Two warnings in the log");
                UI.Error("Deploy step failed");
                """),
        Example.Of("Text", "Messages with colors", "The same tags as in UI.Say. A value in the text is never read as a tag.",
            () => new Stack(
                new StatusIndicator().Style(Signs).Info(UI.Markup($"Reading <accent>{"<draft>.md"}</>")),
                new StatusIndicator().Style(Signs).Success(UI.Markup($"Copied <b>{1204}</> files, {48_600_000L:bytes}"))),
            code: """
                string name = "<draft>.md";
                UI.Info($"Reading <accent>{name}</>");
                UI.Ok($"Copied <b>{1204}</> files, {48_600_000L:bytes}");
                """),
        Example.Of("Text", "Sizes, times and money", "The formats bytes, duration, short and money work in every text, table and chart.",
            () => UI.Markup($"Sent {1_254_300_000L:bytes} in {TimeSpan.FromSeconds(83)} to {12_400:short} readers for {99.5m:money €}")),
        Example.Of("Text", "Your own tags", "A name for a color, a style or several tags at once.",
            () =>
            {
                UI.Tags.Add("price", Tone.Success).Add("brand", "b #e879f9");
                return UI.Markup("<brand>Harbor</> costs <price>9.50 €</> a month");
            },
            code: """
                UI.Tags.Add("price", Tone.Success).Add("brand", "b #e879f9");
                UI.Say("<brand>Harbor</> costs <price>9.50 €</> a month");
                """),
        Example.Of("Text", "Heading", "A heading and a quiet line below it.",
            () => new Stack(Lines.Heading("Release notes"), Lines.Muted("Version 2.0 is out.")),
            code: """
                UI.Heading("Release notes");
                UI.Muted("Version 2.0 is out.");
                """),
        Example.Of("Text", "Several colors in one line", "UI.Line puts parts together. The colors come from the theme.",
            () => UI.Line("Connected to ").Accent("db-prod").Text(" in ").Success("23 ms")),
        Example.Of("Text", "Colors by themselves", "Highlight finds numbers, dates, addresses, paths and texts in quotes. More on the page Terminal.",
            () => UI.Line("Backup \"photos\" from 2026-03-14 is in /mnt/safe: 1,204 files, 4.2 GB").Highlight()),
        Example.Of("Text", "Long text", "Long text breaks between words, at the width of the window. Nothing to set.",
            () => UI.Line("The nightly backup copied ").Bold("1,204 files").Text(" to the second location. ")
                .Warning("3 files were open").Text(" and will be copied again at 04:00.")),
        Example.Of("Text", "Label and value", "Quiet labels keep the eye on the values.",
            () => new Stack(
                UI.Line().Muted("region  ").Text("London"),
                UI.Line().Muted("uptime  ").Text("41 days"),
                UI.Line().Muted("errors  ").Error("7")),
            code: """
                UI.Line().Muted("region  ").Text("London").Print();
                UI.Line().Muted("uptime  ").Text("41 days").Print();
                UI.Line().Muted("errors  ").Error("7").Print();
                """),
        Example.Of("Text", "Your own style", "Any color, bold, italic or underlined text.",
            () => UI.Line("Read the ")
                .Styled("migration guide", UiStyle.Plain.WithForeground(UiColor.FromHex("#e879f9")).WithUnderline())
                .Text(" before you update."),
            code: """
                var link = UiStyle.Plain.WithForeground(UiColor.FromHex("#e879f9")).WithUnderline();
                UI.Line("Read the ").Styled("migration guide", link).Text(" before you update.").Print();
                """),
    ];
}
