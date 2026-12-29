using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog;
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
    [GeneratedRegex("data-frames=\"(\\d+)\" data-times=\"([\\d ]+)\"")] private static partial Regex FilmText();
    [GeneratedRegex("data-frame=\"\\d+\"")] private static partial Regex PictureNumber();
    [GeneratedRegex("getElementById\\('([\\w-]+)'\\)")] private static partial Regex PartText();
    [GeneratedRegex("<(?:h[2-6]|div class=\"example[^\"]*\") id=\"([^\"]+)\"")] private static partial Regex HeadingText();
    [GeneratedRegex("<title>(.*?)</title>")] private static partial Regex TitleText();
    [GeneratedRegex("<meta name=\"description\" content=\"([^\"]*)\">")] private static partial Regex DescriptionText();
    [GeneratedRegex("\\.(S\\w+)\\{")] private static partial Regex ClassRule();
    [GeneratedRegex("<b class=(S[0-9a-z]+)>")] private static partial Regex ClassUse();
    [GeneratedRegex("(--c\\w+):")] private static partial Regex VariableValue();
    [GeneratedRegex("""\.(S[0-9a-z]+)\{[^}]*background:currentColor""")]
    private static partial Regex FilledClass();

    [GeneratedRegex("""<b class=(S[0-9a-z]+)>(.*?)</b>""", RegexOptions.Singleline)]
    private static partial Regex ClassText();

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
        foreach (string name in new[] { "index.html", "getting-started.html", "gallery.html", "themes.html", "404.html", "site.css", "site.js", "search.js", "themes/aurora.css" })
            Assert.True(File.Exists(Path.Combine(site.Plain, name)), $"missing {name}");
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

    [Fact]
    public void Only_the_blocks_of_a_bar_are_filled()
    {
        // Full blocks have the color of the text behind them. A space after them once got it too, and the last bar of a trend became as wide as its card.
        string css = string.Concat(Directory.GetFiles(site.Online, "*.css", SearchOption.AllDirectories).Select(File.ReadAllText));
        HashSet<string> filled = [.. FilledClass().Matches(css).Select(m => m.Groups[1].Value)];
        Assert.NotEmpty(filled);
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            foreach (Match m in ClassText().Matches(File.ReadAllText(file)))
                if (filled.Contains(m.Groups[1].Value)) Assert.True(m.Groups[2].Value.Trim('█').Length == 0, $"{Path.GetFileName(file)}: \"{m.Value}\"");
        }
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
                Match bar = FilmText().Match(html);
                Assert.True(bar.Success == example.Steps is not null, name);
                if (!bar.Success) continue;
                int[] times = [.. bar.Groups[2].Value.Split(' ').Select(int.Parse)], film = [.. example.Film(UiThemes.Aurora).Select(step => step.Milliseconds)];
                int pictures = PictureNumber().Matches(html).Select(m => m.Value).Distinct().Count();
                Assert.True(times.Length == pictures && bar.Groups[1].Value == $"{pictures}", $"{name}: {times.Length} times for {pictures} pictures");
                Assert.True(times.Sum() == film.Sum(), $"{name} takes {times.Sum()} ms on the page and {film.Sum()} ms in the terminal");
                if (film.Length <= 12) Assert.Equal(film, times);
            }
        }

        foreach (Match film in FilmText().Matches(site.Read("index.html")))
            Assert.Equal(int.Parse(film.Groups[1].Value), film.Groups[2].Value.Split(' ').Length);
        Assert.Contains("data-times=\"1400 1400 1400 2500\"", site.Read("dialog.html"));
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
        string part = ExampleStart().Split(html)[1];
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
        long all = Directory.GetFiles(site.Plain, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        int examples = Catalog.Catalog.All.Count;
        Assert.True(all < 1_000_000 + examples * 6_000, $"the site has {all:N0} bytes for {examples} examples");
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
        Assert.Contains("<h1>Use it from a shell</h1>", html);
        Assert.Contains("<p>Draw <em>tables</em> and <strong>charts</strong> in <code>zsh</code>, see <a href=\"https://github.com/fihorvat/Consolette/blob/main/docs/NEW_COMPONENT.md\">the guide</a> or <a href=\"https://github.com/fihorvat/Consolette/blob/main/README.md#speed\">the start</a>.</p>", html);
        Assert.Contains("<h2 id=\"install\"><a href=\"#install\">Install</a></h2>", html);
        Assert.Contains("<b class=\"m\">cui</b> table &lt; servers.csv   <b class=\"c\"># draws &lt;b&gt;</b></code></pre>", html);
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
        Assert.Contains("<a href=\"https://github.com/fihorvat/Consolette/blob/main/docs/GUIDE.md#small-programs\">", speed);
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
        Assert.Contains(Link, File.ReadAllText(Path.Combine(folder, "gallery.html"))); // the menu at the side has room for it
    }

    [Fact]
    public void Incomplete_and_strange_entries_break_nothing()
    {
        string folder = Path.Combine(site.Plain, "strange");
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
        Assert.Contains("Group &amp; more", File.ReadAllText(Path.Combine(folder, "gallery.html")));
    }

    [Fact]
    public void Code_keeps_its_text_when_it_gets_colors()
    {
        foreach (Example example in Catalog.Catalog.All)
        {
            string html = Catalog.Site.SiteText.Colored(example.Code, "csharp");
            Assert.Equal(example.Code, System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "</?b[^>]*>", "")));
        }

        Assert.Equal("<b class=\"k\">var</b> x = <b class=\"t\">UI</b>.<b class=\"m\">Line</b>(<b class=\"s\">&quot;a // b&quot;</b>); <b class=\"c\">// c</b>",
            Catalog.Site.SiteText.Colored("var x = UI.Line(\"a // b\"); // c", "cs"));
    }
}
