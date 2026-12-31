using System.Text.RegularExpressions;
using System.Xml.Linq;
using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The pictures of README.md show what the library draws today, not what it drew some months ago.</summary>
public class ReadmePicturesTests
{
    private static string Root
    {
        get
        {
            string folder = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(folder, "Consolette.slnx"))) folder = Path.GetDirectoryName(folder)!;
            return folder;
        }
    }

    [Fact]
    public void EveryPicture_IsTheOneInTheRepository()
    {
        foreach ((string name, string svg) in ReadmePictures.All.Concat(ReadmeLogo.All).Append(("icon", SquareLogo.Svg)))
        {
            string file = Path.Combine(Root, "docs", "images", name + ".svg");
            Assert.True(File.Exists(file) && File.ReadAllText(file).ReplaceLineEndings("\n") == svg,
                $"docs/images/{name}.svg is old. Draw it again: dotnet run --project samples/Consolette.Showcase -c Release -- --pictures docs/images");
        }
    }

    [Fact]
    public void EveryPicture_IsAWholeXmlFile_WithATitle()
    {
        foreach ((string name, string svg) in ReadmePictures.All.Concat(ReadmeLogo.All).Append(("icon", SquareLogo.Svg)))
            Assert.False(string.IsNullOrWhiteSpace(XDocument.Parse(svg).Root!.Elements().First(e => e.Name.LocalName == "title").Value), name);
    }

    [Fact]
    public void TheReadmeAndTheGuide_ShowEveryPicture_AndNoOther()
    {
        string[] shown = [.. Shown("README.md", "docs/images/"), .. Shown("docs/GUIDE.md", "images/")];
        Assert.Equal(ReadmePictures.All.Select(p => p.Name).Append(ReadmeFilm.Name).Order(), shown.Distinct().Order());

        static IEnumerable<string> Shown(string page, string folder) =>
            Regex.Matches(File.ReadAllText(Path.Combine(Root, page)), $@"!\[[^\]]{{20,}}\]\({folder}(\w+)\.svg\)").Select(m => m.Groups[1].Value);
    }

    [Fact]
    public void TheLogo_IsMadeForADarkAndALightPage()
    {
        string readme = File.ReadAllText(Path.Combine(Root, "README.md"));
        Assert.Contains("(prefers-color-scheme: dark)\" srcset=\"docs/images/logo-dark.svg\"", readme);
        Assert.Contains("alt=\"Consolette\" src=\"docs/images/logo-light.svg\"", readme);
        XElement[] logos = [.. ReadmeLogo.All.Select(logo => XDocument.Parse(logo.Svg).Root!)];
        Assert.Single(logos.Select(logo => logo.Attribute("viewBox")!.Value).Distinct());
        Assert.All(logos, logo =>
        {
            // No window and no page behind the letters, and nothing moves for somebody who does not want it.
            Assert.DoesNotContain(logo.Descendants(), e => e.Name.LocalName == "rect");
            Assert.Contains("prefers-reduced-motion", logo.ToString());
            Assert.DoesNotContain("script", logo.ToString());
        });
    }

    /// <summary>A package cannot show an SVG, so its icon is a PNG of the same logo.</summary>
    [Theory]
    [InlineData(31, 123, "#5ee7d6"), InlineData(144, 56, "#f472b6"), InlineData(200, 192, "#fbbf24"), InlineData(120, 120, "#0b0f1a")]
    public void TheIconOfThePackages_IsTheSquareLogo(int x, int y, string color)
    {
        Assert.Contains($"\"{color}\"", SquareLogo.Svg);
        Assert.Equal((256, 256), Icon().Pixels);
        Assert.Contains(color, Icon().Cut(x - 4, y - 4, 8, 8).ToSvg(8));
        Assert.Contains("#fedcba", Icon().Cut(0, 0, 8, 8).On("#fedcba").ToSvg(8)); // nothing in the round corners

        static Picture Icon() => Picture.Load(Path.Combine(Root, "docs", "images", "icon.png"));
    }

    [Fact]
    public void TheNumberOfComponents_IsRight() =>
        Assert.Contains($" {Catalog.Catalog.Components.Count} components", File.ReadAllText(Path.Combine(Root, "README.md")));

    /// <summary>The links of the head are HTML, because Markdown cannot stand in the middle.</summary>
    [Fact]
    public void EveryLinkInTheHeadOfTheReadme_LeadsSomewhere()
    {
        string[] links = [.. Regex.Matches(File.ReadAllText(Path.Combine(Root, "README.md")), "(?:href|src|srcset)=\"(?!https?:)([^\"]+)\"").Select(m => m.Groups[1].Value)];
        Assert.True(links.Length >= 6, $"{links.Length} links");
        Assert.All(links, link => Assert.True(File.Exists(Path.Combine(Root, link)), link));
    }

    /// <summary>What nuget.org shows can never be changed for a version that is out.</summary>
    [Theory]
    [InlineData("README.md"), InlineData("docs/GUIDE.md"), InlineData("src/Consolette/Consolette.csproj")]
    public void TheNumberOfThemes_IsRight(string file) =>
        Assert.Equal($"{UiThemes.All.Count} themes", Regex.Match(File.ReadAllText(Path.Combine(Root, file)), @"\d+ themes").Value);

    /// <summary>A link to a heading or a file that does not exist helps nobody.</summary>
    [Theory]
    [InlineData("README.md"), InlineData("CONTRIBUTING.md"), InlineData("AGENTS.md"), InlineData("CHANGELOG.md"), InlineData("docs/GUIDE.md"), InlineData("docs/FEATURES.md"), InlineData("docs/EXTENDING.md")]
    [InlineData("docs/NEW_COMPONENT.md"), InlineData("docs/SHELLS.md"), InlineData("docs/WORDS.md"), InlineData("docs/DECISIONS.md"), InlineData("samples/Programs/README.md")]
    public void EveryLink_LeadsSomewhere(string page)
    {
        string file = Path.Combine(Root, page);
        foreach (Match link in Regex.Matches(Regex.Replace(File.ReadAllText(file), "(?s)```.*?```|`[^`\n]*`", "code"), @"\]\((?!https?:)([^)#\s]*)(?:#([^)\s]+))?\)"))
        {
            string target = link.Groups[1].Value is { Length: > 0 } path ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, path)) : file;
            Assert.True(File.Exists(target) || Directory.Exists(target), $"{page}: {link.Value}");
            if (link.Groups[2].Success) Assert.True(Headings(target).Contains(link.Groups[2].Value), $"{page}: {link.Value} has no such heading");
        }

        static IEnumerable<string> Headings(string markdown) => Regex.Matches(File.ReadAllText(markdown), "^#+ (.+)$", RegexOptions.Multiline)
            .Select(m => Regex.Replace(m.Groups[1].Value.Trim().ToLowerInvariant(), "[^a-z0-9 -]", "").Replace(' ', '-'));
    }

    [Fact]
    public void TheFilm_EndsWithWhatTheProgramShowsToday()
    {
        // The work in the film takes real time, so its numbers are never the same twice. The words are.
        string svg = File.ReadAllText(Path.Combine(Root, "docs", "images", ReadmeFilm.Name + ".svg"));
        string inFile = string.Concat(XDocument.Parse(svg).Root!.DescendantNodes().OfType<XText>().Select(text => text.Value + " "));
        string[] words = [.. Regex.Matches(ReadmeFilm.Take(0.05).ToString(), @"\p{L}{2,}").Select(m => m.Value).Distinct()];

        Assert.Contains("Production", words);
        Assert.Contains("Answers", words);
        Assert.All(words, word => Assert.Contains(word, inFile));
        Assert.DoesNotContain("<script", svg);
    }
}
