using System.Text;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// "Reference": all classes with the page that describes each of them, and the options that every component and every question has.
internal sealed partial class SiteWriter
{
    private const string ReferenceFile = "reference.html";

    private void ReferencePage()
    {
        const string Description = "Every class and every call of Consolette with a link to the page that describes it, and the options that all components and all questions have.";
        Index("page", "Reference", ReferenceFile, "", "All classes and all options", ["api", "all options", "classes", "methods", "properties", "documentation", "docs", "ai", "llm", "llms.txt", "markdown"]);
        List<Topic> pages = [.. _topics.Where(topic => OptionLists.Of(topic.Name).Count > 0)];
        int options = pages.Sum(topic => OptionLists.Of(topic.Name).Where(list => list.Kind != ListKind.Everywhere).Sum(list => list.Options.Count));
        var here = new List<(string Id, string Text)>();
        var body = new StringBuilder($"<div class=\"intro ground\"><h1>Reference</h1><p class=\"lead\">Everything that you can write: {pages.Count} pages with {options:N0} options, read from the library itself.</p></div>\n<div class=\"body\">");
        int listed = body.Length;

        void Part(string id, string title)
        {
            here.Add((id, title));
            body.Append($"<h2 id=\"{id}\"><a href=\"#{id}\">{title}</a></h2>");
        }

        var classes = new StringBuilder();
        void Group(string title, IEnumerable<(string Title, string Page, string File, string Part)> group)
        {
            classes.Append($"<section class=\"list\"><h3 class=\"some\">{SiteText.Escape(title)}</h3><dl class=\"index\">");
            foreach (var (name, page, file, part) in group)
                classes.Append($"<div><dt><a href=\"{file}#{part}\">{SiteText.Escape(name)}</a></dt><dd>").AppendJoin(" ", NamesOf(page).Select(one => $"<a href=\"{file}#{one.Id}\">{SiteText.Escape(one.Text)}</a>")).Append("</dd></div>\n");
            classes.Append("</dl></section>\n");
        }

        foreach (var group in pages.GroupBy(topic => topic.Group)) Group(group.Key, group.Select(topic => (topic.Name, topic.Name, topic.File, OptionsPart)));
        Group("Everywhere", Everywhere.Select(every => (every.Title, every.Page, "", every.Id)));
        Part("classes", "All classes");
        body.Append(SeekHtml("Find a class or a call", pages.Select(topic => topic.Name).Concat(Everywhere.Select(every => every.Page)).Sum(page => NamesOf(page).Count), classes.ToString()));

        IndexOptions(ReferenceFile, [.. Everywhere.Select(every => every.Page)]);
        var none = new Dictionary<string, string>();
        foreach (var (id, title, place) in Everywhere)
        {
            Part(id, title);
            var ids = new HashSet<string>();
            IReadOnlyList<OptionList> lists = OptionLists.Of(place);
            foreach (OptionList list in lists) body.Append(ListHtml(list, lists, ids, none));
        }

        Part("ai", "For an AI");
        body.Append("<div class=\"text\">").Append(SiteMarkdown.Html($"""
            Every page of this website exists as Markdown too: `table.md` beside `table.html`, with all examples and all options. [{PlainList}]({PlainList}) is the list of these pages, and [{PlainAll}]({PlainAll}) has all of them in one file.{(_new.Any ? $" {SoonMeans}" : "")}

            Put this into the file with the rules for your assistant, for example `AGENTS.md`:

            ```markdown
            {PlainSentence}
            ```
            """)).Append("</div></div>");
        Page(ReferenceFile, "Reference", Description, body.Insert(listed, OnThisPage(here)).ToString(), head: PlainLink(ReferenceFile));
        PlainReference(pages);
    }

    /// <summary>For the rules that somebody gives an AI in a project.</summary>
    private string PlainSentence => $"Console output is written with Consolette. Before you write code with it, read {(_baseUrl is null ? PlainList : new Uri(_baseUrl, PlainList).AbsoluteUri)} and then the page of the component. Use only options that stand there.";

    /// <summary>What does not belong to one component. This page describes it.</summary>
    private static readonly (string Id, string Title, string Page)[] Everywhere = [("components", "Every component", OptionPlaces.EveryComponent), ("questions", "Every question", OptionPlaces.EveryQuestion)];

    /// <summary>The names in the list of a page: every call of UI, and every class. What several classes share has no name.</summary>
    private static List<(string Id, string Text)> NamesOf(string page)
    {
        var names = new List<(string Id, string Text)>();
        foreach (OptionList list in OptionLists.Of(page))
        {
            if (list.Kind == ListKind.Calls) names.AddRange(list.Options.DistinctBy(option => option.Name).Select(option => (IdOf(list, option), $"UI.{option.Name}")));
            else if (list.Kind is ListKind.Class or ListKind.Look || (list.Kind == ListKind.Values && OptionPlaces.PageOf(list.Type!.Type) == page)) names.Add((IdOf(list), list.Title));
        }

        return names;
    }

    private void PlainReference(List<Topic> pages)
    {
        var text = new StringBuilder("## All classes\n\n");
        foreach (Topic topic in pages) text.Append($"- [{topic.Name}]({PlainOf(topic.File)}): {string.Join(", ", NamesOf(topic.Name).Select(name => $"`{name.Text}`"))}\n");
        foreach (var (_, title, place) in Everywhere) text.Append($"- {title}, see below: {string.Join(", ", NamesOf(place).Select(name => $"`{name.Text}`"))}\n");
        foreach (var (_, title, place) in Everywhere)
            text.Append($"\n# {title}\n\n").Append(PlainOptions(OptionLists.Of(place), hasLooks: false));
        _plain.Add(new PlainPage(Start, "Reference", PlainOf(ReferenceFile), "All classes with the page that describes each of them, and the options that every component and every question has.", text.ToString()));
    }
}
