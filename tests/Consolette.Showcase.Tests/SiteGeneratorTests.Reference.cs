using System.Net;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Reference;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The lists of the website: all options of every component, all names, and every page as Markdown.</summary>
public sealed partial class SiteGeneratorTests
{
    private const string NextVersion = "next version";

    [GeneratedRegex("<button type=\"button\" id=\"names-[^\"]+\" data-text=\":([^\":]+):\"( title=\"also ([^\"]+)\")?><i>([^<]+)</i>")] private static partial Regex EmojiButton();
    [GeneratedRegex(@"\]\(([^)\s]+\.md)\)")] private static partial Regex LinkToMarkdown();
    [GeneratedRegex("<link rel=\"alternate\" type=\"text/markdown\" href=\"([^\"]+)\">")] private static partial Regex MarkdownOf();

    [Fact]
    public void Every_page_of_a_component_has_all_of_its_options()
    {
        foreach (string component in Catalog.Catalog.Components)
        {
            IReadOnlyList<OptionList> lists = OptionLists.Of(component);
            string html = site.Read(SiteGenerator.FileOf(component));
            if (lists.Count == 0)
            {
                Assert.DoesNotContain("id=\"options\"", html);
                continue;
            }

            int own = lists.Where(list => list.Kind != ListKind.Everywhere).Sum(list => list.Options.Count);
            Assert.Matches($"<p class=\"toall\">[^\n]*<a href=\"#options\">All {own} options</a>", html); // at the top, or nobody finds them
            string part = html[html.IndexOf("<h2 id=\"options\">", StringComparison.Ordinal)..];
            Assert.Contains($"<output>{lists.Sum(list => list.Options.Count)}</output>", part);
            string words = WebUtility.HtmlDecode(Regex.Replace(part, "<[^>]+>", ""));
            Assert.All(lists.SelectMany(list => list.Options), option => Assert.Contains(option.Text, words));
        }
    }

    [Fact]
    public void An_option_has_an_address_its_words_and_links_to_its_types()
    {
        string html = site.Read("quote.html");
        Assert.Contains("""<div id="option-quote-author"><dt>.<b>Author</b>(<a href="text.html#type-styledline">StyledLine</a> author)</dt><dd>Sets who said it.</dd></div>""", html);
        Assert.Contains("""<div id="option-quotestyle-shape"><dt><b>Shape</b> = <a href="#type-quoteshape">QuoteShape</a>.Bar</dt><dd>How the quote is arranged.</dd></div>""", html);
        Assert.Contains("""<p class="ready">Ready-made: <a href="#bar">QuoteStyles.Bar</a> """, html);
        Assert.Contains("""<details class="list" id="type-uicomponent"><summary><b>Everything that can be shown has these too</b>""", html); // closed, because every page has it
        Assert.Contains("""<h3><a href="#type-gauge">Gauge</a></h3><p>Shows how full something is: one value between a lowest and a highest one.</p>""" + "\n<div class=\"codebox one\">", site.Read("gauge.html"));
    }

    [Fact]
    public void Every_emoji_can_be_found_and_copied()
    {
        string html = site.Read("emoji.html");
        var shown = new Dictionary<string, string>();
        foreach (Match button in EmojiButton().Matches(html))
            foreach (string name in button.Groups[3].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Prepend(button.Groups[1].Value)) shown.Add(name.Trim(':'), button.Groups[4].Value);
        Assert.Equal(Emoji.All.OrderBy(emoji => emoji.Key, StringComparer.Ordinal), shown.OrderBy(emoji => emoji.Key, StringComparer.Ordinal));
        Assert.True(html.IndexOf("<h2 id=\"names\">", StringComparison.Ordinal) < html.IndexOf("<div class=\"example\"", StringComparison.Ordinal)); // people come for them
        Assert.Contains("\\n:rocket:\\t", site.Read("search.js")); // the search of all pages knows them too
    }

    [Fact]
    public void Every_list_of_names_is_on_its_page()
    {
        foreach (NameList list in NameLists.All)
        {
            string html = site.Read(SiteGenerator.FileOf(list.Page));
            string part = html[html.IndexOf($"<h2 id=\"{list.Id}\">", StringComparison.Ordinal)..], words = WebUtility.HtmlDecode(part);
            Assert.All(list.Names, name => Assert.Contains(name.Write, words));
            Assert.Matches($"<p class=\"toall\">[^\n]*<a href=\"#{list.Id}\">{Regex.Escape(list.Title)}</a>", html);
            Assert.Matches($"<nav aria-label=\"On this page\">.*<a href=\"#{list.Id}\">{Regex.Escape(list.Title)}</a>", html);
        }
    }

    [Fact]
    public void The_reference_leads_to_every_class_and_every_call()
    {
        string html = site.Read("reference.html"), classes = html[..html.IndexOf("<h2 id=\"components\">", StringComparison.Ordinal)];
        foreach (LibraryType type in Library.Types.Where(type => type.Type != typeof(UI) && !type.IsLooks && !OptionPlaces.IsBase(type.Name) && OptionLists.Describes(type.Type) == type))
            Assert.Contains($"#type-{Catalog.Site.SiteText.Slug(type.FullName)}\"", classes);
        Assert.All(Library.Find(typeof(UI))!.Options, call => Assert.Contains($">UI.{call.Name}</a>", classes));
        Assert.Contains("<a href=\"reference.html\">Reference</a>", site.Read("index.html")); // below on every page
    }

    [Fact]
    public void Every_page_exists_as_markdown_and_the_list_has_all_of_them()
    {
        string list = site.Read("llms.txt"), all = site.Read("llms-full.txt");
        HashSet<string> files = [.. Directory.GetFiles(site.Plain, "*.md").Select(file => Path.GetFileName(file)!)];
        Assert.Equal(files.Order(StringComparer.Ordinal), LinkToMarkdown().Matches(list).Select(link => link.Groups[1].Value).Order(StringComparer.Ordinal));
        foreach (string file in files)
        {
            string text = site.Read(file);
            Assert.Contains(text, all);
            Assert.All(LinkToMarkdown().Matches(text), link => Assert.True(link.Groups[1].Value.StartsWith("https://", StringComparison.Ordinal) || files.Contains(link.Groups[1].Value), $"{file}: no {link.Groups[1].Value}"));
            Assert.Equal(file, MarkdownOf().Match(site.Read(Path.ChangeExtension(file, ".html"))).Groups[1].Value);
        }

        Assert.All(Catalog.Catalog.Components, component => Assert.Contains(Path.ChangeExtension(SiteGenerator.FileOf(component), ".md"), files));
        Assert.StartsWith("# Consolette\n\n> A .NET library for console programs", list);
    }

    [Fact]
    public void The_markdown_of_a_component_has_its_examples_its_pictures_and_its_options()
    {
        string text = site.Read("quote.md");
        Assert.StartsWith("# Quote\n\n> ", text);
        foreach (Example example in Catalog.Catalog.All.Where(example => example.Component == "Quote" && !example.Description.StartsWith("QuoteStyles.", StringComparison.Ordinal)))
            Assert.Contains($"### {example.Name}\n\n{example.Description}\n\n```csharp\n{example.Code}\n```\n\n```text\n", text);
        Assert.Contains("`QuoteStyles.BigMarks`", text);
        Assert.Contains("- `.Author(StyledLine author)`: Sets who said it.\n", text);
        Assert.Contains("- `QuoteShape.Lines`: A line above and below.\n", text);
        Assert.Contains("](reference.md): `", text); // what every component has is there once

        // An example in a comment belongs to its option.
        Assert.Contains("\n\n  ```csharp\n  UI.FullScreen(screen =>\n  {\n      do screen.Show(Picture());", site.Read("fullscreen.md"));
        Assert.Contains("🚀 `:rocket:`, ", site.Read("emoji.md"));
    }

    [Fact]
    public void An_ai_gets_whole_addresses_when_the_site_has_one()
    {
        const string Address = "https://example.com/Consolette/";
        Assert.Contains($"- [Table]({Address}table.md): ", site.ReadOnline("llms.txt"));
        foreach (string page in new[] { "reference.html", "getting-started.html" })
        {
            string html = site.ReadOnline(page);
            Assert.Contains($"read {Address}llms.txt and then the page of the component.", html);
            Assert.Contains("data-language=\"markdown\"", html); // words, no C#
        }
    }

    /// <summary>The website describes the newest code. Somebody who takes the package has to see what it does not have yet.</summary>
    [Fact]
    public void What_is_not_in_the_published_package_has_a_mark()
    {
        string folder = Path.Combine(site.Plain, "..", "marked"), file = Path.Combine(folder, "Consolette.xml");
        Directory.CreateDirectory(folder);
        ReferenceTests.WriteOlder(file, ".Source(", ".Source``1(", "P:Consolette.QuoteStyles.BigMarks", "T:Consolette.QuoteShape", "M:Consolette.UiComponent.Print");
        new SiteWriter(folder, [.. Entries.Where(entry => entry.Name is "Quote" or "Rule")], null, [], released: file).Write();

        string html = File.ReadAllText(Path.Combine(folder, "quote.html")), text = File.ReadAllText(Path.Combine(folder, "quote.md"));
        const string Mark = $" <small class=\"soon\" title=\"Not in the package on nuget.org yet\">{NextVersion}</small>";
        Assert.Contains($"It stands behind the author.{Mark}</dd>", html);
        Assert.Contains($">QuoteStyles.BigMarks</a>{Mark}", html);
        Assert.Contains($"QuoteShape</a>{Mark}</h3>", html);
        Assert.Contains("<dd>A bar at the left.</dd>", html); // the class has the mark, its values need none
        Assert.Contains($"With the source</a></span>{Mark}</h3>", html); // an example with .Source(…)
        Assert.Contains($"BigMarks</a></span>{Mark}</h3>", html);
        Assert.Contains("“next version” is not in the package on nuget.org yet.</p>", html);

        Assert.Contains("- `.Source(StyledLine source)` (next version): Sets where", text);
        Assert.Contains("### QuoteShape (next version)\n", text);
        Assert.Contains("### With the source (next version)\n", text);
        Assert.Contains("`QuoteStyles.BigMarks` (next version)", text);
        Assert.Contains("`Print` (next version)", text);
        Assert.Contains("\n- What says “next version” is not in the package on nuget.org yet.", File.ReadAllText(Path.Combine(folder, "llms.txt")));

        // Another page says nothing about it, and without a published version no page does.
        Assert.DoesNotContain("“next version”", File.ReadAllText(Path.Combine(folder, "rule.html")));
        foreach (string page in Directory.GetFiles(site.Plain, "*.*").Where(page => page.EndsWith(".html", StringComparison.Ordinal) || page.EndsWith(".md", StringComparison.Ordinal) || page.EndsWith(".txt", StringComparison.Ordinal)))
            Assert.DoesNotContain(NextVersion, File.ReadAllText(page));
    }

    /// <summary>Somebody who has installed <c>cui</c> reads the page about the shell, and tries its lines.</summary>
    [Fact]
    public void A_page_of_text_names_what_only_the_next_cui_can()
    {
        const string Shells = """
            # In your shell

            Pictures for a script.

            ```sh
            docker ps | cui show
            eval "$(cui init zsh --keys --show df)"
            cui banner Hello --style Gradient
            cui select --file hosts.csv --group region
            cui table --file hosts.csv --group region
            ```
            """;
        string folder = Path.Combine(site.Plain, "..", "commands"), file = Path.Combine(folder, "Consolette.xml");
        Directory.CreateDirectory(folder);
        ReferenceTests.WriteOlder(file, [.. Unreleased.Commands.Select(command => command.With).Distinct()]);
        Entry[] rule = [.. Entries.Where(entry => entry.Name == "Rule")];

        new SiteWriter(folder, rule, null, [("SHELLS.md", Shells), ("MORE.md", "# More\n\nNo commands.")], released: file).Write();
        Assert.Contains("<div class=\"text\"><p>Only in the next version: <code>cui show</code>, <code>cui init --show</code>, <code>cui table --group</code>.</p>", File.ReadAllText(Path.Combine(folder, "shells.html")));
        Assert.Contains("> Pictures for a script.\n\nOnly in the next version: `cui show`, `cui init --show`, `cui table --group`.\n\nPictures for a script.\n\n```sh\n", File.ReadAllText(Path.Combine(folder, "shells.md")));
        Assert.DoesNotContain(NextVersion, File.ReadAllText(Path.Combine(folder, "more.html")));

        new SiteWriter(folder, rule, null, [("SHELLS.md", Shells)]).Write(); // nobody knows what was published
        Assert.DoesNotContain(NextVersion, File.ReadAllText(Path.Combine(folder, "shells.html")));
    }
}
