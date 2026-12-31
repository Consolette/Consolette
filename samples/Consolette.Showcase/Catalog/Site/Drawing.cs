using System.Net;
using System.Text;
using Consolette.Playground;
using Consolette.Rendering;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>One run of the HTML that the library writes: the text and its style. An empty color is the usual one.</summary>
internal readonly record struct Run(string Text, string Front, string Back, string Effects, string Link);

/// <summary>A picture in one theme, read from the HTML of <see cref="ScreenText.Html"/>.</summary>
/// <param name="Theme">The number of the theme in <see cref="ThemeNames.All"/>, or -1 for another one.</param>
/// <param name="Page">The color of the ground.</param>
/// <param name="Front">The usual color of the text.</param>
/// <param name="Runs">The text from its beginning to its end. A line break is a character like any other.</param>
internal sealed record Drawing(int Theme, string Page, string Front, List<Run> Runs)
{
    /// <summary>A photo has more colors than this, a component never.</summary>
    private const int ManyColors = 64;

    /// <summary>The same in two themes when only the colors are different.</summary>
    public string Shape => WordsWith(run => $"\u0001{run.Effects}\u0002{run.Link}\u0003");

    /// <summary>The same in two themes when only the colors, the weight and the lines of the letters are different.</summary>
    public string Letters => WordsWith(run => $"\u0002{run.Link}\u0003");

    private string WordsWith(Func<Run, string> look)
    {
        var words = new StringBuilder();
        string last = "";
        foreach (Run run in Runs)
        {
            string now = look(run);
            if (now != last) words.Append(last = now);
            words.Append(run.Text);
        }

        return words.ToString();
    }

    /// <summary>
    /// Cuts the runs of all themes at the same places: every part has one style per theme. Blocks of one kind are a part of their own,
    /// see <see cref="HtmlCells.Blocks"/>.
    /// </summary>
    public static IEnumerable<Run[]> Parts(IReadOnlyList<Drawing> drawings)
    {
        int[] run = new int[drawings.Count], offset = new int[drawings.Count];
        while (run[0] < drawings[0].Runs.Count)
        {
            int length = int.MaxValue;
            for (int i = 0; i < run.Length; i++) length = Math.Min(length, drawings[i].Runs[run[i]].Text.Length - offset[i]);
            ReadOnlySpan<char> text = drawings[0].Runs[run[0]].Text.AsSpan(offset[0], length);
            int same = HtmlCells.Blocks.Contains(text[0]) ? text.IndexOfAnyExcept(text[0]) : text.IndexOfAny(HtmlCells.Blocks);
            if (same > 0) length = same;
            string shown = drawings[0].Runs[run[0]].Text.Substring(offset[0], length);
            var part = new Run[drawings.Count];
            for (int i = 0; i < part.Length; i++)
            {
                Run whole = drawings[i].Runs[run[i]];
                part[i] = whole with { Text = shown };
                offset[i] += length;
                if (offset[i] == whole.Text.Length) (run[i], offset[i]) = (run[i] + 1, 0);
            }

            yield return part;
        }
    }

    /// <summary>Reads the HTML of <see cref="ScreenText.Html"/>: one pre, in it runs of text, span and links.</summary>
    /// <param name="theme">The number of the theme.</param>
    /// <param name="html">The HTML.</param>
    /// <param name="isExact">True keeps every color also when there are very many.</param>
    public static Drawing Read(int theme, string html, bool isExact = false)
    {
        int at = html.IndexOf('>') + 1;
        string page = Property(html[..at], "background"), front = Property(html[..at], "color");
        var runs = new List<Run>();
        var styles = new Dictionary<string, Run> { [""] = new Run("", "", "", "", "") };
        string link = "", style = "";
        while (at < html.Length)
        {
            if (html[at] == '<')
            {
                int end = html.IndexOf('>', at) + 1;
                string tag = html[at..end];
                if (tag.StartsWith("<a ", StringComparison.Ordinal)) link = Attribute(tag, "href") is var to && IsForEverybody(to) ? to : "";
                else if (tag == "</a>") link = "";
                else if (tag.StartsWith("<span", StringComparison.Ordinal)) style = Attribute(tag, "style");
                else if (tag == "</span>") style = "";
                at = end;
                continue;
            }

            int next = html.IndexOf('<', at);
            if (!styles.TryGetValue(style, out Run look))
            {
                string effects = string.Concat(style.Split(';', StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => !p.StartsWith("color:", StringComparison.Ordinal) && !p.StartsWith("background:", StringComparison.Ordinal)).Select(p => p + ";"));
                styles[style] = look = new Run("", Property(style, "color"), Property(style, "background"), effects, "");
            }

            runs.Add(look with { Text = WebUtility.HtmlDecode(html[at..next]), Link = link });
            at = next;
        }

        return new Drawing(theme, page, front, !isExact && styles.Values.Select(r => r.Front).Concat(styles.Values.Select(r => r.Back)).Distinct().Count() > ManyColors ? Fewer(runs) : runs);
    }

    /// <summary>False for a program that is a page on a computer of its own, as in the examples of <c>UI.Serve</c>. Nobody who reads the site can open that.</summary>
    private static bool IsForEverybody(string address) => !address.StartsWith("http:", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A photo has hundreds of colors that differ by one step, and each would be a rule that every page loads.
    /// Steps of eight look the same, and equal neighbors become one run.
    /// </summary>
    private static List<Run> Fewer(List<Run> runs)
    {
        var fewer = new List<Run>();
        foreach (Run run in runs)
        {
            Run next = run with { Front = Step(run.Front), Back = Step(run.Back) };
            if (fewer.Count > 0 && fewer[^1] with { Text = next.Text } == next) fewer[^1] = next with { Text = fewer[^1].Text + next.Text };
            else fewer.Add(next);
        }

        return fewer;

        static string Step(string color)
        {
            if (color.Length != 7 || color[0] != '#') return color;
            int[] parts = [.. Enumerable.Range(0, 3).Select(i => Math.Min(255, (Convert.ToInt32(color.Substring(1 + 2 * i, 2), 16) + 4) / 8 * 8))];
            return $"#{parts[0]:x2}{parts[1]:x2}{parts[2]:x2}";
        }
    }

    private static string Attribute(string tag, string name)
    {
        int start = tag.IndexOf(name + "=\"", StringComparison.Ordinal);
        if (start < 0) return "";
        start += name.Length + 2;
        return tag[start..tag.IndexOf('"', start)];
    }

    /// <summary>The value of a property in a style, or an empty text.</summary>
    public static string Property(string css, string name)
    {
        foreach (string part in css.Split(';', '"'))
            if (part.StartsWith(name + ":", StringComparison.Ordinal)) return part[(name.Length + 1)..];
        return "";
    }
}
