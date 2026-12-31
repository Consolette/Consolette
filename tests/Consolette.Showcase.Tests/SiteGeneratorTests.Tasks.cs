using System.Net;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

// The page of docs/FEATURES.md: one line of code for every task.
public sealed partial class SiteGeneratorTests
{
    /// <summary>A small site with this page, as it is in the repository.</summary>
    /// <param name="missing">What the published package does not have yet. Nothing: nobody knows what was published.</param>
    private string SiteWithTasks(string name, params string[] missing)
    {
        string folder = Path.Combine(site.Plain, "..", name), file = Path.Combine(folder, "Consolette.xml");
        Directory.CreateDirectory(folder);
        if (missing.Length > 0) ReferenceTests.WriteOlder(file, missing);
        string text = File.ReadAllText(Path.Combine(Root, "docs", "FEATURES.md"));
        new SiteWriter(folder, [.. Entries.Where(entry => entry.Name == "Rule")], null, [("FEATURES.md", text), ("SHELLS.md", "# In your shell\n\nShort.")], released: missing.Length > 0 ? file : null).Write();
        return folder;
    }

    [Fact]
    public void Every_task_stands_with_its_line_of_code_on_one_page()
    {
        string folder = SiteWithTasks("tasks"), html = File.ReadAllText(Path.Combine(folder, "features.html")), text = File.ReadAllText(Path.Combine(folder, "features.md"));
        List<(string Task, string Code)> tasks = [.. SiteWriter.TasksIn(File.ReadAllText(Path.Combine(Root, "docs", "FEATURES.md")).ReplaceLineEndings("\n"))];
        Assert.True(tasks.Count > 250, $"{tasks.Count} tasks");
        Assert.Contains("<h1>What Consolette can do</h1><p class=\"lead\">One line of code for every task. ", html);
        foreach (var (task, code) in tasks)
        {
            Assert.Contains($"<td>{Catalog.Site.SiteMarkdown.Inline(task)}</td><td><code>{Catalog.Site.SiteText.Escape(code)}</code></td>", html);
            Assert.Contains($"\n| {task} | `{code.Replace("|", "\\|", StringComparison.Ordinal)}` | ", text);
        }

        // An assistant reads the list, and people find it on the start page: beside the components, not in the bar at the top.
        Assert.Contains("- [What Consolette can do](features.md): One line of code for every task. ", File.ReadAllText(Path.Combine(folder, "llms.txt")));
        string start = File.ReadAllText(Path.Combine(folder, "index.html"));
        Assert.Contains("programs.html\">Whole programs to copy</a> <a href=\"features.html\">One line for every task</a></p>", start);
        Assert.DoesNotContain("features.html", start[..start.IndexOf("</nav>", StringComparison.Ordinal)]);
        Assert.Equal(2, Regex.Count(start, "href=\"features.html\"")); // the other one is in the list of all pages
        Assert.DoesNotContain("features.html", site.Read("index.html")); // a site without this page has no link to it
        Assert.DoesNotContain(NextVersion, html + text);
    }

    [Fact]
    public void The_other_documents_of_the_list_are_on_GitHub()
    {
        const string Documents = "https://github.com/Consolette/Consolette/blob/main/docs/";
        string folder = SiteWithTasks("links"), html = File.ReadAllText(Path.Combine(folder, "features.html")), text = File.ReadAllText(Path.Combine(folder, "features.md"));
        Assert.Contains($"[Make your own]({Documents}EXTENDING.md)", text);
        Assert.Contains($"[In the browser]({Documents}GUIDE.md#in-the-browser)", text);
        Assert.Contains($"<a href=\"{Documents}EXTENDING.md\">Make your own</a>", html);
        Assert.Contains($"<a href=\"{Documents}GUIDE.md#in-the-browser\">In the browser</a>", html);
        Assert.DoesNotMatch(@"\]\([A-Z]+\.md", text);
        Assert.Contains("`new Markdown(\"![Our logo](logo.png)\").Pictures(\".\").Print()`", text); // this is code
    }

    /// <summary>The list describes the newest code. Who takes the package has to see which tasks it cannot do yet, in C# and in the shell.</summary>
    [Fact]
    public void A_task_that_needs_the_next_version_has_a_mark()
    {
        string folder = SiteWithTasks("tasks-marked", "P:Consolette.UI.WindowTitle", "P:Consolette.TerminalInfo.Agent");
        string html = File.ReadAllText(Path.Combine(folder, "features.html")), text = File.ReadAllText(Path.Combine(folder, "features.md"));
        string[] later = ["Pictures in a full window", "The title of the window", "The same for an AI agent in a terminal", "Rows from a script under headings"];
        Assert.Equal(later.Order(), Regex.Matches(html, "<tr><td>([^<]*) <small class=\"soon\"[^>]*>next version</small></td>").Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).Order());
        Assert.Equal(later.Order(), Regex.Matches(text, @"(?m)^\| (.*?) \(next version\) \| `").Select(m => m.Groups[1].Value).Order());
        Assert.Contains("“next version” is not in the package on nuget.org yet.</p>", html);
        Assert.Contains("\n\nWhat says “next version” is not in the package on nuget.org yet.\n", text);
        Assert.DoesNotContain("Only in the next version", html + text);
    }
}
