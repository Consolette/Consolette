namespace Consolette;

/// <summary>
/// Finds what the user means: "wes 2" finds "eu-west-2", "w1" finds "worker-1" and "mtr" finds "Montréal". Upper case and accents do not
/// matter, several words can stand in any order, and letters may be left out.
/// </summary>
internal static class Fuzzy
{
    /// <summary>The letters below the accents for U+00E0 to U+00FF and U+0100 to U+017F.</summary>
    private const string Latin = "aaaaaaaceeeeiiiidnooooo÷ouuuuyty";
    private const string LatinA = "aaaaaaccccccccddddeeeeeeeeeegggggggghhhhiiiiiiiiiiiijjkkkllllllllllnnnnnnnnnoooooooorrrrrrssssssssttttttuuuuuuuuuuuuwwyyyzzzzzzs";

    /// <summary>Lower case without accents. One character always becomes one character, so places stay the same.</summary>
    public static string Fold(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (int i = 0; i < span.Length; i++)
        {
            char c = char.ToLowerInvariant(source[i]);
            span[i] = c switch
            {
                >= '\u00e0' and <= '\u00ff' => Latin[c - 0xe0],
                >= '\u0100' and <= '\u017f' => LatinA[c - 0x100],
                _ => c,
            };
        }
    });

    /// <summary>
    /// Looks for every word of the query in the text. Both are folded. Returns the points, smaller is better, or -1.
    /// The places of the matching letters go into <paramref name="places"/> when it is not null.
    /// </summary>
    public static int Match(string text, string[] words, List<int>? places)
    {
        int points = 0;
        foreach (string word in words)
        {
            int found = Word(text, word, places);
            if (found < 0) return -1;
            points += found;
        }

        return points;
    }

    private static int Word(string text, string word, List<int>? places)
    {
        // The word as it is: best at the start of the text, then at the start of a word, then anywhere.
        int best = -1, points = int.MaxValue;
        for (int at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
        {
            int here = at == 0 ? 0 : StartsWord(text, at) ? 10 : 30;
            if (here < points) (best, points) = (at, here);
            if (here <= 10) break;
        }

        if (best >= 0)
        {
            places?.AddRange(Enumerable.Range(best, word.Length));
            return points + Math.Min(9, text.Length / 10);
        }

        // Its letters with others between them. One or two letters would be found nearly everywhere, so there every
        // letter has to start a word: "w1" finds "worker-1".
        if (word.Length < 2) return -1;
        bool starts = word.Length == 2;
        int next = 0, gaps = 0, before = -1;
        int start = places?.Count ?? 0;
        foreach (char c in word)
        {
            int at = text.IndexOf(c, next);
            while (starts && at >= 0 && !StartsWord(text, at)) at = text.IndexOf(c, at + 1);
            if (at < 0)
            {
                places?.RemoveRange(start, places.Count - start);
                return -1;
            }

            if (before >= 0 && at != before + 1) gaps++;
            places?.Add(at);
            (before, next) = (at, at + 1);
        }

        return 100 + gaps * 10;
    }

    private static bool StartsWord(string text, int at) => at == 0 || !char.IsLetterOrDigit(text[at - 1]);
}
