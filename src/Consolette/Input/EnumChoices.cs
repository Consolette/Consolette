using System.Globalization;

namespace Consolette;

/// <summary>The values of an enum as items of a list. A value with several flags is several items, so no flag gets lost.</summary>
internal static class EnumChoices
{
    /// <summary>All values that have a name, each one once.</summary>
    public static IEnumerable<object> Named(Type type) => Enum.GetNames(type).Select(name => Enum.Parse(type, name)).Distinct();

    /// <summary>True for an enum with <c>[Flags]</c>: a value can be some of them together.</summary>
    public static bool IsFlags(Type type) => type.IsEnum && type.IsDefined(typeof(FlagsAttribute), inherit: false);

    /// <summary>
    /// The flags one by one. "None" is what stays when nothing is chosen, and "All" is only other flags together, so both are no items. A part of
    /// <paramref name="start"/> without a name is one more item.
    /// </summary>
    public static List<object?> Flags(Type type, object? start)
    {
        List<object> named = [.. Named(type)];
        List<object?> flags = [.. named.Where(value => Bits(value) != 0 && Bits(value) != Union(named.Where(other => IsIn(other, value) && Bits(other) != Bits(value))))];
        ulong rest = start is null ? 0 : Bits(start) & ~Union(flags.Where(flag => IsIn(flag!, start))!);
        if (rest != 0) flags.Add(Enum.ToObject(type, rest));
        return flags;
    }

    /// <summary>True when all bits of the flag are in the value.</summary>
    public static bool IsIn(object flag, object value) => (Bits(flag) & ~Bits(value)) == 0;

    /// <summary>The flags together as one value.</summary>
    public static object Together(Type type, IEnumerable<object?> flags) => Enum.ToObject(type, Union(flags!));

    /// <summary>True for a 0 that has no name.</summary>
    public static bool IsUnnamedZero(Enum value) => Bits(value) == 0 && !Enum.IsDefined(value.GetType(), value);

    private static ulong Union(IEnumerable<object> values) => values.Aggregate(0UL, (all, one) => all | Bits(one));

    private static ulong Bits(object value) => ((Enum)value).GetTypeCode() == TypeCode.UInt64
        ? Convert.ToUInt64(value, CultureInfo.InvariantCulture)
        : unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture));
}
