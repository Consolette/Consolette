using System.Text.RegularExpressions;
using Consolette.Playground;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Site;
using Xunit;

namespace Consolette.Showcase.Tests;

// The look that all pages share: the start page, the first part of a page, code, and the colors that a theme gives to the page itself.
public sealed partial class SiteGeneratorTests
{
    [GeneratedRegex("<label style=\"([^\"]*)\"><input type=\"radio\" name=\"pad\" value=\"([^\"]+)\"><span>\\2</span><pre aria-hidden=\"true\" class=\"term\">(.*?)</pre></label>", RegexOptions.Singleline)] private static partial Regex WallText();
    [GeneratedRegex("(--[\\w-]+):([^;}]+)")] private static partial Regex TokenText();

    // ------------------------------------------------------------------ the start page

    [Fact]
    public void The_start_page_begins_with_the_name_in_the_letters_of_the_library()
    {
        string html = site.Read("index.html"), mark = html[html.IndexOf("<div class=\"mark cells\" aria-hidden=\"true\"", StringComparison.Ordinal)..html.IndexOf("<div class=\"pitch\">", StringComparison.Ordinal)];
        using IDisposable scope = ThemeManager.Use(UiThemes.Aurora);
        Assert.Equal(new Banner("CONSOLETTE").Style(BannerStyles.Depth).ToText(124).TrimEnd(), string.Join('\n', TextOf(mark).Split('\n').Select(row => row.TrimEnd())).TrimEnd());
        Assert.Contains("<h1>Your console can look like this.</h1>", html); // the large letters are only a picture for a screen reader
    }

    [Fact]
    public void The_start_page_leads_everywhere_and_counts_right()
    {
        string html = site.Read("index.html");
        int components = Catalog.Catalog.Components.Count, themes = ThemeNames.All.Count;
        Assert.Contains($"<a href=\"components.html\">{components} components</a>", html);
        Assert.Contains($"<h2 id=\"themes\"><a href=\"#themes\">{themes} themes</a></h2>", html);
        Assert.Contains($"<h2 id=\"components\"><a href=\"#components\">{components} components</a></h2>", html);
        foreach (string file in new[] { "getting-started.html", "components.html", "dashboards.html", "themes.html" }) Assert.Contains($"href=\"{file}", html[html.IndexOf("<main", StringComparison.Ordinal)..]);
        foreach (string name in SiteWriter.Chosen) Assert.Contains($"<a class=\"thumb\" href=\"{SiteGenerator.FileOf(name)}\">", html);
    }

    [Fact]
    public void The_start_page_has_a_window_for_every_theme_in_its_own_colors()
    {
        MatchCollection labels = WallText().Matches(site.Read("index.html"));
        Assert.Equal(ThemeNames.All.Select(theme => theme.Name), labels.Select(label => label.Groups[2].Value));
        foreach (Match label in labels)
        {
            // The page says "UiThemes.Aurora", and site.js puts the name of the chosen theme there.
            string name = label.Groups[2].Value.Replace(" ", "");
            UiTheme theme = Assert.IsType<UiTheme>(typeof(UiThemes).GetProperty(name)?.GetValue(null), exactMatch: false);
            Assert.Contains($"--bg:{ThemePaint.Of(theme).Page};", label.Groups[1].Value);
            Assert.True(TextOf(label.Groups[3].Value).Any(c => c > ' '), $"{name} has no picture");
        }
    }

    /// <summary>tests/docs/check_code.py runs the lines with the real command and compares what they print.</summary>
    [Fact]
    public void The_start_page_shows_lines_for_a_shell()
    {
        string html = site.Read("index.html");
        foreach (Example line in ShellLines.All)
        {
            int start = html.IndexOf($"<div class=\"example pane\" id=\"{SiteText.Slug(line.Name)}\" data-shell>", StringComparison.Ordinal);
            Assert.True(start > 0, line.Name);
            string pane = html[start..html.IndexOf("</pre></div></div>", start, StringComparison.Ordinal)];
            Assert.Contains(line.Code, TextOf(pane));
            Assert.Contains("cui ", line.Code);
        }
    }

    // ------------------------------------------------------------------ all pages

    [Fact]
    public void Every_page_begins_on_the_ground_of_the_theme()
    {
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            string html = File.ReadAllText(file), main = html[html.IndexOf("<main", StringComparison.Ordinal)..];
            Assert.True(Regex.IsMatch(main, "^<main id=\"content\">\n<(section|div) class=\"[\\w ]*\\bground\\b[\\w ]*\">"), $"{Path.GetFileName(file)}: {main[..80]}");
            Assert.True(main.IndexOf("<h1", StringComparison.Ordinal) > 0, $"{Path.GetFileName(file)} has no title");
        }
    }

    [Fact]
    public void The_bar_of_the_browser_has_the_ground_of_the_theme()
    {
        string ground = ThemePaint.Of(ThemeNames.All[0].Theme).Page;
        Assert.All(Directory.GetFiles(site.Online, "*.html"), file => Assert.Contains($"<meta name=\"theme-color\" content=\"{ground}\">", File.ReadAllText(file)));
    }

    /// <summary>Other servers show it beside a link. They need the whole address, so a site without one has no such picture.</summary>
    [Fact]
    public void A_link_to_a_page_has_a_picture()
    {
        Assert.False(File.Exists(Path.Combine(site.Plain, LinkPicture.Name)));
        Assert.DoesNotContain("og:image", site.Read("index.html"));
        Assert.DoesNotContain("og:image", site.ReadOnline("404.html"));
        foreach (string file in new[] { "index.html", "table.html" })
        {
            Assert.Contains($"<meta property=\"og:image\" content=\"https://example.com/Consolette/{LinkPicture.Name}\">", site.ReadOnline(file));
            Assert.Contains("<meta name=\"twitter:card\" content=\"summary_large_image\">", site.ReadOnline(file));
        }

        byte[] picture = File.ReadAllBytes(Path.Combine(site.Online, LinkPicture.Name));
        UiColor[] dots = LinkPicture.Dots();
        Assert.Equal((LinkPicture.Width, LinkPicture.Height), Picture.From(picture).Pixels);
        Assert.Equal(Picture.From(LinkPicture.Width, LinkPicture.Height, (x, y) => dots[y * LinkPicture.Width + x]).ToSvg(100), Picture.From(picture).ToSvg(100));
        Assert.InRange(picture.Length, 1, 20_000);
    }

    [Fact]
    public void The_picture_for_links_is_the_name_above_a_curve() =>
        Assert.Equal("""



               █████╗ ████╗ ███╗ ██╗ █████╗ ████╗ ██╗    ██████╗██████╗██████╗██████╗
              ██╔═══╝██╔═██╗████╗██║██╔═══╝██╔═██╗██║    ██╔═══╝╚═██╔═╝╚═██╔═╝██╔═══╝
              ██║    ██║ ██║██╔████║╚████╗ ██║ ██║██║    ████╗    ██║    ██║  ████╗
              ██║    ██║ ██║██║╚███║ ╚══██╗██║ ██║██║    ██╔═╝    ██║    ██║  ██╔═╝
              ╚█████╗╚████╔╝██║ ╚██║█████╔╝╚████╔╝██████╗██████╗  ██║    ██║  ██████╗
               ╚════╝ ╚═══╝ ╚═╝  ╚═╝╚════╝  ╚═══╝ ╚═════╝╚═════╝  ╚═╝    ╚═╝  ╚═════╝


                          ▄▆██▆▅▁                                               ▄▅▃
                        ▃████████▄                 ▃▆█▇▆▄                     ▃█████▄
                      ▂▇███████████▃             ▄████████▃                 ▁▆███████▇▂
                    ▁▅██████████████▇▃         ▃▇██████████▇▂              ▄███████████
                   ▄███████████████████▅▃▁ ▁▃▅███████████████▅           ▂▇████████████
                 ▃▇████████████████████████████████████████████▄▁      ▂▅██████████████
              ▂▅█████████████████████████████████████████████████▆▄▂▄▅▇████████████████
            ▆██████████████████████████████████████████████████████████████████████████
            ███████████████████████████████████████████████████████████████████████████
            """, ScreenText.Plain(LinkPicture.Draw(UiThemes.Aurora)));

    /// <summary>The ground, both ends of the name, a line behind a letter and the gap beside it, the edge of a half block, and the last row.</summary>
    [Theory]
    [InlineData(4, 4, "#0f1220"), InlineData(34, 130, "#5eead4"), InlineData(1150, 100, "#f174b9"), InlineData(138, 101, "#3f828c"), InlineData(134, 111, "#0f1220")]
    [InlineData(226, 357, "#0f1220"), InlineData(226, 358, "#f472b6"), InlineData(600, 629, "#5eead4")]
    public void The_picture_for_links_has_the_colors_of_the_library(int x, int y, string color) =>
        Assert.Equal(UiColor.Parse(color), LinkPicture.Dots()[y * LinkPicture.Width + x]);

    [Fact]
    public void A_component_opens_with_its_best_example()
    {
        foreach (string component in Catalog.Catalog.Components.Where(name => name != "Themes")) // this page shows the same picture for every theme
        {
            string html = site.Read(SiteGenerator.FileOf(component)), opening = html[html.IndexOf("<div class=\"example opening\"", StringComparison.Ordinal)..html.IndexOf("<div class=\"body\"", StringComparison.Ordinal)];
            Assert.Contains($"<h1>{component}</h1>", opening);
            Assert.Equal(1, opening.Split("<details class=\"code\"").Length - 1);
            Assert.Contains("<pre class=\"term\"", opening);
        }
    }

    [Fact]
    public void Pages_of_text_have_the_width_of_all_others()
    {
        // The list of the parts of a page once stood outside of the window.
        foreach (string file in new[] { "getting-started.html", "shells.html" })
        {
            string html = site.ReadOnline(file);
            int body = html.IndexOf("<div class=\"body\">", StringComparison.Ordinal);
            Assert.True(body > 0 && html.IndexOf("<div class=\"text\">", body, StringComparison.Ordinal) > body, file);
        }
    }

    [Fact]
    public void Every_block_of_code_can_be_copied()
    {
        Assert.Equal("<div class=\"codebox one\">", SiteMarkdown.CodeBox("ls", "sh")[..25]);
        Assert.Equal("<div class=\"codebox\">", SiteMarkdown.CodeBox("ls\ncd ..\n", "sh")[..21]);
        Assert.Contains(">ls</", SiteMarkdown.CodeBox("ls\n", "sh")); // the last line has no empty one below it
        foreach (string file in Directory.GetFiles(site.Online, "*.html"))
        {
            string html = File.ReadAllText(file);
            int boxes = html.Split("codebox").Length - 1, buttons = html.Split("class=\"copybtn\"").Length - 1;
            Assert.True(buttons >= boxes, $"{Path.GetFileName(file)} has {boxes} blocks of code and {buttons} buttons");
        }
    }

    [Fact]
    public void Every_block_of_a_picture_is_drawn_by_the_page()
    {
        string css = site.Read("site.css");
        const string Blocks = "▀▁▂▃▄▅▆▇█▉▊▋▌▍▎▏▐▔▕▖▗▘▙▚▛▜▝▞▟";
        Assert.Equal(Blocks.Length, Blocks.Select(HtmlCells.BlockClass).Distinct().Count());
        foreach (char block in Blocks)
        {
            Assert.True(HtmlCells.Blocks.Contains(block));
            Assert.Contains($"pre .{HtmlCells.BlockClass(block)} {{ background", css);
        }

        foreach (char other in "░▒▓■━│a ") Assert.Equal("", HtmlCells.BlockClass(other));
    }

    // ------------------------------------------------------------------ the colors of the page

    /// <summary>Links, code and the text on the ground of a theme are readable in all themes, on a light page and on a dark one.</summary>
    [Fact]
    public void Every_theme_can_be_read_on_every_page()
    {
        foreach ((string name, UiTheme theme) in ThemeNames.All)
        {
            Dictionary<string, string> tokens = TokenText().Matches(site.Read($"themes/{SiteText.Slug(name)}.css")).DistinctBy(m => m.Groups[1].Value).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
            void Reads(string text, string paper) =>
                Assert.True(UiTheme.Contrast(UiColor.Parse(tokens[text]), UiColor.Parse(tokens[paper])) >= 4.5, $"{name}: {text} {tokens[text]} on {paper} {tokens[paper]}");

            Assert.Equal(theme.IsLight ? "light" : "dark", tokens["--ground"]);
            Assert.Equal(tokens["--bg"], tokens[theme.IsLight ? "--light" : "--dark"]); // the ground goes over into the page of the same kind
            Reads("--fg", "--bg");
            Reads("--loud", "--bg");
            Reads("--mute", "--bg");
            foreach (string kind in new[] { "", "-m", "-s", "-n" })
            {
                Reads("--day" + kind, "--light");
                Reads("--night" + kind, "--dark");
            }

            Assert.All(Enumerable.Range(0, 4), i => Assert.StartsWith("#", tokens[$"--p{i}"]));
        }
    }
}
