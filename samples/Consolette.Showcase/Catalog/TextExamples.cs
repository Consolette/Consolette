using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Text output, headings and inline styles.</summary>
public static class TextExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new() { Component = "Text", Name = "Status lines", Description = "UI.Ok / UI.Error / UI.Warn print one styled line each.", Render = RenderStatusLines },
        new() { Component = "Text", Name = "Heading", Description = "UI.Heading prints the theme accent in bold.", Render = RenderHeading },
        new() { Component = "Text", Name = "Inline styles", Description = "StyledText.Write lays out runs of text with different styles on one line.", Render = RenderInline },
        new() { Component = "Text", Name = "Wrapped text", Description = "StyledText.WriteWrapped word-wraps into a fixed width.", Render = RenderWrapped },
        new() { Component = "Text", Name = "Muted notes", Description = "Muted and dim styles for secondary text.", Render = RenderMuted },
        new() { Component = "Text", Name = "Semantic colors", Description = "The theme's success/warning/error colors on sample text.", Render = RenderSemantic },
    ];

    // <example:Status lines>
    private static ScreenBuffer RenderStatusLines(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(60, 4);
        var ok = UiStyle.Plain.WithForeground(theme.Success);
        var err = UiStyle.Plain.WithForeground(theme.Error);
        var warn = UiStyle.Plain.WithForeground(theme.Warning);
        buffer.WriteText(0, 0, "Build finished", ok);
        buffer.WriteText(0, 1, "Two warnings in the log", warn);
        buffer.WriteText(0, 2, "Deploy step failed", err);
        return buffer;
    }
    // </example:Status lines>

    // <example:Heading>
    private static ScreenBuffer RenderHeading(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(40, 2);
        buffer.WriteText(0, 0, "Release notes", theme.HeadingStyle);
        buffer.WriteText(0, 1, "Version 2.0 is out.", theme.MutedStyle);
        return buffer;
    }
    // </example:Heading>

    // <example:Inline styles>
    private static ScreenBuffer RenderInline(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(60, 2);
        StyledText.Write(buffer, 0, 0,
        [
            StyledText.Plain("Connected to "),
            StyledText.Run("db-prod", theme.AccentStyle),
            StyledText.Plain(" in "),
            StyledText.Run("23 ms", UiStyle.Plain.WithForeground(theme.Success)),
        ], 60);
        return buffer;
    }
    // </example:Inline styles>

    // <example:Wrapped text>
    private static ScreenBuffer RenderWrapped(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 5);
        StyledText.WriteWrapped(buffer, 0, 0,
            [StyledText.Plain("Consolette renders every control into a character grid, so output is deterministic and testable.")],
            48);
        return buffer;
    }
    // </example:Wrapped text>
    // <example:Muted notes>
    private static ScreenBuffer RenderMuted(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(48, 3);
        buffer.WriteText(0, 0, "Config saved to ~/.apprc", theme.TextStyle);
        buffer.WriteText(0, 1, "reload to apply", theme.MutedStyle);
        buffer.WriteText(0, 2, "  cached in 0.4s", UiStyle.Plain.WithDim());
        return buffer;
    }
    // </example:Muted notes>

    // <example:Semantic colors>
    private static ScreenBuffer RenderSemantic(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(44, 4);
        buffer.WriteText(0, 0, "OK    all checks passed", UiStyle.Plain.WithForeground(theme.Success));
        buffer.WriteText(0, 1, "WARN  slow query detected", UiStyle.Plain.WithForeground(theme.Warning));
        buffer.WriteText(0, 2, "ERROR connection refused", UiStyle.Plain.WithForeground(theme.Error));
        buffer.WriteText(0, 3, "INFO  listening on :8080", UiStyle.Plain.WithForeground(theme.Accent));
        return buffer;
    }
    // </example:Semantic colors>
}