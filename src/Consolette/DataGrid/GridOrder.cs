using System.Globalization;

namespace Consolette;

/// <summary>
/// Puts values into an order that people expect: numbers and dates by their value, "worker-2" before "worker-10",
/// upper case and accents do not matter, and what is missing comes last. Rows with the same value keep their order.
/// </summary>
internal static class GridOrder
{
    /// <summary>The numbers of the rows in their new order.</summary>
    public static int[] Sort(object?[] values, bool descending)
    {
        switch (KindOf(values))
        {
            case Kind.Whole: return By(values, Whole, static (a, b) => a.CompareTo(b), descending);
            case Kind.Number: return By(values, Number, static (a, b) => a.CompareTo(b), descending);
            case Kind.Own:
                try
                {
                    return By(values, static value => (IComparable)value, static (a, b) => a.CompareTo(b), descending);
                }
                catch (Exception e) when (e is InvalidOperationException or ArgumentException)
                {
                    // For example a pair whose parts cannot be compared: then its text decides.
                }

                break;
        }

        return By(values, static value => Fuzzy.Fold(TextOf(value)), Natural, descending);
    }

    private enum Kind { Text, Whole, Number, Own }

    private static Kind KindOf(object?[] values)
    {
        Type? type = null;
        bool same = true, whole = true, number = true;
        foreach (object? value in values)
        {
            if (IsMissing(value)) continue;
            type ??= value!.GetType();
            same &= type == value!.GetType();
            whole = whole && value is int or long or short or byte or sbyte or uint or ushort or bool or DateTime or DateOnly or TimeOnly or TimeSpan or DateTimeOffset or Enum;
            number = number && (value is double or float or decimal or int or long or short or byte or sbyte or uint or ushort or ulong
                || (value is string or TableCell && double.TryParse(TextOf(value), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _)));
            if (!same && !number) return Kind.Text;
        }

        if (type is null) return Kind.Text;
        if (same && whole) return Kind.Whole;
        if (number) return Kind.Number;
        return same && type != typeof(string) && typeof(IComparable).IsAssignableFrom(type) ? Kind.Own : Kind.Text;
    }

    private static bool IsMissing(object? value) => value switch
    {
        null or double.NaN or float.NaN => true,
        string text => text.Length == 0,
        TableCell { Block: null } cell => cell.Text is "" or "–",
        _ => false,
    };

    private static long Whole(object value) => value switch
    {
        DateTime time => time.Ticks,
        DateTimeOffset time => time.UtcTicks,
        DateOnly day => day.DayNumber,
        TimeOnly time => time.Ticks,
        TimeSpan time => time.Ticks,
        _ => Convert.ToInt64(value, CultureInfo.InvariantCulture),
    };

    private static double Number(object value) => value is string or TableCell
        ? double.Parse(TextOf(value), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture)
        : Convert.ToDouble(value, CultureInfo.InvariantCulture);

    private static string TextOf(object value) => value switch
    {
        string text => text,
        TableCell { Block: null } cell => cell.Text,
        TableCell { Block.AsText: { } line } => line.PlainText,
        StyledLine line => line.PlainText,
        UiComponent component => component.ToText(),
        _ => RowKit.CellText(value),
    };

    private static int[] By<TKey>(object?[] values, Func<object, TKey> key, Comparison<TKey> compare, bool descending)
    {
        var keys = new (TKey Key, int Row)[values.Length];
        var order = new int[values.Length];
        int count = 0, last = values.Length;
        for (int row = values.Length - 1; row >= 0; row--)
        {
            if (IsMissing(values[row])) order[--last] = row;
        }

        for (int row = 0; row < values.Length; row++)
        {
            if (!IsMissing(values[row])) keys[count++] = (key(values[row]!), row);
        }

        int sign = descending ? -1 : 1;
        keys.AsSpan(0, count).Sort((a, b) =>
        {
            int result = compare(a.Key, b.Key);
            return result != 0 ? Math.Sign(result) * sign : a.Row - b.Row;
        });
        for (int i = 0; i < count; i++) order[i] = keys[i].Row;
        return order;
    }

    /// <summary>Compares two texts. The numbers in them count as numbers.</summary>
    public static int Natural(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            char x = a[i], y = b[j];
            if (!char.IsAsciiDigit(x) || !char.IsAsciiDigit(y))
            {
                if (x != y) return x - y;
                i++;
                j++;
                continue;
            }

            while (i < a.Length && a[i] == '0') i++;
            while (j < b.Length && b[j] == '0') j++;
            int first = i, second = j;
            while (i < a.Length && char.IsAsciiDigit(a[i])) i++;
            while (j < b.Length && char.IsAsciiDigit(b[j])) j++;
            int difference = i - first - (j - second);
            if (difference == 0) difference = a.AsSpan(first, i - first).SequenceCompareTo(b.AsSpan(second, j - second));
            if (difference != 0) return difference;
        }

        return a.Length - i - (b.Length - j);
    }
}
