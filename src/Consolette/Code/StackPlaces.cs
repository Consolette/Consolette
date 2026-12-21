namespace Consolette;

/// <summary>One row for a stack trace: a line of it, or a note about lines that are left out.</summary>
internal readonly record struct StackPlace(StackLine Line, string? Note, int Lines);

/// <summary>
/// Chooses what a person sees of a stack trace: the lines of the own code. Lines of .NET and hidden ones become a note that counts
/// them, and so do lines that repeat. How <see cref="UI.App"/> came to the command says nothing about the error.
/// </summary>
internal sealed class StackPlaces(string dots, bool full, IReadOnlyList<string> hidden)
{
    private const int Most = 40, First = 30; // the error is at the start, the way into the program at the end

    /// <summary>True for a line that says little.</summary>
    public bool IsQuiet(StackLine line)
    {
        if (!line.IsOwn || hidden.Count == 0) return !line.IsOwn;
        string name = line.Space.Length > 0 ? $"{line.Space}.{line.Type}" : line.Type;
        foreach (string start in hidden)
        {
            if (name.StartsWith(start, StringComparison.Ordinal) && (name.Length == start.Length || name[start.Length] is '.' or '<')) return true;
        }

        return false;
    }

    /// <summary>The rows, from the error back to the start of the program, or the other way round.</summary>
    public List<StackPlace> Choose(List<StackGroup> groups, bool fromStart = false)
    {
        var chosen = new List<StackPlace>();
        int left = 0, foreign = 0; // left out since the last shown line, and how many of them are not of .NET
        int help = fromStart || groups.Exists(group => group.Lines.Exists(line => !IsQuiet(line))) ? 0 : 3; // without own lines the first ones help
        for (int g = 0; g < groups.Count; g++)
        {
            (List<StackLine> lines, int again) = groups[fromStart ? groups.Count - 1 - g : g];
            int shown = 0, quiet = 0, strange = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                StackLine line = lines[fromStart ? lines.Count - 1 - i : i];
                if (full || (!line.IsRunner && (!IsQuiet(line) || help-- > 0)))
                {
                    Fold();
                    chosen.Add(new StackPlace(line, null, 1));
                    shown++;
                }
                else if (!line.IsRunner)
                {
                    quiet++;
                    if (!line.IsFramework) strange++;
                    if (again > 0) continue;
                    left++;
                    if (!line.IsFramework) foreign++;
                }
            }

            if (again == 0) continue;
            if (shown == 0)
            {
                left += quiet * (again + 1);
                foreign += strange;
                continue;
            }

            string round = shown == 1 ? "this line" : $"these {shown} lines", others = quiet == 0 ? string.Empty : $" and {quiet} {(strange > 0 ? "hidden" : "of .NET")}";
            chosen.Add(new StackPlace(default, $"{dots} {round}{others} {Count(again)} more times", (shown + quiet) * again));
        }

        Fold();
        if (!full && chosen.Count > Most) Shorten(chosen);
        return chosen;

        void Fold()
        {
            if (left > 0) chosen.Add(new StackPlace(default, $"{dots} {Count(left)} {(chosen.Count > 0 && !fromStart ? "more" : foreign > 0 ? "hidden" : "of .NET")}", left));
            left = foreign = 0;
        }
    }

    private void Shorten(List<StackPlace> chosen)
    {
        int cut = chosen.Count - Most, lines = 0;
        for (int i = First; i < First + cut; i++) lines += chosen[i].Lines;
        chosen.RemoveRange(First, cut);
        chosen.Insert(First, new StackPlace(default, $"{dots} {Count(lines)} more", lines));
    }

    private static string Count(int number) => number.ToString("N0", UI.Culture);
}
