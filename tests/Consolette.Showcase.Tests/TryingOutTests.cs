using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Consolette.Playground;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Site;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// A site with a small folder that looks like the published samples/Consolette.Web. The real program is tried out by
/// tests/site/play_check.py in a browser.
/// </summary>
public sealed class PlayableSite : IDisposable
{
    public const string Words = "This is the program. It is so long that packing makes it smaller, smaller, smaller, smaller.";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "consolette-play-" + Guid.NewGuid().ToString("N")[..8]);

    public string Folder { get; }

    public PlayableSite()
    {
        string framework = Directory.CreateDirectory(Path.Combine(_root, "program", "wwwroot", "_framework")).FullName;
        File.WriteAllText(Path.Combine(framework, "dotnet.js"), "const files = [\"dotnet.native.1.js\", \"App.2.wasm\"];");
        File.WriteAllText(Path.Combine(framework, "dotnet.native.1.js"), "export { };");
        File.WriteAllText(Path.Combine(framework, "App.2.wasm"), Words);
        File.WriteAllText(Path.Combine(framework, "App.old.wasm"), "from the last version");

        Folder = Path.Combine(_root, "site");
        Directory.CreateDirectory(Path.Combine(Folder, "play"));
        File.WriteAllText(Path.Combine(Folder, "play", "App.older.wasm.bin"), "from the last site");
        SiteGenerator.Generate(Folder, texts: [], program: Path.Combine(_root, "program"));
    }

    public string Read(string file) => File.ReadAllText(Path.Combine(Folder, file));

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }
}

/// <summary>The parts of the site that let people try the components out: only with the program, and then everywhere.</summary>
public sealed partial class TryingOutTests(GeneratedSite still, PlayableSite site) : IClassFixture<GeneratedSite>, IClassFixture<PlayableSite>
{
    [GeneratedRegex("<(?:a|link|script|img)\\b[^>]*?\\b(?:href|src)=\"([^\"#]*)(?:#([^\"]*))?\"")] private static partial Regex LinkText();
    [GeneratedRegex("\\bid=\"([^\"]+)\"")] private static partial Regex IdText();
    [GeneratedRegex("new RegExp\\((\".*\"), 'gs'\\)")] private static partial Regex WordsText();
    [GeneratedRegex("data-play=\"([^\"]+)\"")] private static partial Regex PlayText();

    /// <summary>The components with a knob or a key, the same ones as in the showcase. "Recipes" is a page of examples, and "Browser" needs a computer of its own.</summary>
    private static IEnumerable<string> Playable => Playbook.Components.Where(PlayPanel.Has);

    private static string PageOf(string component) => SiteGenerator.FileOf(component);

    [Fact]
    public void Without_the_program_nothing_promises_it()
    {
        Assert.False(File.Exists(Path.Combine(still.Plain, "playground.html")));
        Assert.False(File.Exists(Path.Combine(still.Plain, "play.js")));
        Assert.False(File.Exists(Path.Combine(still.Plain, "play.css")));
        Assert.False(Directory.Exists(Path.Combine(still.Plain, "play")));
        foreach (string file in Directory.GetFiles(still.Plain, "*.html"))
            foreach (string part in new[] { "data-start", "data-living", "data-play", "id=\"try\"", "playground.html" })
                Assert.False(File.ReadAllText(file).Contains(part, StringComparison.Ordinal), $"{Path.GetFileName(file)} has {part}");
    }

    [Fact]
    public void Every_component_has_the_button()
    {
        foreach (string component in Playable)
        {
            string html = site.Read(PageOf(component));
            Assert.True(html.Contains($"data-component=\"{component}\"", StringComparison.Ordinal), $"{component} has no place for the living component");
            Assert.Contains("<button type=\"button\" class=\"button\" data-start>Try it</button>", html, StringComparison.Ordinal);
        }

        string[] without = ["Browser", "Recipes"];
        Assert.Equal(without, Playbook.Components.Except(Playable).Order(StringComparer.Ordinal));
        foreach (string component in without) Assert.DoesNotContain("data-start", site.Read(PageOf(component)), StringComparison.Ordinal);
    }

    [Fact]
    public void The_button_is_hidden_until_the_script_knows_that_the_browser_can_do_it()
    {
        string html = site.Read(PageOf("Table"));
        Assert.Contains("<p class=\"start\" data-living-only hidden>", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Try it\" hidden></section>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void No_page_loads_the_program_by_itself()
    {
        foreach (string file in Directory.GetFiles(site.Folder, "*.html"))
        {
            string html = File.ReadAllText(file);
            Assert.False(html.Contains("play.js", StringComparison.Ordinal) || html.Contains("dotnet", StringComparison.Ordinal) && html.Contains("play/", StringComparison.Ordinal), file);
        }
    }

    [Fact]
    public void The_playground_lists_every_component_and_is_in_every_menu()
    {
        string html = site.Read("playground.html");
        Assert.Equal(Playable.Order(StringComparer.Ordinal), PlayText().Matches(html).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal));
        Assert.Contains("data-first=\"Table\"", html, StringComparison.Ordinal);
        foreach (string component in SiteWriter.Starts) Assert.Contains($"<a class=\"thumb\" href=\"#{SiteGenerator.FileOf(component)[..^".html".Length]}\">", html, StringComparison.Ordinal);
        Assert.Contains("id=\"filter\"", html, StringComparison.Ordinal);
        foreach (string file in Directory.GetFiles(site.Folder, "*.html"))
            Assert.True(File.ReadAllText(file).Contains("href=\"playground.html#try\"", StringComparison.Ordinal), $"{Path.GetFileName(file)} has no link to the playground");
    }

    [Fact]
    public void All_links_and_addresses_are_good()
    {
        Dictionary<string, string> pages = Directory.GetFiles(site.Folder, "*.html").ToDictionary(f => Path.GetFileName(f)!, File.ReadAllText);
        Dictionary<string, List<string>> ids = pages.ToDictionary(p => p.Key, p => IdText().Matches(p.Value).Select(m => m.Groups[1].Value).ToList());
        HashSet<string> plays = [.. Playable.Select(component => Path.GetFileNameWithoutExtension(PageOf(component)))]; // the playground opens them: playground.html#table
        foreach (var (page, html) in pages)
        {
            Assert.True(ids[page].Count == ids[page].Distinct().Count(), $"{page} has an address twice");
            foreach (Match m in LinkText().Matches(html))
            {
                string link = m.Groups[1].Value, part = m.Groups[2].Value;
                if (link.StartsWith("https:", StringComparison.Ordinal) || link.StartsWith("data:", StringComparison.Ordinal)) continue;
                string file = link.Length == 0 ? page : link;
                Assert.True(File.Exists(Path.Combine(site.Folder, file)), $"{page}: broken link {link}");
                if (part.Length > 0) Assert.True(ids[file].Contains(part.Split('?')[0]) || file == "playground.html" && plays.Contains(part), $"{page}: no part {part} in {file}");
            }
        }
    }

    [Fact]
    public void A_look_opens_in_the_living_component()
    {
        string html = site.Read(PageOf("Table"));
        IReadOnlyList<string> looks = Playbook.Open("Table").Knobs.First(k => k.Name == "Style").Choices;
        Assert.True(looks.Count > 5);
        foreach (string look in looks) Assert.Contains($"href=\"#try?Style={look}\" aria-label=\"Try the look {look}\" data-living-only hidden>Try</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("#try?", still.Read(PageOf("Table")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_program_is_packed_and_has_no_old_files()
    {
        string play = Path.Combine(site.Folder, "play");
        Assert.Equal(["App.2.wasm.bin", "dotnet.js", "dotnet.native.1.js"], Directory.GetFiles(play).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        using var packed = new GZipStream(File.OpenRead(Path.Combine(play, "App.2.wasm.bin")), CompressionMode.Decompress);
        Assert.Equal(PlayableSite.Words, new StreamReader(packed).ReadToEnd());
    }

    [Fact]
    public void Code_has_the_same_colors_in_the_page_and_in_the_script()
    {
        string words = WordsText().Match(site.Read("play.js")).Groups[1].Value;
        Assert.Equal(SiteText.CSharpWords, JsonSerializer.Deserialize<string>(words));
    }

    [Fact]
    public void A_folder_without_the_program_says_how_to_make_it()
    {
        string empty = Path.Combine(Path.GetTempPath(), "consolette-no-program");
        var error = Assert.Throws<ArgumentException>(() => SiteGenerator.Generate(Path.Combine(empty, "site"), program: empty));
        Assert.Contains("dotnet publish samples/Consolette.Web -c Release -o " + empty, error.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(empty)); // nothing was written
    }

    /// <summary>The start page shows the short way to ask, the playground the long one in which everything can be changed.</summary>
    [Fact]
    public void The_living_example_of_the_start_page_is_the_question_of_the_playground()
    {
        PlaySession play = Playbook.Open("Select");
        Example living = SiteWriter.Living;
        Assert.Equal(play.ToText(60).TrimEnd(), living.Build(ThemeNames.All[0].Theme).ToText(60).TrimEnd());
        Assert.Equal("var city = UI.Select(\"Which city?\", cities);", living.Code);
        Assert.Contains($"(\"Which city?\")\n    .Items({string.Join(", ", SampleData.cities.Select(city => $"\"{city}\""))})", play.Code, StringComparison.Ordinal);
        Assert.Contains("data-living=\"Select\"", site.Read("index.html"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ the picture in the page

    [Theory]
    [InlineData("a <b> & \"c\"", "a &lt;b&gt; &amp; &quot;c&quot;")]
    [InlineData("a 漢 b", "a <i class=\"w\">漢</i> b")]
    [InlineData("✓ ok", "<i>✓</i> ok")]
    [InlineData("│ ─ é ж", "│ ─ é ж")]
    public void Rare_characters_get_a_cell_of_their_own(string text, string expected)
    {
        var html = new StringBuilder();
        HtmlCells.Append(html, text);
        Assert.Equal(expected, html.ToString());
    }

    [Theory]
    [InlineData("<pre><span style=\"color:#fff;\">a &lt;b&gt; ✓</span>\n</pre>", "<pre><span style=\"color:#fff;\">a &lt;b&gt; <i>✓</i></span>\n</pre>")]
    [InlineData("██▀x▄", "<b class=u8>██</b><b class=o4>▀</b>x<b class=u4>▄</b>")]
    [InlineData("▁▇", "<b class=u1>▁</b><b class=u7>▇</b>")]
    [InlineData("▉▌▏▐", "<b class=l7>▉</b><b class=l4>▌</b><b class=l1>▏</b><b class=r4>▐</b>")]
    [InlineData("▔▕▖▟", "<b class=o1>▔</b><b class=r1>▕</b><b class=q6>▖</b><b class=qf>▟</b>")]
    [InlineData("", "")]
    public void Blocks_become_colors_and_tags_stay(string html, string expected) => Assert.Equal(expected, HtmlCells.Straight(html));

    [Fact]
    public void The_text_of_every_picture_stays_the_same()
    {
        foreach (string component in Playbook.Components)
        {
            string html = Playbook.Open(component).Html(60);
            Assert.True(TextOf(html) == TextOf(HtmlCells.Straight(html)), component);
        }

        static string TextOf(string html) => System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", ""));
    }
}
