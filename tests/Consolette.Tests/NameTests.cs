using System.Reflection;

namespace Consolette.Tests;

/// <summary>One thing has one name in the whole library, so that nobody has to guess.</summary>
public class NameTests
{
    /// <summary>Names that say what another name says already.</summary>
    private static readonly Dictionary<string, string> Better = new()
    {
        ["NoWrap"] = "Shorten",
        ["Crop"] = "Cut",
        ["Truncate"] = "Shorten",
        ["Centered"] = "Center",
        ["PageSize"] = "MaxRows",
        ["HideLegend"] = "Legend(false)",
        ["ShowLegend"] = "Legend",
        ["ShowPercentage"] = "Percent",
        ["Between"] = "Range",
        ["Complete"] = "Done",
        ["AddField"] = "Question",
        ["Foreground"] = "Color",
        ["Background"] = "On",
    };

    private static IEnumerable<MethodInfo> Chained() =>
        from type in typeof(UI).Assembly.GetExportedTypes()
        from method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        where !method.IsSpecialName && !type.IsEnum
        select method;

    [Fact]
    public void One_thing_has_one_name()
    {
        var doubled = Chained().Where(m => Better.ContainsKey(m.Name)).Select(m => $"{m.DeclaringType!.Name}.{m.Name}: say {Better[m.Name]}").Distinct();
        Assert.Empty(doubled);
    }

    [Fact]
    public void A_look_is_set_with_the_name_of_the_thing()
    {
        // "UiLog.With" gives a new log, and "WithColors" and "WithAsciiGlyphs" a changed copy of something that is not a component.
        var prefixed = Chained()
            .Where(m => typeof(UiComponent).IsAssignableFrom(m.DeclaringType) || m.DeclaringType == typeof(UiStyle))
            .Where(m => Starts(m.Name, "With") || Starts(m.Name, "Set"))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}").Distinct();
        Assert.Empty(prefixed);
    }

    private static bool Starts(string name, string word) =>
        name.Length > word.Length && name.StartsWith(word, StringComparison.Ordinal) && char.IsUpper(name[word.Length]);
}
