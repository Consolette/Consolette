using System.Text;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// Lists of names that a program can write: all emojis, all tags, all keys. A field above them looks for one, and a click copies it.
internal sealed partial class SiteWriter
{
    /// <summary>More names than this get a box of their own that scrolls, so that the rest of the page is not far below.</summary>
    private const int ManyNames = 100;

    /// <summary>For the search: the address of a list, what it is, and its names.</summary>
    private readonly List<string> _names = [];

    /// <summary>The lists of a page, as they stand on it.</summary>
    /// <param name="page">The name of the component.</param>
    /// <param name="file">The file of the page.</param>
    /// <param name="isFirst">The ones at the top of the page, or all others.</param>
    /// <param name="here">Gets the headings.</param>
    private string NamesHtml(string page, string file, bool isFirst, List<(string Id, string Text)> here)
    {
        var html = new StringBuilder();
        foreach (NameList list in NameLists.Of(page).Where(list => list.IsFirst == isFirst))
        {
            int count = list.Names.Count();
            here.Add((list.Id, list.Title));
            Index("example", list.Title, $"{file}#{list.Id}", page, list.About.Replace("`", "", StringComparison.Ordinal).Split(": ")[0].TrimEnd('.') + ".", list.Words);
            var lists = new StringBuilder(count > ManyNames ? $"<div class=\"box\" tabindex=\"0\" role=\"region\" aria-label=\"{list.Title}\">" : "");
            var ids = new HashSet<string>();
            foreach (NameGroup group in list.Groups)
            {
                lists.Append("<section class=\"list\">");
                if (group.Title.Length > 0) lists.Append($"<h3 class=\"some\">{SiteText.Escape(group.Title)}</h3>");
                lists.Append(group.IsWall ? "<div class=\"many\">" : "<dl class=\"known\">").AppendJoin("", group.Names.Select(name => NameHtml(list, name, group.IsWall, ids))).Append(group.IsWall ? "</div></section>\n" : "</dl></section>\n");
            }

            if (count > ManyNames) lists.Append("</div>\n");
            html.Append($"<h2 id=\"{list.Id}\"><a href=\"#{list.Id}\">{list.Title}</a></h2><p>{SiteMarkdown.Inline(list.About)}</p>").Append(SeekHtml(list.Wish, count, lists.ToString()));
            if (list.Id != "texts") _names.Add($"[{Quote($"{file}#{list.Id}")},{Quote(page)},{Quote(string.Join('\n', list.Names.Select(name => $"{name.Write}\t{(name.IsPicture ? name.Shows : "")}\t{name.About.Replace("`", "", StringComparison.Ordinal)}")))}]");
        }

        return html.ToString();
    }

    private static string NameHtml(NameList list, KnownName name, bool isWall, HashSet<string> ids)
    {
        string own = $"{list.Id}-{SiteText.Slug(name.Write)}", id = ids.Add(own) ? $" id=\"{own}\"" : "", write = SiteText.Escape(name.Write);
        if (!isWall)
            return $"<div{id}><dt><code>{write}</code></dt>{(name.Shows.Length + name.About.Length == 0 ? "" : $"<dd>{(name.Shows.Length == 0 ? "" : $"<b>{SiteText.Escape(name.Shows)}</b> ")}{SiteMarkdown.Inline(name.About)}</dd>")}</div>\n";
        string also = name.About.Length == 0 ? "" : $" title=\"also {SiteText.Escape(name.About)}\"", shows = name.Color is { } color ? $"<i style=\"background:{color}\"></i>" : $"<i>{name.Shows}</i>";
        return $"<button type=\"button\"{id} data-text=\"{write}\"{also}>{shows}<span>{SiteText.Escape(name.Write.Trim(':', '<', '>')).Replace("_", "_<wbr>", StringComparison.Ordinal)}</span></button>\n"; // a long name goes on behind its "_"
    }

    /// <summary>The same in Markdown. Small ones stand beside each other.</summary>
    private static string PlainNames(string page)
    {
        var text = new StringBuilder();
        foreach (NameList list in NameLists.Of(page))
        {
            text.Append($"## {list.Title}\n\n{list.About}\n\n");
            foreach (NameGroup group in list.Groups)
            {
                if (group.Title.Length > 0) text.Append($"### {group.Title}\n\n");
                if (group.IsWall) text.AppendJoin(", ", group.Names.Select(name => $"{(name.IsPicture ? name.Shows + " " : "")}`{name.Write}`{(name.IsPicture ? "" : $" {name.Shows}")}{(name.About.Length == 0 ? "" : $" ({string.Join(" ", name.About.Split(' ').Select(other => $"`{other}`"))})")}")).Append("\n\n");
                else text.AppendJoin("", group.Names.Select(name => $"- `{name.Write}`{(name.Shows.Length > 0 ? $" writes {name.Shows}" : "")}{(name.About.Length > 0 ? ": " + name.About : "")}\n")).Append('\n');
            }
        }

        return text.ToString();
    }
}
