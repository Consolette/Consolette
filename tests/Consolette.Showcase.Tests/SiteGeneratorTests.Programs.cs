using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Site;
using Xunit;

namespace Consolette.Showcase.Tests;

// The programs to copy on the site: their films and their files.
public sealed partial class SiteGeneratorTests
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

    /// <summary>The files as they are in the repository.</summary>
    public static TheoryData<string> ProgramsToCopy => [.. Directory.GetFiles(Path.Combine(Root, "samples", "Programs"), "*.cs").Select(file => Path.GetFileNameWithoutExtension(file)).Order()];

    private static string FileOfProgram(string name) => Path.Combine(Root, "samples", "Programs", name + ".cs");

    private static string FilmOfProgram(string name) => Path.Combine(Root, "docs", "images", "programs", name + ".svg");

    [Theory]
    [MemberData(nameof(ProgramsToCopy))]
    public void Every_program_has_a_film_and_its_whole_file_on_the_page(string name)
    {
        string html = site.Read("programs.html"), code = File.ReadAllText(FileOfProgram(name)).Trim();
        ProgramToCopy program = ProgramToCopy.All().Single(program => program.Name == name);
        Assert.NotEqual("", program.Title);
        Assert.NotEqual("", program.Code.About); // the README says what a reader changes in it
        Assert.StartsWith($"dotnet run {name}.cs", program.Code.Run);

        Match file = FileText().Matches(html).Single(file => file.Groups[2].Value == name + ".cs");
        Assert.Equal(($"{name}-code", code), (file.Groups[1].Value, TextOf(file.Groups[3].Value)));
        Assert.Contains($"data-copy=\"{name}-code\"", html);
        Assert.Contains($"<h2 id=\"{name}\"><a href=\"#{name}\">{program.Title}</a></h2>", html);
        Assert.Contains($"\"programs.html#{name}\"", site.Read("search.js"));
        Assert.Contains($"```csharp\n{code}\n```", site.Read("programs.md"));

        string film = File.ReadAllText(FilmOfProgram(name));
        XElement picture = XDocument.Parse(film).Root!;
        Assert.Contains($"<img class=\"film\" src=\"programs/{name}.svg\" width=\"{picture.Attribute("width")!.Value}\" height=\"{picture.Attribute("height")!.Value}\"", html);
        Assert.Equal(film, site.Read($"programs/{name}.svg"));
    }

    /// <summary>The film was made by the program itself. When the program changes, it shows something that is no longer there.</summary>
    [Theory]
    [MemberData(nameof(ProgramsToCopy))]
    public void The_film_of_a_program_is_not_older_than_the_program(string name)
    {
        string mark = $"<!-- {name}.cs {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(FileOfProgram(name))))[..16]} -->";
        Assert.True(File.Exists(FilmOfProgram(name)) && File.ReadAllText(FilmOfProgram(name)).TrimEnd().EndsWith(mark, StringComparison.Ordinal),
            $"docs/images/programs/{name}.svg is old. Film it again: dotnet run tools/film.cs {name}");
        Assert.DoesNotContain("<script", File.ReadAllText(FilmOfProgram(name)));
    }

    [Fact]
    public void The_page_has_every_program_of_the_folder_and_no_other()
    {
        string[] names = [.. ProgramToCopy.All().Select(program => program.Name)];
        Assert.Equal(Directory.GetFiles(Path.Combine(Root, "samples", "Programs"), "*.cs").Select(file => Path.GetFileNameWithoutExtension(file)).Order(), names.Order());
        Assert.Equal(names, FileText().Matches(site.Read("programs.html")).Select(file => Path.GetFileNameWithoutExtension(file.Groups[2].Value)));
        Assert.Equal(names.Order(), Directory.GetFiles(Path.Combine(site.Plain, "programs")).Select(file => Path.GetFileNameWithoutExtension(file)).Order());
        foreach (string page in new[] { "index.html", "dashboards.html", "getting-started.html" }) Assert.Contains("href=\"programs.html\"", site.Read(page)[site.Read(page).IndexOf("<main", StringComparison.Ordinal)..]);
    }

    /// <summary>Who takes a program gets the package from nuget.org, so the page has to say when that is too old for it.</summary>
    [Fact]
    public void A_program_that_needs_the_next_version_says_so()
    {
        string folder = Path.Combine(site.Plain, "..", "programs-marked"), file = Path.Combine(folder, "Consolette.xml");
        Directory.CreateDirectory(folder);
        ReferenceTests.WriteOlder(file, "M:Consolette.GridPrompt`3.Follow(System.Boolean)", "M:Consolette.GridPrompt`3.Id(", "M:Consolette.TaskList.Undo(");
        new SiteWriter(folder, [.. Entries.Where(entry => entry.Name == "Rule")], null, [], released: file).Write();

        string html = File.ReadAllText(Path.Combine(folder, "programs.html")), text = File.ReadAllText(Path.Combine(folder, "programs.md"));
        Assert.Equal(["dashboard", "deploy", "logs"], Regex.Matches(html, "<h2 id=\"(\\w+)\"><a [^>]*>[^<]*</a> <small class=\"soon\"").Select(m => m.Groups[1].Value));
        Assert.Equal(3, Regex.Count(html, "It needs the next version of the package\\."));
        Assert.Equal(3, Regex.Count(text, "(?m)^## .* \\(next version\\)$"));
        Assert.DoesNotContain("next version", site.Read("programs.html"));
    }
}
