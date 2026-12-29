using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Consolette.Playground;

/// <summary>A ready-made value of a knob: its name, the way it stands in C#, and what the code needs around it.</summary>
internal record Option(string Name, string Code)
{
    /// <summary>Declarations that stand above the code, for example the data.</summary>
    public string Above { get; init; } = string.Empty;

    /// <summary>Types that stand below the code.</summary>
    public string Below { get; init; } = string.Empty;

    /// <summary>Words of the lambdas here that have another name in the code that is shown.</summary>
    public IReadOnlyList<(string From, string To)> Words { get; init; } = [];
}

/// <summary>An option with its value.</summary>
internal sealed record Option<T>(string Name, T Value, string Code) : Option(Name, Code);

/// <summary>Options that many components need.</summary>
internal static class Options
{
    /// <summary>All presets of a class like <see cref="TableStyles"/> with their names. The class keeps them in public properties.</summary>
    public static IReadOnlyList<Option<T>> Looks<T>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets) =>
        [.. presets.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(T))
            .Select(property => new Option<T>(property.Name, (T)property.GetValue(null)!, $"{presets.Name}.{property.Name}"))];

    /// <summary>The options with one more in front: the component chooses by itself.</summary>
    public static IReadOnlyList<Option<T>> OrAuto<T>(IReadOnlyList<Option<T>> options) => [new Option<T>(Knob.Auto, default!, string.Empty), .. options];

    /// <summary>Every value of an enum.</summary>
    public static IReadOnlyList<Option<T>> Every<T>() where T : struct, Enum =>
        [.. Enum.GetValues<T>().Select(value => new Option<T>(value.ToString(), value, $"{typeof(T).Name}.{value}"))];

    /// <summary>The tones: colors with a meaning.</summary>
    public static IReadOnlyList<Option<Tone>> Tones { get; } = Every<Tone>();

    /// <summary>The sides of a row.</summary>
    public static IReadOnlyList<Option<TextAlignment>> Sides { get; } = Every<TextAlignment>();

    /// <summary>All themes.</summary>
    public static IReadOnlyList<Option<UiTheme>> Themes { get; } =
        [.. ThemeNames.All.Select(theme => new Option<UiTheme>(theme.Name, theme.Theme, $"UiThemes.{theme.Name}"))];

    /// <summary>Some texts, each with a name. In the code they stand in a variable.</summary>
    public static IReadOnlyList<Option<string>> Texts(string variable, params (string Name, string Text)[] texts) =>
        [.. texts.Select(text => new Option<string>(text.Name, text.Text, variable) { Above = $"string {variable} = {CodeText.Raw(text.Text)};" })];

    /// <summary>Icons that move, each group with a name. In the code they stand one after the other.</summary>
    public static IReadOnlyList<Option<string[]>> Icons { get; } =
    [
        Icon("Usual"), Icon("Circles", "◐", "◓", "◑", "◒"), Icon("Arrows", "←", "↖", "↑", "↗", "→", "↘", "↓", "↙"),
        Icon("Earth", "🌍", "🌎", "🌏"), Icon("Words", "Reading", "Checking", "Saving"),
    ];

    /// <summary>One group of icons.</summary>
    public static Option<string[]> Icon(string name, params string[] signs) => new(name, signs, string.Join(", ", signs.Select(sign => $"\"{sign}\"")));

    /// <summary>Some lists of numbers, each with a name.</summary>
    public static IReadOnlyList<Option<double[]>> Numbers(string variable, params (string Name, double[] Values)[] lists) =>
        [.. lists.Select(list => new Option<double[]>(list.Name, list.Values, variable)
        {
            Above = $"double[] {variable} = [{string.Join(", ", list.Values.Select(CodeText.Number))}];",
        })];
}
