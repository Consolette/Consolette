using System.Text;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// "All options" on the page of a component: every call, method, property and value that belongs to it, with a field that looks for one.
internal sealed partial class SiteWriter
{
    /// <summary>The address of the list with all options on the page of a component.</summary>
    private const string OptionsPart = "options";

    /// <summary>For the search: page, class and the names of its options. Without the texts, or the search would be twice as large.</summary>
    private readonly List<string> _optionNames = [];

    /// <summary>Lets the search know the options in a file. What stands on several pages is found once, where it is at home.</summary>
    private void IndexOptions(string file, params string[] pages)
    {
        IEnumerable<IGrouping<string, OptionList>> classes = pages.SelectMany(OptionLists.Of)
            .Where(list => list.Kind != ListKind.Everywhere && (list.Kind != ListKind.Values || pages.Contains(OptionPlaces.PageOf(list.Type!.Type)))).GroupBy(list => list.Name);
        _optionNames.Add($"{Quote(file)}:{{{string.Join(',', classes.Select(same => $"{Quote(same.First().Type?.FullName ?? same.Key)}:{Quote(string.Join(' ', same.SelectMany(list => list.Options).Select(option => option.Name).Distinct()))}"))}}}");
    }

    private readonly Unreleased _new;

    /// <summary>The mark of everything in <see cref="_new"/>, and the sentence that explains it.</summary>
    private const string Soon = "next version", SoonMeans = $"What says “{Soon}” is not in the package on nuget.org yet.";

    private static string SoonHtml(bool isNew) => isNew ? $" <small class=\"soon\" title=\"Not in the package on nuget.org yet\">{Soon}</small>" : "";

    private static string SoonText(bool isNew) => isNew ? $" ({Soon})" : "";

    /// <summary>A new class has the mark itself, and then its options need none.</summary>
    private bool IsNew(OptionList list, Option option) => _new.Has(option) && !_new.Has(list.Type);

    /// <summary>The sentence about the mark, for a page that has one. What every component has is closed there, and its marks say enough.</summary>
    private string SoonNote(IEnumerable<OptionList> lists) =>
        lists.Any(list => list.Kind != ListKind.Everywhere && (_new.Has(list.Type) || list.Options.Any(_new.Has) || list.Names?.Options.Any(_new.Has) == true)) ? " " + SoonMeans : "";

    /// <summary>What a comment says. It can have an example, and then it is more than one paragraph.</summary>
    private static string AboutHtml(string about) => about.Contains('\n') ? SiteMarkdown.Html(about) : SiteMarkdown.Inline(about);

    private static string IdOf(OptionList list) => list.Kind == ListKind.Together ? "shared-" + SiteText.Slug(list.Name) : "type-" + SiteText.Slug(list.Type?.FullName ?? list.Name);

    private static string IdOf(OptionList list, Option option) => $"option-{SiteText.Slug(list.Name)}-{SiteText.Slug(option.Name)}";

    /// <summary>The part of the page. Empty when the page is about something without options.</summary>
    /// <param name="page">The name of the component.</param>
    /// <param name="file">The file of the page.</param>
    /// <param name="looks">The addresses of the pictures of ready-made looks, by a name such as "TableStyles.Rounded".</param>
    private string OptionsHtml(string page, string file, IReadOnlyDictionary<string, string> looks)
    {
        IReadOnlyList<OptionList> lists = OptionLists.Of(page);
        if (lists.Count == 0) return "";
        var html = new StringBuilder($"<h2 id=\"{OptionsPart}\"><a href=\"#{OptionsPart}\">All options</a></h2><p>Everything that you can write for {SiteText.Escape(page)}, read from the library itself. A value behind <code>=</code> counts when you write nothing.{SoonNote(lists)}</p>");
        var ids = new HashSet<string>();
        html.Append(SeekHtml("Find an option", lists.Sum(list => list.Options.Count), string.Concat(lists.Select(list => ListHtml(list, lists, ids, looks)))));
        IndexOptions(file, page);
        return html.ToString();
    }

    /// <summary>Lists with a field above them that hides everything that does not fit. The field works only with the script.</summary>
    /// <param name="wish">What stands in the empty field.</param>
    /// <param name="count">The number of things in the lists.</param>
    /// <param name="lists">The lists.</param>
    private static string SeekHtml(string wish, int count, string lists) =>
        $"<div class=\"lists\"><div class=\"seek\" hidden><input type=\"search\" placeholder=\"{wish}\" aria-label=\"{wish}\" autocomplete=\"off\" autocapitalize=\"none\" spellcheck=\"false\"><output>{count}</output></div>{lists}</div>\n";

    private string ListHtml(OptionList list, IReadOnlyList<OptionList> page, HashSet<string> ids, IReadOnlyDictionary<string, string> looks)
    {
        string id = IdOf(list);
        ids.Add(id);
        bool isName = list.Kind is not (ListKind.Together or ListKind.Everywhere);
        var html = new StringBuilder();
        if (list.Kind == ListKind.Everywhere)
        {
            // Closed, because it is the same on many pages. The names say what is in it.
            html.Append($"<details class=\"list\" id=\"{id}\"><summary><b>{SiteText.Escape(list.Title)}</b> <span>{string.Join(", ", list.Options.Select(option => option.Name).Distinct().Select(SiteText.Escape))}</span></summary>");
        }
        else
        {
            html.Append($"<section class=\"list\" id=\"{id}\"><h3{(isName ? "" : " class=\"some\"")}><a href=\"#{id}\">{SiteMarkdown.Inline(list.Title)}</a>{SoonHtml(_new.Has(list.Type))}</h3>");
            if (list.About.Length > 0) html.Append(SiteMarkdown.Html(list.About));
            if (list.Names is { } names) html.Append(NamesHtml(names, looks));
        }

        html.Append("<dl>");
        foreach (Option option in list.Options)
        {
            string own = IdOf(list, option);
            html.Append(ids.Add(own) ? $"<div id=\"{own}\"><dt>" : "<div><dt>").Append(CodeHtml(option, page)).Append($"</dt><dd>{AboutHtml(option.About)}{SoonHtml(IsNew(list, option))}</dd></div>\n");
        }

        return html.Append(list.Kind == ListKind.Everywhere ? "</dl></details>\n" : "</dl></section>\n").ToString();
    }

    /// <summary>The names of the ready-made looks. Each is a link to its picture when the page has one.</summary>
    private string NamesHtml(LibraryType names, IReadOnlyDictionary<string, string> looks) =>
        "<p class=\"ready\">Ready-made: " + string.Join(" ", names.Options.Select(option =>
        {
            string name = $"{names.Name}.{option.Name}";
            return (looks.TryGetValue(name, out string? id) ? $"<a href=\"#{id}\">{name}</a>" : $"<code>{name}</code>") + SoonHtml(_new.Has(option));
        })) + "</p>";

    /// <summary>The code of an option. Its name is strong, and every type of the library is a link to the place where it is described.</summary>
    private string CodeHtml(Option option, IReadOnlyList<OptionList> page)
    {
        var html = new StringBuilder();
        bool named = false;
        foreach (CodePart part in option.Code)
        {
            string text = SiteText.Escape(part.Text);
            if (!named && part.Type is null && part.Text == option.Name) (named, text) = (true, $"<b>{text}</b>");
            else if (part.Type is { } type && AddressOf(type, page) is { } address) text = $"<a href=\"{address}\">{text}</a>";
            html.Append(text);
        }

        return html.ToString();
    }

    /// <summary>Where a type is described: on this page, or on the one it belongs to. Null when it has no place.</summary>
    private string? AddressOf(Type type, IReadOnlyList<OptionList> page)
    {
        if (OptionLists.Describes(type) is not { } described) return null;
        if (page.FirstOrDefault(list => list.Type == described && list.Kind != ListKind.Together) is { } here) return "#" + IdOf(here);
        if (OptionPlaces.PageOf(described.Type) is not { } name) return null;
        string part = "#type-" + SiteText.Slug(described.FullName);
        if (name is OptionPlaces.EveryQuestion or OptionPlaces.EveryComponent) return ReferenceFile + part;
        return _topics.Find(topic => topic.Name == name) is { } home ? home.File + part : null;
    }
}
