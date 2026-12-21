using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// Lines of a stack trace that follow each other, and how many times more the same lines come. A method that calls itself
/// without an end fills a trace with 100,000 lines and more, but only a few of them are different.
/// </summary>
internal readonly record struct StackGroup(List<StackLine> Lines, int Again)
{
    private const int Longest = 40; // lines in one round of a recursion
    private const int Least = 3; // two equal rounds are still easy to read

    /// <summary>Reads a stack trace. What cannot be understood is kept as it is.</summary>
    public static List<StackGroup> Read(string? trace)
    {
        // Every text gets a number: each one is understood only once, and numbers are compared quickly.
        var known = new List<StackLine>();
        var order = new List<int>();
        var numbers = new Dictionary<string, int>();
        var byText = numbers.GetAlternateLookup<ReadOnlySpan<char>>();
        ReadOnlySpan<char> text = trace;
        foreach (Range part in text.Split('\n'))
        {
            ReadOnlySpan<char> line = text[part].Trim();
            if (line.IsEmpty || line.StartsWith("---")) continue;
            if (!byText.TryGetValue(line, out int number))
            {
                number = known.Count;
                known.Add(StackLine.Parse(CodeText.Clean(line.ToString()).Replace('\n', ' ')));
                byText[line] = number;
            }

            order.Add(number);
        }

        return Group(CollectionsMarshal.AsSpan(order), known);
    }

    private static List<StackGroup> Group(ReadOnlySpan<int> order, List<StackLine> known)
    {
        var groups = new List<StackGroup>();
        var single = new List<StackLine>();
        while (order.Length > 0)
        {
            (int length, int times) = Round(order);
            if (times == 1)
            {
                single.Add(known[order[0]]);
                order = order[1..];
                continue;
            }

            if (single.Count > 0) groups.Add(new StackGroup(single, 0));
            single = [];
            var round = new List<StackLine>(length);
            foreach (int number in order[..length]) round.Add(known[number]);
            groups.Add(new StackGroup(round, times - 1));
            order = order[(length * times)..];
        }

        if (single.Count > 0) groups.Add(new StackGroup(single, 0));
        return groups;
    }

    /// <summary>How many lines at the start belong together, and how many times they stand there.</summary>
    private static (int Length, int Times) Round(ReadOnlySpan<int> order)
    {
        for (int length = 1; length <= Longest && length * Least <= order.Length; length++)
        {
            if (order[length] != order[0]) continue;
            int times = order.CommonPrefixLength(order[length..]) / length + 1;
            if (times >= Least) return (length, times);
        }

        return (1, 1);
    }
}
