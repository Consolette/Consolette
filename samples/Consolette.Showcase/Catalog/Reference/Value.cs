using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>Writes a value the way it stands in C#.</summary>
internal static class Value
{
    /// <summary>A list with more parts than this ends with "…".</summary>
    private const int MostParts = 6;

    /// <summary>The value that a parameter has when nothing is given.</summary>
    public static IEnumerable<CodePart> OfDefault(ParameterInfo parameter)
    {
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return parameter.DefaultValue switch
        {
            null when type.IsValueType && type == parameter.ParameterType => [new("default")],
            var number when number is not null && type.IsEnum => Of(Enum.ToObject(type, number)),
            var value => Of(value),
        };
    }

    public static IEnumerable<CodePart> Of(object? value) => value switch
    {
        null => [new("null")],
        bool yes => [new(yes ? "true" : "false")],
        string text => [new($"\"{Signs(text)}\"")],
        char letter => [new($"'{Signs($"{letter}")}'")],
        Enum name => OfEnum(name),
        UiColor color => OfColor(color),
        ITuple parts => [new("("), .. Joined(Enumerable.Range(0, parts.Length).Select(i => Of(parts[i]))), new(")")],
        IEnumerable list => OfList([.. list.Cast<object?>()]),
        IFormattable number => [new(number.ToString(null, CultureInfo.InvariantCulture))],
        _ => OfObject(value),
    };

    private static IEnumerable<CodePart> OfEnum(Enum value)
    {
        Type type = value.GetType();
        string[] names = $"{value}".Split(", ");
        return names.SelectMany((name, i) => (CodePart[])[.. i > 0 ? [new CodePart(" | ")] : Array.Empty<CodePart>(), new(type.Name, type), new("." + name)]);
    }

    /// <summary>A color can be given as a text, so "#262a34" is the shortest way to write it.</summary>
    private static IEnumerable<CodePart> OfColor(UiColor color) => color.Kind == ColorKind.None ? [new(nameof(UiColor), typeof(UiColor)), new($".{nameof(UiColor.None)}")] : [new($"\"{color}\"")];

    private static IEnumerable<CodePart> OfList(object?[] parts) =>
        [new("["), .. Joined(parts.Take(MostParts).Select(Of)), new(parts.Length > MostParts ? ", …]" : "]")];

    /// <summary>A look has a name when it is one of the ready-made ones: <c>PaneStyles.Rounded</c>.</summary>
    private static IEnumerable<CodePart> OfObject(object value)
    {
        Type type = value.GetType();
        Type? names = Library.Named(type);
        PropertyInfo? name = names?.GetProperties(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(property => property.PropertyType == type && value.Equals(property.GetValue(null)));
        if (name is not null) return [new(names!.Name, names), new("." + name.Name)];
        return [new("new "), new(Library.ShortName(type), Library.Definition(type)), new("()")];
    }

    private static IEnumerable<CodePart> Joined(IEnumerable<IEnumerable<CodePart>> parts) => parts.SelectMany((part, i) => i > 0 ? part.Prepend(new(", ")) : part);

    private static string Signs(string text) => text.Replace("\\", @"\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal).Replace("\e", "\\e", StringComparison.Ordinal).Replace("\0", "\\0", StringComparison.Ordinal);
}
