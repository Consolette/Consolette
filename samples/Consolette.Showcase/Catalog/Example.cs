using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Consolette.Rendering;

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
    public required Func<UiTheme, UiComponent> Build { get; init; }

    /// <summary>The code a user writes to get this picture. The website and the key 'c' show it.</summary>
    public required string Code { get; init; }

    /// <summary>The pictures of an example that moves, each with its time. Null for a still picture.</summary>
    public Func<UiTheme, IReadOnlyList<Step>>? Steps { get; init; }

    /// <summary>The theme of an example that shows one theme. Null: the theme that is chosen.</summary>
    public UiTheme? Theme { get; init; }

    /// <summary>The letters in the picture are pixels, not a text that somebody reads.</summary>
    public bool IsDrawing { get; init; }

    /// <summary>
    /// An example that is one expression. Its code is read from the call itself, so picture and code cannot differ.
    /// Give <paramref name="code"/> only when a user would write it in another way.
    /// </summary>
    public static Example Of(string component, string name, string description, Func<UiComponent> build,
        [CallerArgumentExpression(nameof(build))] string code = "") =>
        new() { Component = component, Name = name, Description = description, Build = _ => build(), Code = Snippet(code) };

    /// <summary>Turns the text of a lambda into code that prints: "() => new Rule()" becomes "new Rule().Print();".</summary>
    internal static string Snippet(string lambda)
    {
        int arrow = lambda.IndexOf("=>", StringComparison.Ordinal);
        if (arrow < 0 || !Head.IsMatch(lambda[..arrow])) return lambda; // code written by hand
        string[] lines = lambda[(arrow + 2)..].Trim().ReplaceLineEndings("\n").Split('\n');
        if (lines.Length == 1) return lines[0] + ".Print();";
        int indent = lines.Skip(1).Where(l => l.Trim().Length > 0).Min(l => l.Length - l.TrimStart().Length);
        return string.Join('\n', [lines[0], .. lines.Skip(1).Select(l => l.Trim().Length == 0 ? "" : "    " + l[indent..]), "    .Print();"]);
    }

    private static readonly Regex Head = new(@"^\s*(\(\s*\)|\w+|_)\s*$");

    /// <summary>Draws the example the way UI.Print does in a window with <paramref name="width"/> columns.</summary>
    public ScreenBuffer Draw(UiTheme theme, int width = 64)
    {
        using var scope = ThemeManager.Use(Theme ?? theme);
        return Draw(Build(Theme ?? theme), width);
    }

    /// <summary>Draws every picture of the film, or the one picture when nothing moves.</summary>
    public IReadOnlyList<ScreenBuffer> DrawFrames(UiTheme theme, int width = 64) => [.. DrawFilm(theme, width).Select(step => step.Picture)];

    /// <summary>Draws at most <paramref name="most"/> pictures of the film, each with its time. The whole film takes the same time then.</summary>
    public IReadOnlyList<(ScreenBuffer Picture, int Milliseconds)> DrawFilm(UiTheme theme, int width = 64, int most = int.MaxValue) =>
        [.. Step.Fewer(Film(theme), most).Select(step => (Draw(step, theme, width), step.Milliseconds))];

    /// <summary>The pictures of the film with their times. An example that does not move has one picture, which stays.</summary>
    public IReadOnlyList<Step> Film(UiTheme theme)
    {
        using var scope = ThemeManager.Use(Theme ?? theme);
        return Steps is null ? [new Step(Build(Theme ?? theme), 0)] : Steps(Theme ?? theme);
    }

    /// <summary>Draws one picture of the film.</summary>
    public ScreenBuffer Draw(Step step, UiTheme theme, int width = 64)
    {
        using var scope = ThemeManager.Use(Theme ?? theme);
        return Draw(step.Picture, width);
    }

    /// <summary>
    /// The same example as a film, for a component that moves by itself when it stands in a live picture. After so many pictures it
    /// looks as at the beginning, so the film goes round without a jump.
    /// </summary>
    public Example Moves(int pictures, int milliseconds) => this with { Steps = Movie.Round(Build, pictures, milliseconds) };

    /// <summary>The same for a component with a spinner in it.</summary>
    public Example Moves(SpinnerStyle spinner) => Moves(spinner.Frames.Length, spinner.Interval);

    private static ScreenBuffer Draw(UiComponent component, int width)
    {
        width = Math.Max(1, width);
        var buffer = ScreenBuffer.Create(width, Math.Max(1, component.Measure(width).Height));
        component.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
        return buffer;
    }
}

/// <summary>One example per preset of a component: the names come from the library, so the list is always complete.</summary>
public static class Presets
{
    /// <summary>One example for every preset. The word "style" in the lambda becomes the name of the preset in the code.</summary>
    public static IEnumerable<Example> Examples<TStyle>(string component, Type presets, Func<TStyle, UiComponent> build,
        string prefix = "", [CallerArgumentExpression(nameof(build))] string code = "") =>
        Of<TStyle>(presets).Select(p => new Example
        {
            Component = component,
            Name = prefix + p.Name,
            Description = $"{presets.Name}.{p.Name}",
            Build = _ => build(p.Style),
            Code = Regex.Replace(Example.Snippet(code), @"\bstyle\b", $"{presets.Name}.{p.Name}"),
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

    public static UiComponent Heading(string text) => UI.Line().Styled(text, Theme.HeadingStyle);
    public static UiComponent Ok(string text) => UI.Line().Success($"{Theme.Glyphs.CheckBoxChecked} {text}");
    public static UiComponent Warn(string text) => UI.Line().Warning($"! {text}");
    public static UiComponent Error(string text) => UI.Line().Error($"✗ {text}");
    public static UiComponent Muted(string text) => UI.Line().Muted(text);
}
