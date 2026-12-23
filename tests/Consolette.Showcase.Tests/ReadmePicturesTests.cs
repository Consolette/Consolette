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
        foreach ((string name, string svg) in ReadmePictures.All)
        {
            string file = Path.Combine(Root, "docs", "images", name + ".svg");
            Assert.True(File.Exists(file) && File.ReadAllText(file).ReplaceLineEndings("\n") == svg,
                $"docs/images/{name}.svg is old. Draw it again: dotnet run --project samples/Consolette.Showcase -c Release -- --pictures docs/images");
        }
    }

    [Fact]
    public void EveryPicture_IsAWholeXmlFile_WithATitle()
    {
        foreach ((string name, string svg) in ReadmePictures.All)
            Assert.False(string.IsNullOrWhiteSpace(XDocument.Parse(svg).Root!.Elements().First(e => e.Name.LocalName == "title").Value), name);
    }

    [Fact]
    public void TheReadme_ShowsEveryPicture_AndNoOther()
    {
        string readme = File.ReadAllText(Path.Combine(Root, "README.md"));
        var shown = Regex.Matches(readme, @"!\[[^\]]{20,}\]\(docs/images/(\w+)\.svg\)").Select(m => m.Groups[1].Value);
        Assert.Equal(ReadmePictures.All.Select(p => p.Name).Append(ReadmeFilm.Name).Order(), shown.Order());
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
