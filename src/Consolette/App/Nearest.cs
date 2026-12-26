namespace Consolette;

/// <summary>Finds what somebody probably wanted to type.</summary>
internal static class Nearest
{
    /// <summary>The name that is nearest to the typed one, or null when none is near.</summary>
    public static string? To(string typed, IEnumerable<string> names) =>
        names.Select(name => (Name: name, Steps: Distance(typed.ToLowerInvariant(), name.ToLowerInvariant())))
            .Where(x => x.Steps <= Math.Min(typed.Length, x.Name.Length) switch { >= 4 => 2, >= 2 => 1, _ => 0 } || (typed.Length > 1 && x.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.Steps).Select(x => x.Name).FirstOrDefault();

    /// <summary>" Did you mean --style?", or nothing.</summary>
    public static string Hint(string typed, IEnumerable<string> names, string before = "") => To(typed, names) is { } best ? " " + Said($"Did you mean {before + best}?") : string.Empty;

    // Changed, missing, added and swapped letters count one each.
    private static int Distance(string a, string b)
    {
        var steps = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) steps[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) steps[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int best = Math.Min(Math.Min(steps[i - 1, j], steps[i, j - 1]) + 1, steps[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) best = Math.Min(best, steps[i - 2, j - 2] + 1);
                steps[i, j] = best;
            }
        }

        return steps[a.Length, b.Length];
    }
}
