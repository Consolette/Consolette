using System.Globalization;

namespace Consolette;

/// <summary>
/// Puts values into an order that people expect: numbers and dates by their value, "worker-2" before "worker-10",
/// upper case and accents do not matter, and what is missing comes last. Rows with the same value keep their order.
/// </summary>
internal sealed class GridOrder
{
    private const int Few = 8; // so many times more rows have to be there, or sorting all of them again is as fast

    private readonly Kind _kind;
    private readonly Type? _type; // null when no row has a value
    private readonly int _sign;

    private GridOrder(int[] rows, Kind kind, Type? type, int sign) => (Rows, _kind, _type, _sign) = (new(rows), kind, type, sign);

    /// <summary>The numbers of the rows in this order.</summary>
    public Grown<int> Rows { get; }

    /// <summary>Sorts rows by these values.</summary>
    public static GridOrder Of(object?[] values, bool descending)
    {
        int sign = descending ? -1 : 1;
        Kind kind = KindOf(values, out Type? type);
        switch (kind)
        {
            case Kind.Whole: return new(By(values, Whole, static (a, b) => a.CompareTo(b), sign), kind, type, sign);
            case Kind.Number: return new(By(values, Number, static (a, b) => a.CompareTo(b), sign), kind, type, sign);
            case Kind.Own:
                try
                {
                    return new(By(values, static value => (IComparable)value, static (a, b) => a.CompareTo(b), sign), kind, type, sign);
                }
                catch (Exception e) when (e is InvalidOperationException or ArgumentException)
                {
                    // For example a pair whose parts cannot be compared: then its text decides.
                }

                break;
        }

        return new(By(values, static value => Fuzzy.Fold(TextOf(value)), Natural, sign), Kind.Text, type, sign);
    }

    /// <summary>The same order with more rows in it. Null when all of them have to be sorted again, for example because a value is of another kind.</summary>
    public GridOrder? With(int[] more, Func<int, object?> value) =>
        _type is not null && more.Length <= Rows.Length / Few && Array.TrueForAll(more, row => IsOfKind(value(row))) && Put(Rows.Span, more, value) is { } rows
            ? new(rows, _kind, _type, _sign) : null;

    /// <summary>Puts more rows among some that are in this order, behind the ones with the same value. Null when their values cannot be compared.</summary>
    public int[]? Put(ReadOnlySpan<int> rows, int[] more, Func<int, object?> value)
    {
        try
        {
            more = [.. more];
            Array.Sort(more, (a, b) => Compare(value(a), value(b)) is not 0 and var order ? order : a - b);
            var all = new int[rows.Length + more.Length];
            int done = 0;
            for (int i = 0; i < more.Length; i++)
            {
                object? own = value(more[i]);
                int at = done, end = rows.Length;
                while (at < end)
                {
                    int middle = (at + end) / 2;
                    if (Compare(value(rows[middle]), own) <= 0) at = middle + 1;
                    else end = middle;
                }

                rows[done..at].CopyTo(all.AsSpan(done + i));
                all[at + i] = more[i];
                done = at;
            }

            rows[done..].CopyTo(all.AsSpan(done + more.Length));
            return all;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private int Compare(object? a, object? b)
    {
        if (IsMissing(a) || IsMissing(b)) return IsMissing(a) ? IsMissing(b) ? 0 : 1 : -1;
        return _sign * Math.Sign(_kind switch
        {
            Kind.Whole => Whole(a!).CompareTo(Whole(b!)),
            Kind.Number => Number(a!).CompareTo(Number(b!)),
            Kind.Own => ((IComparable)a!).CompareTo(b),
            _ => Natural(Fuzzy.Fold(TextOf(a!)), Fuzzy.Fold(TextOf(b!))),
        });
    }

    private enum Kind { Text, Whole, Number, Own }

    /// <summary>True when one more value of this kind changes nothing for the others.</summary>
    private bool IsOfKind(object? value) => IsMissing(value) || _kind switch
    {
        Kind.Whole or Kind.Own => value!.GetType() == _type,
        Kind.Number => IsNumber(value!),
        _ => true,
    };

    private static bool IsWhole(object value) =>
        value is int or long or short or byte or sbyte or uint or ushort or bool or DateTime or DateOnly or TimeOnly or TimeSpan or DateTimeOffset or Enum;

    private static bool IsNumber(object value) => value is double or float or decimal or int or long or short or byte or sbyte or uint or ushort or ulong
        || (value is string or TableCell && double.TryParse(TextOf(value), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _));

    private static Kind KindOf(object?[] values, out Type? type)
    {
        type = null;
        bool same = true, whole = true, number = true;
        foreach (object? value in values)
        {
            if (IsMissing(value)) continue;
            type ??= value!.GetType();
            same &= type == value!.GetType();
            whole = whole && IsWhole(value);
            number = number && IsNumber(value);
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

    private static int[] By<TKey>(object?[] values, Func<object, TKey> key, Comparison<TKey> compare, int sign)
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
