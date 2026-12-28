using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>The types of a property that can take a list of simple values: arrays, <c>List</c>, <c>HashSet</c> and their interfaces.</summary>
internal static class ListTypes
{
    // They stand here by name, so they work in AOT programs too.
    private static readonly (Type Item, Type List, Type Set, Func<object?[], object> ToList, Func<object?[], object> ToSet)[] Known =
        [Of<string>(), Of<int>(), Of<long>(), Of<double>(), Of<decimal>()];

    private static (Type, Type, Type, Func<object?[], object>, Func<object?[], object>) Of<T>() =>
        (typeof(T), typeof(List<T>), typeof(HashSet<T>), values => values.Cast<T>().ToList(), values => values.Cast<T>().ToHashSet());

    /// <summary>Makes the list from its values, or null when nobody can type one. Bytes are data and nothing that somebody types.</summary>
    public static Func<object?[], object>? MakerOf(Type type, out Type item)
    {
        item = type.IsSZArray ? type.GetElementType()! : type.IsGenericType && type.GenericTypeArguments is [var one] ? one : typeof(object);
        if (item == typeof(byte) || !ValueText.Knows(item)) return null;
        if (type.IsSZArray) return values => ArrayOf(type, values);
        Type own = item;
        if (Array.Find(Known, known => known.Item == own) is { Item: not null } found)
            return type.IsAssignableFrom(found.List) ? found.ToList : type.IsAssignableFrom(found.Set) ? found.ToSet : null;
        return RuntimeFeature.IsDynamicCodeSupported && type.GetGenericTypeDefinition() == typeof(List<>) ? values => ListOf(type, values) : null;
    }

    private static Array ArrayOf(Type type, object?[] values)
    {
        Array all = Array.CreateInstanceFromArrayType(type, values.Length);
        for (int i = 0; i < values.Length; i++) all.SetValue(values[i], i);
        return all;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "The library makes many lists itself, so the constructor of List is always there.")]
    private static object ListOf(Type type, object?[] values)
    {
        var all = (System.Collections.IList)Activator.CreateInstance(type)!;
        foreach (object? value in values) all.Add(value);
        return all;
    }
}
