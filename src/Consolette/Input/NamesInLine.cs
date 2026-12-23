namespace Consolette;

/// <summary>Reads a line with several names and commas between them. A name can have a comma itself: the longest name that fits wins.</summary>
internal static class NamesInLine
{
    /// <summary>Splits the line at the commas that do not belong to one of the <paramref name="names"/>.</summary>
    /// <param name="line">The line.</param>
    /// <param name="names">All names that are possible.</param>
    /// <param name="after">A sign that ends the name, for example = in <c>name=off</c>.</param>
    public static List<string> Split(string line, IEnumerable<string> names, char? after = null)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int commas = 0;
        foreach (string name in names)
        {
            int count = name.AsSpan().Count(',');
            if (count > 0) known.Add(name);
            commas = Math.Max(commas, count);
        }

        return Split(line, commas, one => known.Contains(after is { } sign && one.LastIndexOf(sign) is > 0 and var end ? one[..end].TrimEnd() : one));
    }

    /// <summary>The same with a function that knows the names, which have at most so many commas.</summary>
    public static List<string> Split(string line, int commas, Func<string, bool> isName)
    {
        string[] parts = line.Split(',');
        var found = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length;)
        {
            int more = Math.Min(commas, parts.Length - i - 1);
            string name = string.Join(',', parts, i, more + 1).Trim();
            while (more > 0 && !isName(name)) name = string.Join(',', parts, i, more--).Trim();
            if (name.Length > 0) found.Add(name);
            i += more + 1;
        }

        return found;
    }
}
