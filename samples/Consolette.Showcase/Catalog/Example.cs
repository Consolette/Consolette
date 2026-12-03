using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// One runnable example: a component to draw and the code a user writes to get it.
/// The website and the showcase both render examples, so what the user sees in
/// the terminal is exactly what is on the page.
/// </summary>
public sealed record Example
{
    public required string Component { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }

    /// <summary>
    /// Builds the component of the picture, with the same calls and data as <see cref="Code"/>.
    /// New examples set this and not <see cref="Render"/>.
    /// </summary>
    public Func<UiTheme, IUiComponent>? Build { get; init; }

    /// <summary>The code a user writes to get this picture. The website and the key 'c' show it.</summary>
    public string Code { get; init; } = "";

    /// <summary>For pictures that are more than one component.</summary>
    public Func<UiTheme, ScreenBuffer>? Render { get; init; }

    /// <summary>Draws the example the way UI.Print does in a window with <paramref name="width"/> columns.</summary>
    public ScreenBuffer Draw(UiTheme theme, int width = 60)
    {
        if (Build is null) return Render!(theme);
        using var scope = ThemeManager.Use(theme);
        IUiComponent component = Build(theme);
        width = Math.Max(1, width);
        var buffer = ScreenBuffer.Create(width, Math.Max(1, component.Measure(width).Height));
        component.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
        return buffer;
    }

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