using System;
using System.IO;
using System.Linq;
using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>Verifies the generated site: one page per component, working links,
/// no empty examples, code blocks present for every example.</summary>
public class SiteGeneratorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "consolette-site-" + Guid.NewGuid().ToString("N")[..8]);

    public SiteGeneratorTests() => SiteGenerator.Generate(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Generates_a_page_per_component()
    {
        foreach (var component in Consolette.Showcase.Catalog.Catalog.Components)
        {
            string page = Path.Combine(_dir, component.ToLowerInvariant() + ".html");
            Assert.True(File.Exists(page), $"missing page for {component}");
        }
    }

    [Fact]
    public void Core_pages_exist()
    {
        foreach (var name in new[] { "index.html", "getting-started.html", "gallery.html", "themes.html", "site.css", "site.js" })
            Assert.True(File.Exists(Path.Combine(_dir, name)), $"missing {name}");
    }

    [Fact]
    public void All_internal_links_resolve()
    {
        foreach (var file in Directory.GetFiles(_dir, "*.html"))
        {
            string html = File.ReadAllText(file);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(html, @"href=""([a-z-]+\.html)"""))
                Assert.True(File.Exists(Path.Combine(_dir, m.Groups[1].Value)), $"{Path.GetFileName(file)}: broken link {m.Groups[1].Value}");
        }
    }

    [Fact]
    public void No_empty_examples()
    {
        foreach (var example in Consolette.Showcase.Catalog.Catalog.All)
        {
            var buffer = example.Render(Consolette.Theming.UiThemes.Aurora);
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
    public void Every_example_has_a_code_block()
    {
        foreach (var component in Consolette.Showcase.Catalog.Catalog.Components)
        {
            string html = File.ReadAllText(Path.Combine(_dir, component.ToLowerInvariant() + ".html"));
            int expected = Consolette.Showcase.Catalog.Catalog.ForComponent(component).Count;
            int actual = html.Split("<details").Length - 1;
            Assert.True(actual >= expected, $"{component}: {actual} code blocks for {expected} examples");
        }
    }
}
