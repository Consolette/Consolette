using System.Text;
using System.Text.RegularExpressions;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// A small Markdown reader for the pages of this website: headings, paragraphs, lists, tables, quotes, code and
/// links. HTML in the text is shown as text and never becomes a part of the page.
/// </summary>
internal static partial class SiteMarkdown
{
    /// <summary>A file as a page. Lines such as "title: Shells" between two "---" at the top are optional.</summary>
    /// <param name="Title">From "title:", or the first heading, or the name of the file.</param>
    /// <param name="Description">From "description:", or the first paragraph.</param>
    public sealed record Page(string Title, string Description, string Html, IReadOnlyList<(string Id, string Text)> Headings);

    public static Page Read(string name, string text)
    {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        var facts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int end = lines[0].Trim() == "---" ? Array.FindIndex(lines, 1, l => l.Trim() == "---") : -1;
        for (int i = 1; i < end; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon > 0) facts[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim().Trim('"');
        }

        lines = lines[(end + 1)..];
        int top = Array.FindIndex(lines, l => l.Trim().Length > 0);
        string title = facts.GetValueOrDefault("title", "");
        // The first heading is the title of the page, so it is not repeated in the text.
        if (top >= 0 && lines[top].StartsWith("# ", StringComparison.Ordinal))
        {
            if (title.Length == 0) title = Plain(lines[top][2..].Trim());
            lines = lines[(top + 1)..];
        }

        var headings = new List<(string, string)>();
        string html = Html(lines, headings);
        string first = FirstParagraph().Match(html).Groups[1].Value;
        return new Page(title.Length > 0 ? title : name, facts.GetValueOrDefault("description", System.Net.WebUtility.HtmlDecode(Tags().Replace(first, ""))), html, headings);
    }

    /// <summary>The text as HTML.</summary>
    /// <param name="headings">Gets the headings of the text, for the list of the parts of a page.</param>
    public static string Html(string text, List<(string Id, string Text)>? headings = null) => Html(text.ReplaceLineEndings("\n").Split('\n'), headings ?? []);

    private static string Html(IReadOnlyList<string> lines, List<(string Id, string Text)> headings)
    {
        var html = new StringBuilder();
        var paragraph = new List<string>();
        int i = 0;
        while (i < lines.Count)
        {
            string line = lines[i], trimmed = line.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                Flush();
                int indent = line.Length - line.TrimStart().Length;
                var code = new List<string>();
                while (++i < lines.Count && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                    code.Add(lines[i][Math.Min(indent, lines[i].Length - lines[i].TrimStart().Length)..]);
                html.Append(CodeBox(string.Join('\n', code), trimmed[3..].Trim())).Append('\n');
                i++;
            }
            else if (Heading().Match(line) is { Success: true } heading)
            {
                Flush();
                int level = Math.Max(2, heading.Groups[1].Length);
                string words = heading.Groups[2].Value, id = SiteText.Slug(Plain(words));
                for (int n = 2; SiteText.PartNames.Contains(id) || headings.Any(h => h.Id == id); n++) id = $"{SiteText.Slug(Plain(words))}-{n}";
                headings.Add((id, Plain(words)));
                html.Append($"<h{level} id=\"{id}\"><a href=\"#{id}\">{Inline(words)}</a></h{level}>\n");
                i++;
            }
            else if (trimmed.StartsWith('|') && i + 1 < lines.Count && TableLine().IsMatch(lines[i + 1]))
            {
                Flush();
                string[] align = [.. Cells(lines[i + 1]).Select(c => c.EndsWith(':') ? c.StartsWith(':') ? "center" : "right" : "")];
                html.Append("<div class=\"tablebox\" tabindex=\"0\"><table><thead>").Append(TableRow(trimmed, "th", align)).Append("</thead><tbody>");
                for (i += 2; i < lines.Count && lines[i].Trim().StartsWith('|'); i++) html.Append(TableRow(lines[i], "td", align));
                html.Append("</tbody></table></div>\n");
            }
            else if (ListItem().Match(line) is { Success: true } item)
            {
                Flush();
                i = List(html, lines, i, item);
            }
            else if (trimmed.StartsWith('>'))
            {
                Flush();
                var quote = new List<string>();
                for (; i < lines.Count && lines[i].TrimStart().StartsWith('>'); i++) quote.Add(lines[i].TrimStart()[1..].TrimStart());
                html.Append("<blockquote>").Append(Html(quote, headings)).Append("</blockquote>\n");
            }
            else if (trimmed is "---" or "***" or "___")
            {
                Flush();
                html.Append("<hr>\n");
                i++;
            }
            else
            {
                if (trimmed.Length == 0) Flush();
                else paragraph.Add(trimmed);
                i++;
            }
        }

        Flush();
        return html.ToString();

        void Flush()
        {
            if (paragraph.Count > 0) html.Append($"<p>{Inline(string.Join(' ', paragraph))}</p>\n");
            paragraph.Clear();
        }

        // A list ends at a line that is neither an item nor indented. What is indented belongs to the item.
        int List(StringBuilder to, IReadOnlyList<string> all, int start, Match first)
        {
            int indent = first.Groups[1].Length, at = start;
            string tag = char.IsAsciiDigit(first.Groups[2].Value[0]) ? "ol" : "ul";
            to.Append($"<{tag}>");
            while (at < all.Count && ListItem().Match(all[at]) is { Success: true } item && item.Groups[1].Length == indent)
            {
                int inner = item.Groups[3].Index;
                var body = new List<string> { all[at][inner..] };
                for (at++; at < all.Count; at++)
                {
                    string next = all[at];
                    int left = next.Length - next.TrimStart().Length;
                    if (next.Trim().Length == 0)
                    {
                        // An empty line inside of a list: it goes on when the next line is indented or an item.
                        if (at + 1 >= all.Count || (all[at + 1].Length - all[at + 1].TrimStart().Length <= indent && !ListItem().IsMatch(all[at + 1]))) break;
                        body.Add("");
                        continue;
                    }

                    if (left <= indent && (ListItem().IsMatch(next) || body[^1].Length == 0)) break;
                    body.Add(next[Math.Min(left, inner)..]);
                }

                string text = Html(body, headings).Trim();
                // One paragraph alone needs no paragraph.
                if (text.StartsWith("<p>", StringComparison.Ordinal) && text.IndexOf("<p>", 3, StringComparison.Ordinal) < 0)
                    text = text[3..].Replace("</p>", "", StringComparison.Ordinal);
                to.Append($"<li>{text}</li>");
            }

            to.Append($"</{tag}>\n");
            return at;
        }
    }

    /// <summary>Code with a button that copies it. The class "one" says that it has only one line: there the button stands in the middle.</summary>
    /// <param name="name">What is copied, for people who hear the page.</param>
    public static string CodeBox(string code, string language, string name = "") =>
        $"<div class=\"codebox{(code.Trim('\n').Contains('\n') ? "" : " one")}\">{CopyButton(name)}{SiteText.Code(code, language)}</div>";

    /// <param name="name">What is copied, for people who hear the page.</param>
    public static string CopyButton(string name = "") =>
        $"<button type=\"button\" class=\"copybtn\"{(name.Length == 0 ? "" : $" aria-label=\"Copy the code of {SiteText.Escape(name)}\"")}>Copy</button>";

    private static string TableRow(string line, string tag, string[] align) =>
        "<tr>" + string.Concat(Cells(line).Select((c, i) =>
            $"<{tag}{(i < align.Length && align[i].Length > 0 ? $" class=\"{align[i]}\"" : "")}>{Inline(c)}</{tag}>")) + "</tr>";

    public static string[] Cells(string line) =>
        [.. CellBorder().Split(line.Trim().Trim('|')).Select(c => c.Trim().Replace("\\|", "|"))];

    /// <summary>Code, links, bold and italic text in one line.</summary>
    public static string Inline(string text)
    {
        var html = new StringBuilder();
        int at = 0;
        foreach (Match match in Parts().Matches(text))
        {
            html.Append(SiteText.Escape(text[at..match.Index]));
            if (match.Groups["code"].Success) html.Append($"<code>{SiteText.Escape(match.Groups["code"].Value)}</code>");
            else if (match.Groups["bold"].Success) html.Append($"<strong>{Inline(match.Groups["bold"].Value)}</strong>");
            else if (match.Groups["soft"].Success) html.Append($"<em>{Inline(match.Groups["soft"].Value)}</em>");
            else if (match.Groups["url"].Success) html.Append(Link(match.Groups["url"].Value, SiteText.Escape(match.Groups["url"].Value)));
            else html.Append(Link(match.Groups["to"].Value, Inline(match.Groups["label"].Value)));
            at = match.Index + match.Length;
        }

        return html.Append(SiteText.Escape(text[at..])).ToString();
    }

    /// <summary>A link to the web, to a part of the page or to another file. Everything else stays text.</summary>
    private static string Link(string to, string label)
    {
        if (to.Contains(':') && !to.StartsWith("https://", StringComparison.Ordinal) && !to.StartsWith("http://", StringComparison.Ordinal) && !to.StartsWith("mailto:", StringComparison.Ordinal)) return label;
        return $"<a href=\"{SiteText.Escape(to)}\">{label}</a>";
    }

    private static string Plain(string text) => System.Net.WebUtility.HtmlDecode(Tags().Replace(Inline(text), ""));

    [GeneratedRegex(@"^(#{1,6})\s+(.*?)\s*#*$")] private static partial Regex Heading();
    [GeneratedRegex(@"^\s*\|?[\s:|-]*-[\s:|-]*$")] private static partial Regex TableLine();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+[.)])\s+(\S.*)$")] private static partial Regex ListItem();
    [GeneratedRegex(@"(?<!\\)\|")] private static partial Regex CellBorder();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex Tags();
    [GeneratedRegex(@"<p>(.*?)</p>", RegexOptions.Singleline)] private static partial Regex FirstParagraph();
    [GeneratedRegex(@"`(?<code>[^`]+)`|\*\*(?<bold>.+?)\*\*|(?<![\w*])\*(?<soft>[^*\s][^*]*)\*(?![\w*])|(?<!!)\[(?<label>[^\]]+)\]\((?<to>(?:[^()\s]|\([^()\s]*\))+)\)|(?<url>https?://[^\s<>()]*[^\s<>().,;:!?])")]
    private static partial Regex Parts();
}
