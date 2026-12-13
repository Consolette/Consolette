namespace Consolette;

/// <summary>The order in which people expect names: "img2" before "img10", and capital letters do not matter.</summary>
internal sealed class NaturalOrder : IComparer<string>
{
    public static NaturalOrder Names { get; } = new();

    public int Compare(string? a, string? b)
    {
        ReadOnlySpan<char> x = a, y = b;
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                ReadOnlySpan<char> first = Number(x, ref i), second = Number(y, ref j);
                int order = first.Length != second.Length ? first.Length - second.Length : first.SequenceCompareTo(second);
                if (order != 0) return order;
                continue;
            }

            int letters = char.ToLowerInvariant(x[i++]) - char.ToLowerInvariant(y[j++]);
            if (letters != 0) return letters;
        }

        int rest = (x.Length - i) - (y.Length - j);
        return rest != 0 ? rest : string.CompareOrdinal(a, b);
    }

    /// <summary>The digits at this place without zeros in front.</summary>
    private static ReadOnlySpan<char> Number(ReadOnlySpan<char> text, ref int at)
    {
        while (at < text.Length - 1 && text[at] == '0' && char.IsAsciiDigit(text[at + 1])) at++;
        int start = at;
        while (at < text.Length && char.IsAsciiDigit(text[at])) at++;
        return text[start..at];
    }
}
