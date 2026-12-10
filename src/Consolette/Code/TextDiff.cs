using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>What happened to a line.</summary>
internal enum Change : byte { Same, Removed, Added, Gap, File }

/// <summary>One line of a comparison, with its number in the old and in the new text (0: it is not there).</summary>
internal readonly record struct DiffLine(Change Change, int Old, int New, string Text, List<(int From, int To)>? Marks = null);

/// <summary>
/// Finds what changed between two texts. Lines that stand exactly once in both texts are matched first, because that is
/// how people read a change; between them the shortest way is searched (Myers). Very different texts end early.
/// </summary>
internal static class TextDiff
{
    private const int LongestWay = 1200;

    /// <summary>The changes between the lines of two texts, with the changed words of every line.</summary>
    public static List<DiffLine> Lines(string[] old, string[] now)
    {
        List<(int Old, int New)> same = Match(old, now);
        var lines = new List<DiffLine>(Math.Max(old.Length, now.Length));
        int a = 0, b = 0;
        foreach ((int nextA, int nextB) in same)
        {
            Block(lines, old, now, a, nextA, b, nextB);
            lines.Add(new DiffLine(Change.Same, nextA + 1, nextB + 1, now[nextB]));
            (a, b) = (nextA + 1, nextB + 1);
        }

        Block(lines, old, now, a, old.Length, b, now.Length);
        return lines;
    }

    /// <summary>Lines that were replaced: first the old ones, then the new ones.</summary>
    private static void Block(List<DiffLine> lines, string[] old, string[] now, int a, int endA, int b, int endB)
    {
        int first = lines.Count;
        for (int i = a; i < endA; i++) lines.Add(new DiffLine(Change.Removed, i + 1, 0, old[i]));
        for (int i = b; i < endB; i++) lines.Add(new DiffLine(Change.Added, 0, i + 1, now[i]));
        MarkWords(lines, first, endA - a, endB - b);
    }

    /// <summary>Marks the changed words in a block of removed lines that is followed by added lines.</summary>
    public static void MarkWords(List<DiffLine> lines, int first, int removed, int added)
    {
        foreach ((int a, int b) in Pairs(lines, first, removed, added))
        {
            DiffLine before = lines[first + a], after = lines[first + removed + b];
            (List<(int, int)> old, List<(int, int)> now) = Words(before.Text, after.Text);
            lines[first + a] = before with { Marks = old };
            lines[first + removed + b] = after with { Marks = now };
        }
    }

    /// <summary>Finds out which removed line became which added line. Lines that have little in common are no pair.</summary>
    public static List<(int Removed, int Added)> Pairs(List<DiffLine> lines, int first, int removed, int added)
    {
        var pairs = new List<(int, int)>();
        if (removed == 0 || added == 0) return pairs;
        if ((long)removed * added > 2500)
        {
            for (int i = 0; i < Math.Min(removed, added); i++)
                if (Likeness(lines[first + i].Text, lines[first + removed + i].Text) >= 0.4) pairs.Add((i, i));
            return pairs;
        }

        // The best sum of likeness over all pairs that keep the order.
        var best = new double[removed + 1, added + 1];
        var like = new double[removed, added];
        for (int a = removed - 1; a >= 0; a--)
        {
            for (int b = added - 1; b >= 0; b--)
            {
                double own = Likeness(lines[first + a].Text, lines[first + removed + b].Text);
                like[a, b] = own >= 0.4 ? own : -1;
                best[a, b] = Math.Max(Math.Max(best[a + 1, b], best[a, b + 1]), like[a, b] + best[a + 1, b + 1]);
            }
        }

        for (int a = 0, b = 0; a < removed && b < added;)
        {
            if (like[a, b] > 0 && best[a, b] <= like[a, b] + best[a + 1, b + 1]) pairs.Add((a++, b++));
            else if (best[a, b] <= best[a + 1, b]) a++;
            else b++;
        }

        return pairs;
    }

    /// <summary>How much two lines have in common, from 0 to 1. It counts pairs of letters and does not look at spaces.</summary>
    private static double Likeness(string one, string other)
    {
        if (one == other) return 1;
        Span<sbyte> counts = stackalloc sbyte[256];
        counts.Clear();
        int total = 0, same = 0;
        Count(one, counts, 1);
        foreach ((char left, char right) in PairsOf(other))
        {
            total++;
            ref sbyte count = ref counts[Slot(left, right)];
            if (count <= 0) continue;
            count--;
            same++;
        }

        foreach (var _ in PairsOf(one)) total++;
        return total == 0 ? 0 : 2.0 * same / total;

        static int Slot(char left, char right) => (left * 31 + right) & 255;

        static void Count(string text, Span<sbyte> counts, sbyte by)
        {
            foreach ((char left, char right) in PairsOf(text))
                if (counts[Slot(left, right)] < sbyte.MaxValue) counts[Slot(left, right)] += by;
        }
    }

    private static LetterPairs PairsOf(string text) => new(text);

    private ref struct LetterPairs(string text)
    {
        private int _at = -1;
        private char _left = '\0';

        public readonly LetterPairs GetEnumerator() => this;

        public (char, char) Current { get; private set; }

        public bool MoveNext()
        {
            while (++_at < text.Length)
            {
                char c = text[_at];
                if (c == ' ') continue;
                Current = (_left, c);
                _left = c;
                return true;
            }

            return false;
        }
    }

    // ------------------------------------------------------------------ words

    /// <summary>Both lines in one: the words that are the same, that were taken out and that are new.</summary>
    public static List<(Change Change, string Text)> Merge(string old, string now)
    {
        List<(int From, int To)> a = Split(old), b = Split(now);
        var parts = new List<(Change, string)>();
        int nextA = 0, nextB = 0;
        foreach ((int sameA, int sameB) in Match([.. a.Select(word => old[word.From..word.To])], [.. b.Select(word => now[word.From..word.To])]))
        {
            Changed(sameA, sameB);
            parts.Add((Change.Same, old[a[sameA].From..a[sameA].To]));
            (nextA, nextB) = (sameA + 1, sameB + 1);
        }

        Changed(a.Count, b.Count);
        return parts;

        void Changed(int endA, int endB)
        {
            if (nextA < endA) parts.Add((Change.Removed, old[a[nextA].From..a[endA - 1].To]));
            if (nextB < endB) parts.Add((Change.Added, now[b[nextB].From..b[endB - 1].To]));
        }
    }

    /// <summary>The places of the words that are only in one of the two lines.</summary>
    private static (List<(int, int)> Old, List<(int, int)> New) Words(string old, string now)
    {
        List<(int From, int To)> a = Split(old), b = Split(now);
        string[] first = [.. a.Select(word => old[word.From..word.To])], second = [.. b.Select(word => now[word.From..word.To])];
        List<(int Old, int New)> same = Match(first, second);
        return (Missing(a, same.Select(s => s.Old), old), Missing(b, same.Select(s => s.New), now));
    }

    private static List<(int From, int To)> Split(string line)
    {
        var words = new List<(int, int)>();
        for (int i = 0; i < line.Length;)
        {
            int start = i;
            if (char.IsLetterOrDigit(line[i]) || line[i] == '_')
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
            else if (line[i] == ' ')
                while (i < line.Length && line[i] == ' ') i++;
            else i += CharacterWidth.NextCluster(line.AsSpan(i), out _);
            words.Add((start, i));
        }

        return words;
    }

    /// <summary>The words that have no partner. Neighbours, also over a space, become one place.</summary>
    private static List<(int, int)> Missing(List<(int From, int To)> words, IEnumerable<int> matched, string line)
    {
        var known = matched.ToHashSet();
        var marks = new List<(int From, int To)>();
        for (int i = 0; i < words.Count; i++)
        {
            if (known.Contains(i)) continue;
            (int from, int to) = words[i];
            if (marks.Count > 0 && string.IsNullOrWhiteSpace(line[marks[^1].To..from])) marks[^1] = (marks[^1].From, to);
            else marks.Add((from, to));
        }

        // Spaces at the ends of a mark look like a mistake, unless only spaces changed.
        for (int i = 0; i < marks.Count; i++)
        {
            (int from, int to) = marks[i];
            if (string.IsNullOrWhiteSpace(line[from..to])) continue;
            while (line[from] == ' ') from++;
            while (line[to - 1] == ' ') to--;
            marks[i] = (from, to);
        }

        return marks;
    }

    // ------------------------------------------------------------------ the search

    /// <summary>The places of the parts that both lists have, in order.</summary>
    public static List<(int Old, int New)> Match(string[] old, string[] now)
    {
        // Numbers are faster to compare than texts.
        var ids = new Dictionary<string, int>(old.Length + now.Length, StringComparer.Ordinal);
        int[] Numbers(string[] texts)
        {
            var numbers = new int[texts.Length];
            for (int i = 0; i < texts.Length; i++)
            {
                ref int id = ref CollectionsMarshal.GetValueRefOrAddDefault(ids, texts[i], out bool known);
                if (!known) id = ids.Count;
                numbers[i] = id;
            }

            return numbers;
        }

        var found = new List<(int, int)>();
        Search(Numbers(old), 0, old.Length, Numbers(now), 0, now.Length, found, 0);
        return found;
    }

    private static void Search(int[] a, int fromA, int toA, int[] b, int fromB, int toB, List<(int, int)> found, int depth)
    {
        while (fromA < toA && fromB < toB && a[fromA] == b[fromB]) found.Add((fromA++, fromB++));
        int tail = 0;
        while (fromA < toA && fromB < toB && a[toA - 1] == b[toB - 1])
        {
            toA--;
            toB--;
            tail++;
        }

        if (fromA < toA && fromB < toB)
        {
            List<(int A, int B)> anchors = depth < 40 ? Anchors(a, fromA, toA, b, fromB, toB) : [];
            if (anchors.Count == 0) Myers(a, fromA, toA, b, fromB, toB, found);
            else
            {
                foreach ((int nextA, int nextB) in anchors)
                {
                    if (nextA < fromA || nextB < fromB) continue;
                    Search(a, fromA, nextA, b, fromB, nextB, found, depth + 1);
                    found.Add((nextA, nextB));
                    (fromA, fromB) = (nextA + 1, nextB + 1);
                }

                Search(a, fromA, toA, b, fromB, toB, found, depth + 1);
            }
        }

        for (int i = 0; i < tail; i++) found.Add((toA + i, toB + i));
    }

    /// <summary>The longest row of parts in the same order that stand exactly once in each list.</summary>
    private static List<(int A, int B)> Anchors(int[] a, int fromA, int toA, int[] b, int fromB, int toB)
    {
        var places = new Dictionary<int, (int A, int CountA, int B, int CountB)>();
        for (int i = fromA; i < toA; i++)
        {
            ref var place = ref CollectionsMarshal.GetValueRefOrAddDefault(places, a[i], out _);
            place = (i, place.CountA + 1, place.B, place.CountB);
        }

        for (int i = fromB; i < toB; i++)
        {
            ref var place = ref CollectionsMarshal.GetValueRefOrNullRef(places, b[i]);
            if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref place)) place = (place.A, place.CountA, i, place.CountB + 1);
        }

        List<(int A, int B)> once = [.. places.Values.Where(p => p.CountA == 1 && p.CountB == 1).Select(p => (p.A, p.B)).OrderBy(p => p.A)];
        if (once.Count < 2) return once;

        // Patience: every pile keeps its smallest last place, and every entry knows the one before it.
        var piles = new List<int>();
        var before = new int[once.Count];
        for (int i = 0; i < once.Count; i++)
        {
            int low = 0, high = piles.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (once[piles[middle]].B < once[i].B) low = middle + 1;
                else high = middle;
            }

            before[i] = low > 0 ? piles[low - 1] : -1;
            if (low == piles.Count) piles.Add(i);
            else piles[low] = i;
        }

        var longest = new List<(int, int)>(piles.Count);
        for (int i = piles[^1]; i >= 0; i = before[i]) longest.Add(once[i]);
        longest.Reverse();
        return longest;
    }

    /// <summary>The shortest list of changes. When it would be very long, nothing is matched.</summary>
    private static void Myers(int[] a, int fromA, int toA, int[] b, int fromB, int toB, List<(int, int)> found)
    {
        int n = toA - fromA, m = toB - fromB, limit = Math.Min(n + m, LongestWay);
        var reach = new int[2 * limit + 3];
        int middle = limit + 1;
        var steps = new List<int[]>();
        for (int d = 0; d <= limit; d++)
        {
            for (int k = -d; k <= d; k += 2)
            {
                int x = k == -d || (k != d && reach[middle + k - 1] < reach[middle + k + 1]) ? reach[middle + k + 1] : reach[middle + k - 1] + 1;
                int y = x - k;
                while (x < n && y < m && a[fromA + x] == b[fromB + y])
                {
                    x++;
                    y++;
                }

                reach[middle + k] = x;
                if (x < n || y < m) continue;
                Back(steps, d, n, m, fromA, fromB, found);
                return;
            }

            steps.Add(reach.AsSpan(middle - d - 1, 2 * d + 3).ToArray()); // the places from -d-1 to d+1
        }
    }

    /// <summary>Goes the way back and collects the parts that are the same.</summary>
    private static void Back(List<int[]> steps, int d, int x, int y, int fromA, int fromB, List<(int, int)> found)
    {
        int first = found.Count;
        for (; d > 0; d--)
        {
            int[] reach = steps[d - 1];
            int At(int k) => k + d >= 0 && k + d < reach.Length ? reach[k + d] : 0;
            int k = x - y;
            int from = k == -d || (k != d && At(k - 1) < At(k + 1)) ? k + 1 : k - 1;
            int oldX = At(from), oldY = oldX - from;
            int start = from == k + 1 ? oldX : oldX + 1; // the step was one line down or one to the right
            while (x > start) found.Add((fromA + --x, fromB + --y));
            (x, y) = (oldX, oldY);
        }

        while (x > 0 && y > 0) found.Add((fromA + --x, fromB + --y));
        found.Reverse(first, found.Count - first);
    }
}
