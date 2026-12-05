using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// One runnable example: a component to draw and the code a user writes to get it.
/// The website and the showcase both show examples, so the picture on the page is what the
/// terminal shows. tests/docs/check_code.py runs every <see cref="Code"/> and compares it with the picture.
/// </summary>
public sealed record Example
{
    /// <summary>The page the example is on.</summary>
    public required string Component { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }

    /// <summary>Builds the picture, with the same calls and data as <see cref="Code"/>.</summary>
    public required Func<UiTheme, IUiComponent> Build { get; init; }

    /// <summary>The code a user writes to get this picture. The website and the key 'c' show it.</summary>
    public required string Code { get; init; }

    /// <summary>The components of an animation, one per frame. Null for a still picture.</summary>
    public Func<UiTheme, IReadOnlyList<IUiComponent>>? Steps { get; init; }

    /// <summary>The theme of an example that shows one theme. Null: the theme that is chosen.</summary>
    public UiTheme? Theme { get; init; }

    /// <summary>Draws the example the way UI.Print does in a window with <paramref name="width"/> columns.</summary>
    public ScreenBuffer Draw(UiTheme theme, int width = 64)
    {
        using var scope = ThemeManager.Use(Theme ?? theme);
        return Draw(Build(Theme ?? theme), width);
    }

    /// <summary>Draws every frame of the animation, or the picture when there is none.</summary>
    public IReadOnlyList<ScreenBuffer> DrawFrames(UiTheme theme, int width = 64)
    {
        if (Steps is null) return [Draw(theme, width)];
        using var scope = ThemeManager.Use(Theme ?? theme);
        return [.. Steps(Theme ?? theme).Select(step => Draw(step, width))];
    }

    private static ScreenBuffer Draw(IUiComponent component, int width)
    {
        width = Math.Max(1, width);
        var buffer = ScreenBuffer.Create(width, Math.Max(1, component.Measure(width).Height));
        component.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
        return buffer;
    }
}

/// <summary>Every example, grouped by component. The website, the showcase and the tests use it.</summary>
public static class Catalog
{
    public static IReadOnlyList<Example> All { get; } =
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
        .. LayoutExamples.All,
        .. ColumnsExamples.All,
        .. RuleExamples.All,
        .. CalloutExamples.All,
        .. BadgeExamples.All,
        .. KeyValueListExamples.All,
        .. StatCardExamples.All,
        .. SparklineExamples.All,
        .. ThemeExamples.All,
        .. RecipeExamples.All,
    ];

    /// <summary>Distinct component names, in catalog order.</summary>
    public static IReadOnlyList<string> Components { get; } = [.. All.Select(e => e.Component).Distinct()];

    /// <summary>Examples for one component, in catalog order.</summary>
    public static IReadOnlyList<Example> ForComponent(string component) => [.. All.Where(e => e.Component == component)];
}

/// <summary>One example per preset of a component: the names come from the library, so the list is always complete.</summary>
public static class Presets
{
    /// <summary>One example for every preset. In <paramref name="code"/> the word STYLE stands for the preset.</summary>
    public static IEnumerable<Example> Examples<TStyle>(string component, Type presets, Func<TStyle, IUiComponent> build, string code) =>
        Of<TStyle>(presets).Select(p => new Example
        {
            Component = component, Name = p.Name,
            Description = $"{presets.Name}.{p.Name}",
            Build = _ => build(p.Style),
            Code = code.Replace("STYLE", $"{presets.Name}.{p.Name}", StringComparison.Ordinal),
        });

    public static IEnumerable<(string Name, TStyle Style)> Of<TStyle>(Type presets) =>
        presets.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(TStyle))
            .Select(p => (p.Name, (TStyle)p.GetValue(null)!));
}

/// <summary>The lines that UI.Ok, UI.Warn and the others print, as components for a picture.</summary>
internal static class Lines
{
    private static UiTheme Theme => ThemeManager.Current;

    public static IUiComponent Heading(string text) => UI.Line().Styled(text, Theme.HeadingStyle);
    public static IUiComponent Ok(string text) => UI.Line().Success($"{Theme.Glyphs.CheckBoxChecked} {text}");
    public static IUiComponent Warn(string text) => UI.Line().Warning($"! {text}");
    public static IUiComponent Error(string text) => UI.Line().Error($"✗ {text}");
    public static IUiComponent Muted(string text) => UI.Line().Muted(text);
}
