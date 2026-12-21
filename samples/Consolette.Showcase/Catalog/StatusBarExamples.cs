using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Short facts at both ends of a line.</summary>
public static class StatusBarExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("StatusBar", "Facts at both ends", "A fact with a tone is the one that everybody sees. In a narrow window the parts in the middle go first.",
            () => new StatusBar()
                .Left("READY", Tone.Success)
                .Left("main")
                .Right("UTF-8")
                .Right("12:45")),
        Example.Of("StatusBar", "Below a table", "The last row of a window. In a full screen put it into an area with one row.",
            () => new Stack(
                Table.From(servers.Take(3)),
                new StatusBar("3 of 6 servers").Right("sorted by name"))
                .Gap(1)),
        Example.Of("StatusBar", "Colors in a fact", "Every fact can have colors of its own.",
            () => new StatusBar(UI.Line("2 errors").Styled("  5 warnings", UI.Theme.WarningStyle))
                .Right("Ln 12, Col 4")
                .Right("C#", Tone.Accent)
                .Style(StatusBarStyles.Lines)),
        Example.Of("StatusBar", "Your own look", "Start from a preset and change what you want.",
            () => new StatusBar("build", "test", "publish")
                .Right("14 s", Tone.Info)
                .Style(StatusBarStyles.Pills with { Between = " › " })),
        .. Presets.Examples<StatusBarStyle>("StatusBar", typeof(StatusBarStyles),
            style => new StatusBar("main", "3 files").Left("READY", Tone.Success).Right("UTF-8").Right("12:45", Tone.Info).Style(style)),
    ];
}
