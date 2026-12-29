namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// The pictures of a film are nearly the same, so a page holds the first one, and of every later one only what is new.
/// <c>data-same="5 12"</c> says that the first five and the last twelve parts are those of the picture before it. site.js
/// puts them together when the page opens.
/// </summary>
internal static class FilmText
{
    private const string Start = "<pre class=\"term\">", End = "</pre></div>";

    /// <summary>The boxes of a <see cref="Cut"/> as the page holds them.</summary>
    public static IEnumerable<string> Short(IEnumerable<string> boxes)
    {
        var before = new Dictionary<string, List<string>>(); // the parts of the last picture, for every group of themes
        foreach (string box in boxes)
        {
            int start = box.IndexOf(Start, StringComparison.Ordinal);
            string tag = box[..start], themes = tag[..tag.IndexOf(" data-frame=", StringComparison.Ordinal)];
            string pre = box[(start + Start.Length)..^End.Length];
            List<string> parts = Parts(pre.StartsWith('\n') ? pre[1..] : pre); // see below: the browser does not count it either
            string text = box;
            if (before.TryGetValue(themes, out List<string>? old))
            {
                int first = 0, last = 0, most = Math.Min(old.Count, parts.Count);
                while (first < most && old[first] == parts[first]) first++;
                while (last < most - first && old[^(last + 1)] == parts[^(last + 1)]) last++;
                string rest = string.Concat(parts[first..^last]);
                // A browser leaves out a line break at the beginning of a pre, so it gets one more.
                string made = tag.Replace(" hidden ", $" hidden data-same=\"{first} {last}\" ", StringComparison.Ordinal) + Start + (rest.StartsWith('\n') ? "\n" : "") + rest + End;
                if (made.Length < box.Length) text = made;
            }

            before[themes] = parts;
            yield return text;
        }
    }

    /// <summary>The outer tags and the texts between them, as a browser counts the nodes of the pre.</summary>
    internal static List<string> Parts(string html)
    {
        var parts = new List<string>();
        int start = 0, depth = 0;
        for (int i = 0; i < html.Length;)
        {
            if (html[i] != '<')
            {
                i = html.IndexOf('<', i) is >= 0 and int next ? next : html.Length;
                if (depth == 0) Cut(i);
                continue;
            }

            bool closes = html[i + 1] == '/';
            depth += closes ? -1 : 1;
            i = html.IndexOf('>', i) + 1;
            if (depth == 0) Cut(i);
        }

        return parts;

        void Cut(int end)
        {
            parts.Add(html[start..end]);
            start = end;
        }
    }
}
