using System.Globalization;
using System.Numerics;

namespace Consolette;

/// <summary>Adds up a column of a table.</summary>
internal static class TableSum
{
    /// <summary>The sum of all values, or null when they are no numbers or not of one kind. Empty cells do not count.</summary>
    public static object? Of(List<object?> values)
    {
        bool times = false, numbers = false, fractions = false, exact = false, large = false;
        foreach (object? value in values)
        {
            if (value is null) continue;
            if (!IsNumber(value)) return null;
            if (value is TimeSpan) times = true;
            else numbers = true;
            fractions |= value is double or float or Half;
            exact |= value is decimal;
            large |= ValueFormat.IsLarge(value);
        }

        if (times == numbers) return null; // nothing at all, or times beside numbers
        if (times) return Times(values);
        return fractions || (exact && large) ? Fractions(values) : large ? Large(values) : Exact(values);
    }

    /// <summary>A number that <see cref="UI.Values"/> shows as a component is no number any more.</summary>
    private static bool IsNumber(object value) =>
        (value is TimeSpan || ValueFormat.IsNumber(value)) && UI.Values.Of(value)?.Look(value) is null;

    private static object Times(List<object?> values)
    {
        Int128 ticks = 0;
        foreach (object? value in values) ticks += value is TimeSpan time ? time.Ticks : 0;
        return ticks > long.MaxValue || ticks < long.MinValue ? Said("too long") : new TimeSpan((long)ticks);
    }

    private static double Fractions(List<object?> values)
    {
        double sum = 0;
        foreach (object? value in values) sum += value is null ? 0 : ValueFormat.ToDouble(value);
        return sum;
    }

    private static object Large(List<object?> values)
    {
        foreach (object? value in values)
        {
            if (value is BigInteger) return Endless(values);
        }

        try
        {
            Int128 sum = 0;
            foreach (object? value in values) sum = checked(sum + (value is UInt128 number ? (Int128)number : Whole(value)));
            return sum;
        }
        catch (OverflowException)
        {
            return Fractions(values);
        }
    }

    /// <summary>A method of its own: a native program without such numbers does not carry the part of .NET for them.</summary>
    private static BigInteger Endless(List<object?> values)
    {
        BigInteger sum = 0;
        foreach (object? value in values) sum += value switch { BigInteger number => number, UInt128 number => number, _ => Whole(value) };
        return sum;
    }

    private static Int128 Whole(object? value) => value switch
    {
        null => 0,
        Int128 number => number,
        nint number => number,
        nuint number => number,
        _ => (Int128)Convert.ToDecimal(value, CultureInfo.InvariantCulture),
    };

    private static object Exact(List<object?> values)
    {
        try
        {
            decimal sum = 0;
            foreach (object? value in values) sum += value switch { null => 0, nint number => number, nuint number => number, _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture) };
            return sum;
        }
        catch (OverflowException)
        {
            return Fractions(values); // too large for an exact number
        }
    }
}
