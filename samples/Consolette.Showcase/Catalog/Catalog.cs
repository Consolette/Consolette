namespace Consolette.Showcase.Catalog;

/// <summary>One page of the website and of the showcase: a component, one sentence about it and its examples.</summary>
public sealed record Entry(string Group, string Name, string Blurb, IReadOnlyList<Example> Examples);

/// <summary>
/// Every component with its examples. The website, the showcase and the tests read this list,
/// so a new component needs exactly one line here.
/// </summary>
public static class Catalog
{
    private const string Texts = "Text", Data = "Data", Charts = "Charts", Work = "Progress", Layout = "Layout", More = "More";

    public static IReadOnlyList<Entry> Entries { get; } =
    [
        // Text
        new(Texts, "Text", "Messages, headings and several colors in one line.", TextExamples.All),
        new(Texts, "Rule", "A line that separates two parts of the output.", RuleExamples.All),
        new(Texts, "Callout", "Messages that must not be overlooked.", CalloutExamples.All),
        new(Texts, "Badge", "Short facts as small labels.", BadgeExamples.All),

        // Data
        new(Data, "Table", "Your objects as a table, in many ready-made looks.", TableExamples.All),
        new(Data, "Tree", "Folders, menus and everything else with levels.", TreeExamples.All),
        new(Data, "KeyValueList", "Names and values, for settings and details.", KeyValueListExamples.All),

        // Charts
        new(Charts, "Charts", "Bars for comparing and shares of a total.", ChartExamples.All),
        new(Charts, "ColumnChart", "Standing bars, good for days, months and other things in a row.", ColumnChartExamples.All),
        new(Charts, "Sparkline", "A very small chart in one line.", SparklineExamples.All),
        new(Charts, "StatCard", "One important number and how it changed.", StatCardExamples.All),

        // Progress
        new(Work, "Progress", "Bars that move while your program works.", ProgressExamples.All),
        new(Work, "Spinner", "For work of which you do not know the end.", SpinnerExamples.All),
        new(Work, "Status", "One line that says how something is.", StatusExamples.All),

        // Layout
        new(Layout, "Pane", "A frame with a title around any other component.", PaneExamples.All),
        new(Layout, "Columns", "Components side by side, below each other when the window is narrow.", ColumnsExamples.All),
        new(Layout, "TabBar", "A row of tabs.", TabBarExamples.All),
        new(Layout, "Layout", "Components beside and below each other.", LayoutExamples.All),

        // More
        new(More, "App", "Programs with commands, options, help and Tab completion.", AppExamples.All),
        new(More, "Themes", $"{ThemeNames.All.Count} sets of colors, for dark and for light terminals.", ThemeExamples.All),
        new(More, "Recipes", "Short answers to the question: how do I do that?", RecipeExamples.All),
    ];

    /// <summary>Every example, in the order of the pages.</summary>
    public static IReadOnlyList<Example> All { get; } = [.. Entries.SelectMany(e => e.Examples)];

    /// <summary>The names of the components, in the order of the pages.</summary>
    public static IReadOnlyList<string> Components { get; } = [.. Entries.Select(e => e.Name)];

    /// <summary>The examples of one component.</summary>
    public static IReadOnlyList<Example> ForComponent(string component) =>
        Entries.FirstOrDefault(e => e.Name == component)?.Examples ?? [];
}
