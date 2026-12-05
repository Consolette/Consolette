using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Lines of text: messages, headings and several colors in one line.</summary>
public static class TextExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Text", Name = "Messages",
            Description = "One call per message. Each kind has its own mark and color.",
            Build = _ => new Stack(Lines.Ok("Build finished"), Lines.Warn("Two warnings in the log"), Lines.Error("Deploy step failed")),
            Code = """
                UI.Ok("Build finished");
                UI.Warn("Two warnings in the log");
                UI.Error("Deploy step failed");
                """,
        },
        new()
        {
            Component = "Text", Name = "Heading",
            Description = "A heading and a quiet line below it.",
            Build = _ => new Stack(Lines.Heading("Release notes"), Lines.Muted("Version 2.0 is out.")),
            Code = """
                UI.Heading("Release notes");
                UI.Muted("Version 2.0 is out.");
                """,
        },
        new()
        {
            Component = "Text", Name = "Several colors in one line",
            Description = "UI.Line puts parts together. The colors come from the theme.",
            Build = _ => UI.Line("Connected to ").Accent("db-prod").Text(" in ").Success("23 ms"),
            Code = """
                UI.Line("Connected to ").Accent("db-prod").Text(" in ").Success("23 ms").Print();
                """,
        },
        new()
        {
            Component = "Text", Name = "Long text",
            Description = "Long text breaks between words, at the width of the window. Nothing to set.",
            Build = _ => UI.Line("The nightly backup copied ").Bold("1,204 files").Text(" to the second location. ")
                .Warning("3 files were open").Text(" and will be copied again at 04:00."),
            Code = """
                UI.Line("The nightly backup copied ").Bold("1,204 files").Text(" to the second location. ")
                    .Warning("3 files were open").Text(" and will be copied again at 04:00.")
                    .Print();
                """,
        },
        new()
        {
            Component = "Text", Name = "Label and value",
            Description = "Quiet labels keep the eye on the values.",
            Build = _ => new Stack(
                UI.Line().Muted("region  ").Text("London"),
                UI.Line().Muted("uptime  ").Text("41 days"),
                UI.Line().Muted("errors  ").Error("7")),
            Code = """
                UI.Line().Muted("region  ").Text("London").Print();
                UI.Line().Muted("uptime  ").Text("41 days").Print();
                UI.Line().Muted("errors  ").Error("7").Print();
                """,
        },
        new()
        {
            Component = "Text", Name = "Your own style",
            Description = "Any color, bold, italic or underlined text.",
            Build = _ => UI.Line("Read the ")
                .Styled("migration guide", UiStyle.Plain.WithForeground(UiColor.FromHex("#e879f9")).WithUnderline())
                .Text(" before you update."),
            Code = """
                var link = UiStyle.Plain.WithForeground(UiColor.FromHex("#e879f9")).WithUnderline();
                UI.Line("Read the ").Styled("migration guide", link).Text(" before you update.").Print();
                """,
        },
    ];
}
