using System.Globalization;

namespace Consolette;

/// <summary>Reads the text that <c>git diff</c> writes.</summary>
internal static class PatchText
{
    public static List<DiffLine> Read(string patch)
    {
        var lines = new List<DiffLine>();
        int old = 0, now = 0, leftOld = 0, leftNew = 0; // the next numbers, and how many lines of this part follow
        bool files = false;
        string before = string.Empty;
        foreach (string line in CodeText.Lines(patch))
        {
            if ((leftOld > 0 || leftNew > 0) && (line.Length == 0 || line[0] is ' ' or '+' or '-' or '\\'))
            {
                string text = line.Length > 0 ? line[1..] : line;
                char sign = line.Length > 0 ? line[0] : ' ';
                if (sign == '\\') continue; // "\ No newline at end of file"
                if (sign != '+') leftOld--;
                if (sign != '-') leftNew--;
                lines.Add(sign switch
                {
                    '+' => new DiffLine(Change.Added, 0, now++, text),
                    '-' => new DiffLine(Change.Removed, old++, 0, text),
                    _ => new DiffLine(Change.Same, old++, now++, text),
                });
                continue;
            }

            if (Part(line) is { } part)
            {
                int hidden = lines.Count == 0 || lines[^1].Change == Change.File ? part.New - 1 : part.New - now;
                lines.Add(new DiffLine(Change.Gap, 0, Math.Max(0, hidden), part.Text));
                (old, leftOld, now, leftNew) = (part.Old, part.OldCount, part.New, part.NewCount);
            }
            else if (line.StartsWith("--- ", StringComparison.Ordinal)) before = Name(line[4..]);
            else if (line.StartsWith("+++ ", StringComparison.Ordinal))
            {
                string after = Name(line[4..]);
                string name = after == "/dev/null" ? before + " (deleted)" : before == "/dev/null" ? after + " (new)" : before == after || before.Length == 0 ? after : $"{before} → {after}";
                lines.Add(new DiffLine(Change.File, 0, 0, name));
                files = true;
            }
            else if (line.StartsWith("Binary files ", StringComparison.Ordinal)) lines.Add(new DiffLine(Change.File, 0, 0, line));
        }

        Words(lines);
        // One file without a name needs no heading.
        if (!files) lines.RemoveAll(line => line.Change == Change.File && line.Text.Length == 0);
        return lines;
    }

    /// <summary>Marks the changed words in every block.</summary>
    private static void Words(List<DiffLine> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Change != Change.Removed) continue;
            int removed = 0, added = 0;
            while (i + removed < lines.Count && lines[i + removed].Change == Change.Removed) removed++;
            while (i + removed + added < lines.Count && lines[i + removed + added].Change == Change.Added) added++;
            TextDiff.MarkWords(lines, i, removed, added);
            i += removed + added - 1;
        }
    }

    /// <summary>The name of a file without "a/", "b/" and the time behind it.</summary>
    private static string Name(string text)
    {
        int tab = text.IndexOf("    ", StringComparison.Ordinal); // the time stood behind a tab
        if (tab > 0) text = text[..tab];
        text = text.TrimEnd();
        return text.StartsWith("a/", StringComparison.Ordinal) || text.StartsWith("b/", StringComparison.Ordinal) ? text[2..] : text;
    }

    /// <summary>Reads "@@ -11,3 +11,4 @@ name", or null.</summary>
    private static (int Old, int OldCount, int New, int NewCount, string Text)? Part(string line)
    {
        if (!line.StartsWith("@@ -", StringComparison.Ordinal)) return null;
        int end = line.IndexOf(" @@", 4, StringComparison.Ordinal), plus = line.IndexOf(" +", 4, StringComparison.Ordinal);
        if (end < 0 || plus < 0 || plus > end) return null;
        if (!Numbers(line.AsSpan(4, plus - 4), out int old, out int oldCount) || !Numbers(line.AsSpan(plus + 2, end - plus - 2), out int now, out int newCount)) return null;
        return (old, oldCount, now, newCount, line[(end + 3)..].Trim());
    }

    private static bool Numbers(ReadOnlySpan<char> text, out int start, out int count)
    {
        count = 1;
        int comma = text.IndexOf(',');
        return int.TryParse(comma < 0 ? text : text[..comma], NumberStyles.None, CultureInfo.InvariantCulture, out start)
            && (comma < 0 || int.TryParse(text[(comma + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out count));
    }
}
