using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// One runnable example: renders itself into a fresh ScreenBuffer for a theme.
/// The website and the showcase both render examples, so what the user sees in
/// the terminal is exactly what is on the page.
/// </summary>
public sealed record Example
{
    public required string Component { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required Func<UiTheme, ScreenBuffer> Render { get; init; }

    /// <summary>
    /// When set, the example is an animation: one buffer per recorded frame.
    /// The site shows a play control that steps through these in order.
    /// </summary>
    public Func<UiTheme, IReadOnlyList<ScreenBuffer>>? Frames { get; init; }

    /// <summary>
    /// When set, this is the marker name that holds the example's source (the
    /// example's display name can differ from it). Used for the website's code
    /// block and the showcase's code view.
    /// </summary>
    public string? NameMarker { get; init; }
}

/// <summary>
/// The catalog: every example grouped by component. Built once, used by the
/// site generator, the rebuilt showcase and the tests.
/// </summary>
public static class Catalog
{
    public static IReadOnlyList<Example> All =>
    [
        .. TextExamples.All,
        .. TableExamples.All,
        .. ChartExamples.All,
        .. ProgressExamples.All,
        .. SpinnerExamples.All,
        .. StatusExamples.All,
        .. TreeExamples.All,
        .. PaneExamples.All,
        .. TabBarExamples.All,
        .. ThemeExamples.All,
    ];

    /// <summary>Distinct component names, in catalog order.</summary>
    public static IReadOnlyList<string> Components =>
        All.Select(e => e.Component).Distinct().ToArray();

    /// <summary>Examples for one component, in catalog order.</summary>
    public static IReadOnlyList<Example> ForComponent(string component) =>
        All.Where(e => e.Component == component).ToArray();
}