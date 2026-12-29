using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

/// <summary>What an object is for a table or a list of names and values.</summary>
internal enum ObjectKind
{
    /// <summary>A text, a number, a component: it is shown as it is.</summary>
    Value,

    /// <summary>Values without names.</summary>
    Tuple,

    /// <summary>Names with values.</summary>
    Dictionary,

    /// <summary>Values one after the other.</summary>
    List,

    /// <summary>An object with properties.</summary>
    Object,
}

/// <summary>A property and the name that it has for people: the same one in a table, a list and a form.</summary>
internal sealed record ObjectProperty(PropertyInfo Info, string Label)
{
    /// <summary>The value of the property. One that throws says why in its place, the others stay.</summary>
    public object? Of(object item)
    {
        try
        {
            return Info.GetValue(item);
        }
        catch (TargetInvocationException error)
        {
            return new TableCell("✗ " + RowKit.OneRow(ErrorText.Of(error.InnerException ?? error))).Tone(Tone.Error);
        }
    }
}

/// <summary>Takes objects apart: the properties of a class, the entries of a dictionary, the elements of a list.</summary>
internal static class ObjectParts
{
    private const string Trimmed = "In a trimmed program a type that nobody has named can have fewer properties. Then there are fewer columns, and never wrong ones.";

    private static readonly ConditionalWeakTable<Type, ObjectProperty[]> Known = [];

    // ------------------------------------------------------------------ kinds

    public static ObjectKind KindOf(Type type)
    {
        if (IsValue(type)) return ObjectKind.Value;
        if (typeof(ITuple).IsAssignableFrom(type)) return ObjectKind.Tuple;
        if (IsDictionary(type)) return ObjectKind.Dictionary;
        // A collection of the program can have properties of its own, and a group of LINQ has a key.
        return type.IsArray || (typeof(IEnumerable).IsAssignableFrom(type) && IsCollection(type.Namespace)) ? ObjectKind.List : ObjectKind.Object;
    }

    /// <summary>True when the object has names and values. The usual dictionaries need no look at their type.</summary>
    public static bool IsDictionary(object item) => item is IDictionary || (Features.Reflection && KindOf(item.GetType()) == ObjectKind.Dictionary);

    private static bool IsCollection(string? place) =>
        place is "System.Text.Json.Nodes" || place?.StartsWith("System.Collections", StringComparison.Ordinal) == true;

    /// <summary>
    /// A text or a number has no properties that somebody wants to see, and a small own type (a struct) that <see cref="UI.Values"/> knows has a look.
    /// </summary>
    private static bool IsValue(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || type == typeof(byte[]) || type.IsPrimitive || type.IsEnum || type == typeof(Uri) || type == typeof(Version)
            || (type.Namespace is "System" or "System.Numerics" && typeof(IFormattable).IsAssignableFrom(type))
            || typeof(UiComponent).IsAssignableFrom(type) || type == typeof(TableCell) || (type.Namespace is "System.Text.Json.Nodes" && IsJson(type))
            || (type.IsValueType && UI.Values.Find(type) is not null);
    }

    /// <summary>A method of its own: only a program with JSON has to load the part of .NET for it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsJson(Type type) => typeof(JsonValue).IsAssignableFrom(type);

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Trimmed)]
    private static bool IsDictionary(Type type) =>
        typeof(IDictionary).IsAssignableFrom(type) || (Features.Reflection && (IsPairs(type) || Array.Exists(type.GetInterfaces(), IsPairs)));

    private static bool IsPairs(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
        && type.GetGenericArguments()[0] is { IsGenericType: true } pair && pair.GetGenericTypeDefinition() == typeof(KeyValuePair<,>);

    // ------------------------------------------------------------------ properties

    /// <summary>The properties of a type that can be read. An interface has those of its own interfaces too, and they come first.</summary>
    public static ObjectProperty[] Properties([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
    {
        if (Known.TryGetValue(type, out ObjectProperty[]? known)) return known;
        List<PropertyInfo> all = [.. type.IsInterface ? Inherited(type) : [], .. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)];
        var found = new List<ObjectProperty>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            PropertyInfo property = all[i];
            if (property.GetMethod is not { IsPublic: true } || property.GetIndexParameters().Length > 0 || property.PropertyType.IsByRefLike || property.PropertyType.IsPointer) continue;
            if (type.IsInterface && all.FindLastIndex(other => other.Name == property.Name) != i) continue; // the interface itself says it again
            found.Add(new ObjectProperty(property, PropertyFacts.LabelOf(property)));
        }

        ObjectProperty[] made = [.. found];
        Known.AddOrUpdate(type, made);
        return made;
    }

    /// <summary>The properties of the object that is there, whatever type the program has given it.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = Trimmed)]
    public static ObjectProperty[] PropertiesOf(object item) => Properties(item.GetType());

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Trimmed)]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = Trimmed)]
    private static IEnumerable<PropertyInfo> Inherited(Type type) => type.GetInterfaces().SelectMany(one => one.GetProperties());

    // ------------------------------------------------------------------ dictionaries and lists

    /// <summary>The names and values of any kind of dictionary.</summary>
    public static IEnumerable<(string Name, object? Value)> Entries(object? item)
    {
        switch (item)
        {
            case IDictionary entries:
                foreach (DictionaryEntry entry in entries) yield return (RowKit.Text(entry.Key), entry.Value);
                break;
            case IEnumerable<KeyValuePair<string, object?>> entries:
                foreach ((string name, object? value) in entries) yield return (name, value);
                break;
            case IEnumerable<KeyValuePair<string, JsonNode?>> entries:
                foreach ((string name, JsonNode? value) in entries) yield return (name, Plain(value));
                break;
            case IEnumerable entries:
                foreach (object? entry in entries)
                    if (entry is not null) yield return Pair(entry);
                break;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "A pair that is made in the program has both of its properties.")]
    private static (string Name, object? Value) Pair(object entry)
    {
        if (!Features.Reflection) return (entry.ToString() ?? string.Empty, null);
        Type type = entry.GetType();
        return (RowKit.Text(type.GetProperty("Key")?.GetValue(entry)), type.GetProperty("Value")?.GetValue(entry));
    }

    /// <summary>The value with this name, or null.</summary>
    public static object? Find(object? item, string name)
    {
        if (item is IDictionary<string, object?> quick) return quick.TryGetValue(name, out object? found) ? found : null;
        foreach ((string key, object? value) in Entries(item))
            if (key == name) return value;
        return null;
    }

    /// <summary>The number of values in a tuple or a list.</summary>
    public static int Count(object? item) => item switch
    {
        ITuple tuple => tuple.Length,
        ICollection list => list.Count,
        IEnumerable list => list.Cast<object?>().Count(),
        _ => 0,
    };

    /// <summary>The value at this place of a tuple or a list, or null behind its end.</summary>
    public static object? At(object? item, int index) => item switch
    {
        ITuple tuple => index < tuple.Length ? tuple[index] : null,
        Array { Rank: > 1 } grid => grid.Cast<object?>().ElementAtOrDefault(index),
        IList list => index < list.Count ? list[index] : null,
        IEnumerable list => Plain(list.Cast<object?>().ElementAtOrDefault(index)),
        _ => null,
    };

    /// <summary>A number or a text of JSON as a value of .NET, so that a column of numbers is one.</summary>
    private static object? Plain(object? value)
    {
        if (value is not JsonValue node) return value;
        using JsonDocument document = JsonDocument.Parse(node.ToJsonString());
        return Table.JsonValue(document.RootElement);
    }
}
