using System.Text.RegularExpressions;
using Consolette.Playground;
using Consolette.Playground.Dashboards;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The site in two folders, written once for all tests: as it is, and with an address and text pages.</summary>
public sealed class GeneratedSite : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "consolette-site-" + Guid.NewGuid().ToString("N")[..8]);

    public const string Shells = """
        # Use it from a shell

        Draw *tables* and **charts** in `zsh`, see [the guide](NEW_COMPONENT.md) or [the start](../README.md#speed).

        ## Install

        ```sh
        cui table < servers.csv   # draws <b>
        ```

        | Shell | Works |
        |-------|:-----:|
        | zsh   | yes   |

        1. One
        2. Two
           - inside

        <script>alert(1)</script> [bad](javascript:alert(1))
        """;

    public string Plain { get; }
    public string Online { get; }

    public GeneratedSite()
    {
        Plain = Path.Combine(_root, "plain");
        Online = Path.Combine(_root, "online");
        SiteGenerator.Generate(Plain, texts: []);
        SiteGenerator.Generate(Online, "https://example.com/Consolette", [("SHELLS.md", Shells)]);
    }

    public string Read(string file) => File.ReadAllText(Path.Combine(Plain, file));

    public string ReadOnline(string file) => File.ReadAllText(Path.Combine(Online, file));

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }
}

/// <summary>Verifies the generated site: one page per component, working links, code and a picture for every
/// example, every picture only once, small files.</summary>
public sealed partial class SiteGeneratorTests(GeneratedSite site) : IClassFixture<GeneratedSite>
{
    private static IReadOnlyList<Entry> Entries => Catalog.Catalog.Entries;

    [GeneratedRegex("<(?:a|link|script|img)\\b[^>]*?\\b(?:href|src)=\"([^\"]*)\"")] private static partial Regex LinkText();
    [GeneratedRegex("\\bid=\"([^\"]+)\"")] private static partial Regex IdText();
    [GeneratedRegex("<div class=\"example[ \"]")] private static partial Regex ExampleStart();
    [GeneratedRegex("data-frames=\"(\\d+)\" data-times=\"([\\d ]+)\"")] private static partial Regex FilmTimes();
    [GeneratedRegex("data-same=\"(\\d+) (\\d+)\"")] private static partial Regex SameParts();
    [GeneratedRegex("data-frame=\"\\d+\"")] private static partial Regex PictureNumber();
    [GeneratedRegex("getElementById\\('([\\w-]+)'\\)")] private static partial Regex PartText();
    [GeneratedRegex("<(?:h[2-6]|div class=\"example[^\"]*\") id=\"([^\"]+)\"")] private static partial Regex HeadingText();
    [GeneratedRegex("<title>(.*?)</title>")] private static partial Regex TitleText();
    [GeneratedRegex("<meta name=\"description\" content=\"([^\"]*)\">")] private static partial Regex DescriptionText();
    [GeneratedRegex("\\.(S\\w+)\\{")] private static partial Regex ClassRule();
    [GeneratedRegex("<b class=\"?(S[0-9a-z]+)")] private static partial Regex ClassUse();
    [GeneratedRegex("(--c\\w+):")] private static partial Regex VariableValue();
    [GeneratedRegex("""<b class="?(?:S[0-9a-z]+ )?([ouqlr][0-9a-f])"?>(.*?)</b>""", RegexOptions.Singleline)]
    private static partial Regex BlockText();

    [GeneratedRegex("var\\((--c\\w+)\\)")] private static partial Regex VariableUse();

    [Fact]
    public void Generates_a_page_per_component()
    {
        foreach (string component in Catalog.Catalog.Components)
            Assert.True(File.Exists(Path.Combine(site.Plain, SiteGenerator.FileOf(component))), $"missing page for {component}");
    }

    [Fact]
    public void Core_pages_exist()
    {
        foreach (string name in new[] { "index.html", "getting-started.html", "components.html", "themes.html", "404.html", "site.css", "site.js", "find.js", "search.js", "themes/aurora.css" })
            Assert.True(File.Exists(Path.Combine(site.Plain, name)), $"missing {name}");
    }

    [Fact]
    public void Every_place_says_the_same_line_to_install_it()
    {
        const string Line = "dotnet add package Consolette";
        foreach (string name in new[] { "index.html", "getting-started.html" })
        {
            string text = Regex.Replace(site.Read(name), "<[^>]+>", "");
            Assert.Contains(Line, text, StringComparison.Ordinal);
            Assert.DoesNotContain("dotnet add reference", text, StringComparison.Ordinal);
        }

        Assert.Contains($"const install = '{Line}';", site.Read("find.js"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_address_in_a_network_of_somebody_else_is_only_a_text()
    {
        string html = site.Read("browser.html");
        Assert.Contains("http://192.168.1.20:8080/#", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"http:", html, StringComparison.Ordinal);
    }

    [Fact]
    public void All_internal_links_resolve_and_are_relative()
    {
        foreach (string folder in new[] { site.Plain, site.Online })
        {
            Dictionary<string, string> pages = Directory.GetFiles(folder, "*.html").ToDictionary(f => Path.GetFileName(f)!, File.ReadAllText);
            Dictionary<string, HashSet<string>> parts = pages.ToDictionary(p => p.Key, p => IdText().Matches(p.Value).Select(m => m.Groups[1].Value).ToHashSet());
            foreach (var (page, html) in pages)
            {
                foreach (Match m in LinkText().Matches(html))
                {
                    string link = m.Groups[1].Value;
                    if (link.StartsWith("https://", StringComparison.Ordinal) || link.StartsWith("data:", StringComparison.Ordinal)) continue;
                    string[] both = link.Split('#', 2);
                    string file = both[0].Length == 0 ? page : both[0];
                    Assert.False(link.StartsWith('/'), $"{page}: {link} works only at the root of a server");
                    Assert.True(File.Exists(Path.Combine(folder, file)), $"{page}: broken link {link}");
                    if (both.Length > 1) Assert.True(parts[file].Contains(both[1]), $"{page}: no part {both[1]} in {file}");
                }
            }
        }
    }

    [Fact]
    public void No_address_is_used_twice_on_a_page()
    {
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            var twice = IdText().Matches(File.ReadAllText(file)).GroupBy(m => m.Groups[1].Value).Where(g => g.Count() > 1).Select(g => g.Key);
            Assert.True(!twice.Any(), $"{Path.GetFileName(file)}: {string.Join(", ", twice)}");
        }
    }

    [Fact]
    public void The_script_finds_no_example_instead_of_its_own_part()
    {
        // An example with the name "Pages" once had the address that the search looked for.
        string script = File.ReadAllText(Path.Combine(site.Online, "site.js"));
        List<string> wanted = [.. PartText().Matches(script).Select(m => m.Groups[1].Value).Distinct()];
        Assert.Contains("search", wanted);
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            var taken = HeadingText().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Intersect(wanted);
            Assert.True(!taken.Any(), $"{Path.GetFileName(file)}: {string.Join(", ", taken)}");
        }
    }

    /// <summary>The search and the pages show what is similar. A new component must be found by other words too.</summary>
    [Fact]
    public void Every_component_has_other_words_and_similar_components()
    {
        List<string> components = [.. Catalog.Catalog.Components];
        Assert.Equal(components.Order(StringComparer.Ordinal), Related.Of.Keys.Order(StringComparer.Ordinal));
        foreach (var (name, related) in Related.Of)
        {
            Assert.True(related.Words.Length >= 3, $"{name} has only {related.Words.Length} other words");
            Assert.True(!related.Words.Any(w => w.Any(char.IsUpper)) && related.Words.Distinct().Count() == related.Words.Length, $"{name}: words are small and there once");
            Assert.True(related.Similar.Length >= 2, $"{name} has only {related.Similar.Length} similar components");
            Assert.True(related.Similar.Select(s => s.Name).Distinct().Count() == related.Similar.Length, $"{name} names a similar component twice");
            Assert.All(related.Similar, s => Assert.True(s.Name != name && components.Contains(s.Name), $"{name}: {s.Name} is no other component"));
            Assert.All(related.Similar, s => Assert.InRange(s.When.Length, 5, 60));
            if (related.Cover is { } cover) Assert.Contains(cover, Catalog.Catalog.ForComponent(name).Select(e => e.Name));
        }
    }

    [Fact]
    public void A_page_leads_to_similar_components_and_the_search_knows_them()
    {
        string html = site.Read(SiteGenerator.FileOf("Table")), search = site.Read("search.js");
        Assert.Contains("<h2 id=\"similar\">", html);
        foreach (var (name, when) in Related.Of["Table"].Similar)
        {
            Assert.Contains($"<a href=\"{SiteGenerator.FileOf(name)}\" title=\"{when}\">{name}</a>", html);
            Assert.Contains($"[\"{name}\",\"{when}\"]", search);
        }

        // Every component has a small picture for the search.
        foreach (string component in Catalog.Catalog.Components) Assert.Contains($"\n\"{SiteGenerator.FileOf(component)}\":\"<div class=\\\"screen\\\"", search);
    }

    [Fact]
    public void The_page_of_all_components_shows_each_of_them_once()
    {
        string html = site.Read("components.html");
        foreach (string component in Catalog.Catalog.Components)
            Assert.Equal(1, html.Split($"<span class=\"what\">{component}</span>").Length - 1);
        Assert.DoesNotContain("<span class=\"screen\"></span>", html); // none is without a picture
    }

    [Fact]
    public void Every_page_has_the_same_bar_and_one_menu()
    {
        string? first = null;
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            string html = File.ReadAllText(file).Replace(" aria-current=\"page\"", "");
            int start = html.IndexOf("<nav class=\"links\"", StringComparison.Ordinal);
            string bar = html[start..html.IndexOf("</header>", StringComparison.Ordinal)];
            Assert.True(bar == (first ??= bar), Path.GetFileName(file));
            Assert.Equal(1, html.Split("<details class=\"menu\">").Length - 1); // closed, so that it does not cover a phone without the script
            Assert.Contains("id=\"search\" aria-haspopup=\"dialog\"", html);
        }
    }

    [Fact]
    public void An_animation_says_how_many_frames_it_has()
    {
        // The number once came from the script, and with reduced motion the page showed "1/undefined".
        foreach (string file in Directory.GetFiles(site.Plain, "*.html"))
        {
            foreach (string part in ExampleStart().Split(File.ReadAllText(file)).Skip(1).Where(p => p.Contains("class=\"frameno\"", StringComparison.Ordinal)))
                Assert.Matches("^[^>]* data-frames=\"[1-9]\\d*\" data-times=\"\\d+( \\d+)*\"", part);
        }
    }

    [Fact]
    public void Only_the_blocks_of_a_bar_are_filled()
    {
        // Full blocks have the color of the text behind them. A space after them once got it too, and the last bar of a trend became as wide as its card.
        var blocks = new HashSet<string>();
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            foreach (Match m in BlockText().Matches(File.ReadAllText(file)))
            {
                string block = m.Groups[1].Value, text = m.Groups[2].Value;
                Assert.True(text.All(c => c == '\n' || HtmlCells.BlockClass(c) == block), $"{Path.GetFileName(file)}: \"{m.Value}\"");
                blocks.Add(block);
            }
        }

        string css = site.Read("site.css");
        Assert.All(["o4", "u1", "u4", "u8", "l4", "r4", "q9"], block => Assert.Contains(block, blocks));
        Assert.All(blocks, block => Assert.Contains($"pre .{block} {{ background", css));
    }

    /// <summary>A photo has a theme only to keep its colors. Its page once offered this theme six times.</summary>
    [Fact]
    public void Only_the_page_of_the_themes_offers_themes()
    {
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
            Assert.True(File.ReadAllText(file).Contains("data-use=", StringComparison.Ordinal) == (Path.GetFileName(file) == "themes.html"), Path.GetFileName(file));
    }

    [Fact]
    public void No_empty_examples()
    {
        foreach (Example example in Catalog.Catalog.All)
        {
            var buffer = example.Draw(UiThemes.Aurora);
            Assert.True(buffer.Width > 0 && buffer.Height > 0, $"{example.Component}/{example.Name} renders nothing");
            // at least one non-empty cell
            bool any = false;
            for (int y = 0; y < buffer.Height && !any; y++)
                for (int x = 0; x < buffer.Width && !any; x++)
                    if (buffer.ReadCell(x, y).Rune != default) any = true;
            Assert.True(any, $"{example.Component}/{example.Name} has no text");
        }
    }

    [Fact]
    public void Every_film_has_its_real_times_on_the_page()
    {
        foreach (Entry entry in Entries)
        {
            string[] parts = [.. ExampleStart().Split(site.Read(SiteGenerator.FileOf(entry.Name))).Skip(1)];
            foreach ((Example example, string html) in entry.Examples.Zip(parts))
            {
                string name = $"{example.Component} / {example.Name}";
                Match bar = FilmTimes().Match(html);
                Assert.True(bar.Success == example.Steps is not null, name);
                if (!bar.Success) continue;
                int[] times = [.. bar.Groups[2].Value.Split(' ').Select(int.Parse)], film = [.. example.Film(UiThemes.Aurora).Select(step => step.Milliseconds)];
                int pictures = PictureNumber().Matches(html[..html.IndexOf("<details class=\"code\"", StringComparison.Ordinal)]).Select(m => m.Value).Distinct().Count();
                Assert.True(times.Length == pictures && bar.Groups[1].Value == $"{pictures}", $"{name}: {times.Length} times for {pictures} pictures");
                Assert.True(times.Sum() == film.Sum(), $"{name} takes {times.Sum()} ms on the page and {film.Sum()} ms in the terminal");
                if (film.Length <= 16) Assert.Equal(film, times); // a light that goes round moves evenly
            }
        }

        foreach (Match film in FilmTimes().Matches(site.Read("index.html")))
            Assert.Equal(int.Parse(film.Groups[1].Value), film.Groups[2].Value.Split(' ').Length);
        Assert.Contains("data-times=\"1400 1400 1400 2500\"", site.Read("dialog.html"));
    }

    /// <summary>A later picture of a film has only what is new. This puts the pictures together as site.js does it.</summary>
    [Fact]
    public void The_pictures_of_a_film_can_be_put_together_again()
    {
        const string Tag = " data-theme=\"*\" data-frame=\"0\"";
        string[] pictures = ["<b class=S1>one</b> two <a href=\"#x\"><b class=S2>three</b></a>", "<b class=S1>one</b> two <b class=S4>a very long new part of the picture</b> <a href=\"#x\"><b class=S2>three</b></a>",
            "\n<b class=S1>one</b>", "", "text", "text", string.Concat(Enumerable.Repeat("<b class=S1>one</b> two ", 20)), string.Concat(Enumerable.Repeat("<b class=S1>one</b> two ", 21))];
        string[] boxes = [.. pictures.Select((p, i) => $"{Tag.Replace("0", $"{i}")}{(i > 0 ? " hidden" : "")} style=\"--n:9\"><pre class=\"term\">{(p.StartsWith('\n') ? "\n" : "")}{p}</pre></div>")];
        string[] made = [.. FilmText.Short(boxes)];
        Assert.Equal(boxes[0], made[0]);
        Assert.Contains("data-same=", made[^1]);
        Assert.True(made[^1].Length < 200, made[^1]);
        var before = new List<string>();
        for (int i = 0; i < made.Length; i++)
        {
            string pre = made[i][(made[i].IndexOf("\"term\">", StringComparison.Ordinal) + 7)..^"</pre></div>".Length];
            List<string> parts = FilmText.Parts(pre.StartsWith('\n') ? pre[1..] : pre);
            if (SameParts().Match(made[i]) is { Success: true } same)
                parts = [.. before[..int.Parse(same.Groups[1].Value)], .. parts, .. before[^int.Parse(same.Groups[2].Value)..]];
            Assert.Equal(pictures[i], string.Concat(before = parts));
        }
    }

    [Fact]
    public void Every_example_has_a_picture_and_its_code()
    {
        foreach (Entry entry in Entries)
        {
            string[] parts = [.. ExampleStart().Split(site.Read(SiteGenerator.FileOf(entry.Name))).Skip(1)];
            Assert.True(parts.Length == entry.Examples.Count, $"{entry.Name}: {parts.Length} of {entry.Examples.Count} examples");
            Assert.All(parts, part => Assert.Contains("<pre class=\"term\">", part));
            Assert.All(parts, part => Assert.Contains("<details class=\"code\"", part));
        }
    }

    [Fact]
    public void Every_picture_is_there_once_for_all_themes()
    {
        string html = site.Read(SiteGenerator.FileOf("Table"));
        Example example = Catalog.Catalog.ForComponent("Table")[0];
        string part = ExampleStart().Split(html)[1].Split("<div class=\"strip\">")[0]; // the row of looks after it has its own pictures
        // One drawing, or two when it looks different in a narrow window. Not one per theme.
        Assert.InRange(part.Split("<pre class=\"term\">").Length - 1, 1, 2);
        Assert.Contains("data-theme=\"*\"", part);
        Assert.DoesNotContain("style=\"color", part);
        Assert.Contains(example.Name, part);
    }

    [Fact]
    public void Every_color_of_a_picture_has_a_value_in_every_theme()
    {
        string css = site.Read("site.css");
        HashSet<string> rules = [.. ClassRule().Matches(css).Select(m => m.Groups[1].Value)];
        foreach (string file in Directory.GetFiles(site.Plain, "*.html"))
            Assert.All(ClassUse().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Distinct(), c => Assert.Contains(c, rules));

        HashSet<string> used = [.. VariableUse().Matches(css).Select(m => m.Groups[1].Value)];
        string[] themes = Directory.GetFiles(Path.Combine(site.Plain, "themes"));
        Assert.Equal(ThemeNames.All.Count, themes.Length);
        foreach (string theme in themes)
        {
            HashSet<string> values = [.. VariableValue().Matches(File.ReadAllText(theme)).Select(m => m.Groups[1].Value)];
            Assert.True(used.IsSubsetOf(values), $"{Path.GetFileName(theme)} has no value for {string.Join(", ", used.Except(values).Take(5))}");
        }
    }

    /// <summary>The site was 27 MB, 14 MB of it one page, when every picture was there once per theme.</summary>
    [Fact]
    public void Pages_are_small()
    {
        foreach (string file in Directory.GetFiles(site.Plain, "*.html"))
            Assert.True(new FileInfo(file).Length < 500_000, $"{Path.GetFileName(file)} has {new FileInfo(file).Length:N0} bytes");
        ILookup<bool, long> sizes = Directory.GetFiles(site.Plain, "*", SearchOption.AllDirectories).ToLookup(f => Path.GetExtension(f) is ".md" or ".txt", f => new FileInfo(f).Length);
        long pages = sizes[false].Sum(), markdown = sizes[true].Sum();
        int examples = Catalog.Catalog.All.Count;
        int dashboards = LiveDashboard.All.Count; // each has a film for three widths, a picture and its whole program
        int programs = ProgramToCopy.All().Count; // each has a film and its whole file
        int options = Catalog.Catalog.Components.Sum(component => OptionLists.Of(component).Sum(list => list.Options.Count)); // each is one row on its page
        Assert.True(pages < 1_000_000 + examples * 6_000 + (dashboards + programs) * 150_000 + options * 350,
            $"the pages have {pages:N0} bytes for {examples} examples, {dashboards} dashboards, {programs} programs and {options} options");
        Assert.True(markdown < 2 * (examples * 700 + options * 120), $"the Markdown has {markdown:N0} bytes"); // once alone and once in llms-full.txt
    }

    [Fact]
    public void Every_page_has_its_own_title_and_a_description()
    {
        var titles = new HashSet<string>();
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            string html = File.ReadAllText(file);
            Assert.True(titles.Add(TitleText().Match(html).Groups[1].Value), $"{file}: the title is not unique");
            Assert.InRange(DescriptionText().Match(html).Groups[1].Value.Length, 10, 400);
            Assert.DoesNotContain("src=\"http", html);
        }
    }

    [Fact]
    public void Addresses_for_search_engines_need_a_base_address()
    {
        Assert.False(File.Exists(Path.Combine(site.Plain, "sitemap.xml")));
        Assert.DoesNotContain("rel=\"canonical\"", site.Read("index.html"));
        Assert.DoesNotContain("<base", site.Read("404.html"));

        string map = site.ReadOnline("sitemap.xml");
        Assert.Contains("<loc>https://example.com/Consolette/</loc>", map);
        Assert.Contains("<loc>https://example.com/Consolette/table.html</loc>", map);
        Assert.DoesNotContain("404", map);
        Assert.Contains("<link rel=\"canonical\" href=\"https://example.com/Consolette/table.html\">", site.ReadOnline("table.html"));
        // A server shows this page for /Consolette/a/b too, there a relative link would go wrong.
        Assert.Contains("<base href=\"/Consolette/\">", site.ReadOnline("404.html"));
        Assert.Throws<ArgumentException>(() => SiteGenerator.Generate(site.Plain, "example.com"));
    }

    [Fact]
    public void A_text_becomes_a_page_with_an_entry_in_the_menu()
    {
        Assert.DoesNotContain("shells.html", site.Read("index.html"));
        Assert.Contains("<a href=\"shells.html\">Use it from a shell</a>", site.ReadOnline("index.html"));

        string html = site.ReadOnline("shells.html");
        Assert.Contains("<div class=\"intro ground\"><h1>Use it from a shell</h1><p class=\"lead\">Draw <em>tables</em> and <strong>charts</strong> in <code>zsh</code>, see <a href=\"https://github.com/Consolette/Consolette/blob/main/docs/NEW_COMPONENT.md\">the guide</a> or <a href=\"https://github.com/Consolette/Consolette/blob/main/README.md#speed\">the start</a>.</p>", html);
        Assert.Contains("<h2 id=\"install\"><a href=\"#install\">Install</a></h2>", html);
        Assert.Contains("<b class=m>cui</b> table &lt; servers.csv   <b class=c># draws &lt;b&gt;</b></code></pre>", html);
        Assert.Contains("<th class=\"center\">Works</th></tr></thead><tbody><tr><td>zsh</td><td class=\"center\">yes</td></tr>", html);
        Assert.Contains("<ol><li>One</li><li>Two\n<ul><li>inside</li></ul></li></ol>", html);
        Assert.Contains("<p>&lt;script&gt;alert(1)&lt;/script&gt; bad</p>", html);
        Assert.Contains("content=\"Draw tables and charts in zsh, see the guide or the start.\"", html);
        Assert.Contains("\"shells.html#install\"", site.ReadOnline("search.js"));
    }

    /// <summary>The numbers are only in README.md, so a new measurement changes one file.</summary>
    [Fact]
    public void The_start_page_shows_the_measured_times()
    {
        using var reader = new StreamReader(typeof(SiteGenerator).Assembly.GetManifestResourceStream("README.md")!);
        string readme = reader.ReadToEnd().ReplaceLineEndings("\n");
        string[] rows = [.. readme[readme.IndexOf("\n## Speed\n", StringComparison.Ordinal)..].Split('\n')
            .SkipWhile(l => !l.StartsWith("|--", StringComparison.Ordinal)).Skip(1).TakeWhile(l => l.StartsWith('|'))];
        Assert.NotEmpty(rows);

        string html = site.Read("index.html");
        string speed = html[html.IndexOf("<h2 id=\"speed\">", StringComparison.Ordinal)..];
        foreach (string row in rows)
        {
            string[] cells = [.. row.Trim('|').Split('|').Select(c => c.Trim())];
            Assert.Equal(3, cells.Length);
            Assert.Contains($"<tr><td>{cells[0]}</td><td>{cells[1]}</td><td>{cells[2]}</td></tr>", speed);
        }

        // The reader must know on what machine and when.
        Assert.Contains("Medians on one Mac on", speed);
        Assert.Contains("<a href=\"https://github.com/Consolette/Consolette/blob/main/docs/GUIDE.md#small-programs\">", speed);
    }

    [Fact]
    public void A_page_with_a_long_title_stands_in_the_text_of_the_start_page_and_not_in_its_menu()
    {
        string folder = Path.Combine(site.Online, "..", "long");
        SiteGenerator.Generate(folder, texts: [("SHELLS.md", "# In your shell\n\nShort."), ("LONG.md", "# Coming from another library\n\nBoth names beside each other.\n")]);
        string html = File.ReadAllText(Path.Combine(folder, "index.html"));
        const string Link = "<a href=\"long.html\"", Short = "<a href=\"shells.html\"";
        int end = html.IndexOf("</nav>", StringComparison.Ordinal);
        Assert.Contains(Short, html[..end]);
        Assert.DoesNotContain(Link, html[..end]);
        Assert.Contains("<p>" + Link + ">Coming from another library</a>: Both names beside each other.</p>", html[end..]);
        Assert.Contains(Link, File.ReadAllText(Path.Combine(folder, "components.html"))); // the menu at the side has room for it
    }

    [Fact]
    public void Incomplete_and_strange_entries_break_nothing()
    {
        string folder = Path.Combine(site.Plain, "..", "strange"); // beside it, because a test measures the site
        Example nameless = new() { Component = "Index", Name = "", Description = "", Code = "", Build = _ => UI.Line("a <b> & 語 👩‍💻 ⣀⣤ ✓") };
        Example twice = nameless with { Name = "Content", Description = null!, Code = null! };
        new SiteWriter(folder,
            [
                new Entry("Group & more", "Index", "", [nameless, twice, twice with { Theme = UiThemes.Paper }, twice with { Theme = UiTheme.From("#ff8800") }]),
                new Entry(null!, "Two words <x>", null!, null!),
                new Entry("Group & more", "two-words-x", "Same address", [nameless with { Build = _ => new Stack() }]),
            ], null, []).Write();
        string html = File.ReadAllText(Path.Combine(folder, "index-2.html"));
        Assert.Contains("a &lt;b&gt; &amp; <i class=\"w\">語</i> <i class=\"w\">👩‍💻</i> <i>⣀</i><i>⣤</i> <i>✓</i>", html);
        Assert.Contains("id=\"content-2\"", html);
        Assert.Contains("id=\"content-4\"", html);
        Assert.Contains("There are no examples yet.", File.ReadAllText(Path.Combine(folder, "two-words-x.html")));
        Assert.True(File.Exists(Path.Combine(folder, "two-words-x-2.html")));
        Assert.Contains("Group &amp; more", File.ReadAllText(Path.Combine(folder, "components.html")));
    }

    [Fact]
    public void Code_keeps_its_text_when_it_gets_colors()
    {
        foreach (Example example in Catalog.Catalog.All)
        {
            string html = Catalog.Site.SiteText.Colored(example.Code, "csharp");
            Assert.Equal(example.Code, System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "</?b[^>]*>", "")));
        }

        Assert.Equal("<b class=k>var</b> x = <b class=t>UI</b>.<b class=m>Line</b>(<b class=s>&quot;a // b&quot;</b>); <b class=c>// c</b>",
            Catalog.Site.SiteText.Colored("var x = UI.Line(\"a // b\"); // c", "cs"));
    }
}
