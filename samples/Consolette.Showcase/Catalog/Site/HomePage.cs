using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Playground.Dashboards;
using Consolette.Rendering;
using Consolette.Showcase.Catalog.Site;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

// The start page: the name in the letters of the library, a dashboard that lives, single lines of code beside what they print, all themes,
// some components, the shell and the speed.
internal sealed partial class SiteWriter
{
    /// <summary>The components that the start page shows with a picture.</summary>
    internal static readonly string[] Chosen =
    [
        "Heatmap", "Tree", "Gauge", "Calendar", "Callout", "FlowChart", "TaskList", "ColumnChart", "Timeline", "CodeBlock", "StatCard", "Form", "LineChart", "Sparkline", "Layout",
    ];

    /// <summary>What a line of code prints. The code is on the page as large as a title, and it is compiled and run like every other.</summary>
    private static IReadOnlyList<Example> Prints =>
    [
        Example.Of("Home", "Show a list", "The properties become columns, and numbers go to the right.", () => Table.From(servers), code: "UI.Table(servers);"),
        Example.Of("Home", "Compare numbers", "", () => BarChart
            .From(servers, s => s.Name, s => s.Cpu)
            .Style(BarChartStyles.Gradient)),
        Living,
        Movie.Example("Home", "Show how far it is", "",
            """
            foreach (var file in UI.Track("Copy", files))
                Thread.Sleep(400); // your work
            """,
            wait => { foreach (FileItem _ in UI.Track("Copy", files)) wait(0.4); }),
        Example.Of("Home", "Show what went wrong", "Your own code comes first, and the rest is folded.", () => new ExceptionView(failure), code: "UI.Error(failure);"),
        Example.Of("Home", "Show what changed", "", () => DiffView.Of(before, after), code: "UI.Diff(before, after);"),
    ];

    private void HomePage()
    {
        string themes = ThemeNames.All.Count.ToString(CultureInfo.InvariantCulture);
        string description = $"A library for .NET that draws tables, charts, progress, questions and whole dashboards in the terminal, with one line of C# for each. {_topics.Count} components, {themes} themes.";
        Index("page", "Consolette", "index.html", "", "The start page", ["home", "start page", "about", "speed", "performance", "benchmark", "aot"]);
        var body = new StringBuilder("<section class=\"hero ground\"><div class=\"full\">").Append(Letters(ReadmeLogo.Text));
        body.Append("<div class=\"pitch\"><div><h1>Your console can look like this.</h1>")
            .Append("<p>Tables, charts, questions and whole dashboards for C#. You give the data, Consolette draws it.</p></div>")
            .Append("<div class=\"take\">").Append(InstallLine()).Append($"<p><a class=\"button\" href=\"getting-started.html\">Get started</a> <a href=\"{ComponentsFile}\">{_topics.Count} components</a></p></div></div>");
        body.Append(LiveWindow(LiveDashboard.All, "monitor")).Append("</div></section>\n");

        body.Append("<section class=\"lines cells\"><h2 id=\"lines\"><span>You write</span> <span>You get</span></h2>\n");
        foreach (Example line in Prints) body.Append(LineHtml(line, HasProgram && line == Living ? "Select" : null));
        body.Append("<div class=\"line\"><div class=\"head\">").Append(SampleDataHtml()).Append("</div></div></section>\n");

        body.Append(Wall(themes)).Append(Sheet()).Append(SpeedHtml()).Append(Shell()).Append(End);
        Page("index.html", "Beautiful console output in C#", description, body.ToString(), Kind.Home);
    }

    /// <summary>A line of code, and beside it what it prints.</summary>
    private string LineHtml(Example example, string? living = null)
    {
        SitePicture picture = Drawn(example);
        string id = SiteText.Slug(example.Name), text = example.Description.Length == 0 ? "" : $"<p class=\"desc\">{SiteText.Escape(example.Description)}</p>";
        return $"<div class=\"example line\" id=\"{id}\"{(picture.Frames > 1 ? TimesOf(picture) : "")}><div class=\"head\"><h3><span class=\"name\"><a href=\"#{id}\">{SiteText.Escape(example.Name)}</a></span></h3>{SiteMarkdown.CopyButton(example.Name)}"
            + $"<details class=\"code\" open><summary>Code</summary>{SiteText.Code(example.Code)}</details>{text}{(picture.Frames > 1 ? PlayButton(picture, example.Name) : "")}</div>{Screen(picture, living, example.Name)}</div>\n";
    }

    /// <summary>A small window for every theme, in its own colors. A press gives its theme to the page.</summary>
    private string Wall(string count)
    {
        Cut cut = _book.Draw((theme, _) => [(ThemeSample.Draw(theme), 0)], [ThemeSample.Columns]).Cuts[0];
        var html = new StringBuilder($"<section class=\"wall cells\"><div class=\"full\"><h2 id=\"themes\"><a href=\"#themes\">{count} themes</a></h2>")
            .Append("<p>Press one, and this page wears it. In your program it is one line: <code>UI.Theme = UiThemes.<span data-theme-name>Aurora</span>;</code></p></div><fieldset disabled><legend class=\"quiet\">Theme of the pictures</legend>");
        foreach (var (number, (name, _)) in ThemeNames.All.Index())
        {
            // Usually there is one drawing for all, and more when a theme has other characters.
            string box = cut.Html.First(box => box.StartsWith(" data-theme=\"*\"", StringComparison.Ordinal) || box[..box.IndexOf('>')].Split('"')[1].Split(' ').Contains(name.Replace(' ', '-')));
            string pre = box[(box.IndexOf('>') + 1)..^"</div>".Length];
            html.Append($"<label style=\"{_book.ColorsOf(pre, number)}\"><input type=\"radio\" name=\"pad\" value=\"{SiteText.Escape(name)}\"><span>{SiteText.Escape(name)}</span>{pre.Replace("<pre ", "<pre aria-hidden=\"true\" ", StringComparison.Ordinal)}</label>");
        }

        string own = _topics.Find(t => t.Name == "Themes")?.File ?? ComponentsFile;
        return html.Append($"<a href=\"{own}\"><span>Your own</span></a></fieldset></section>\n").ToString();
    }

    /// <summary>Some components as they come out of the library, all with letters of the same size.</summary>
    private string Sheet()
    {
        var html = new StringBuilder($"<section class=\"sheet cells ground\"><div class=\"full\"><h2 id=\"components\"><a href=\"#components\">{_topics.Count} components</a></h2><div class=\"poster\">");
        foreach (Topic topic in Chosen.Select(name => _topics.Find(t => t.Name == name)).OfType<Topic>())
            if (CoverOf(topic) is { } example) html.Append(Thumb(example, topic, topic.Name));
        return html.Append($"</div><p><a class=\"button\" href=\"{ComponentsFile}\">See all {_topics.Count}</a> <a href=\"{ProgramsFile}\">Whole programs to copy</a>{(_texts.Exists(text => text.File == TasksFile) ? $" <a href=\"{TasksFile}\">One line for every task</a>" : "")}</p></div></section>\n").ToString();
    }

    /// <summary>The command "cui": four lines for a shell with what they print, side by side like the parts of one terminal.</summary>
    private string Shell()
    {
        string file = _texts.Find(text => text.Page.Title == "In your shell")?.File ?? "getting-started.html";
        var html = new StringBuilder($"<section class=\"shell cells ground\"><div class=\"full\"><h2 id=\"shell\"><a href=\"#shell\">In your shell too</a></h2><p>The command <code>cui</code> brings the same pictures to zsh, bash, fish and PowerShell. <a href=\"{file}\">Get it</a></p><div class=\"panes\">\n");
        foreach (Example line in ShellLines.All)
        {
            string id = SiteText.Slug(line.Name), code = $"<details class=\"code\" open><summary>Command</summary>{SiteText.Code(line.Code, "sh")}</details>{SiteMarkdown.CopyButton(line.Name)}";
            html.Append($"<div class=\"example pane\" id=\"{id}\" data-shell><h3 class=\"quiet\"><span class=\"name\">{SiteText.Escape(line.Name)}</span></h3>{code}{Screen(Drawn(line), null, line.Name)}</div>\n");
        }

        return html.Append("</div></div></section>\n").ToString();
    }

    /// <summary>The page ends like a terminal: with a line that waits.</summary>
    private static string End =>
        $"<section class=\"end ground\"><div class=\"full codebox\"><h2 class=\"quiet\" id=\"install\">Install</h2>{SiteText.Code("dotnet add package Consolette", "text")}"
        + $"<p><a class=\"button\" href=\"getting-started.html\">Get started</a>{SiteMarkdown.CopyButton("the installation")}<a href=\"{Repository}\">Source on GitHub</a></p></div></section>\n";

    /// <summary>A word in the large letters of the library. It says nothing that is not on the page as a text too, so a screen reader leaves it out.</summary>
    private string Letters(string word)
    {
        Cut cut = _book.Draw((theme, width) => [(Name(theme, width), 0)], [LiveWidth]).Cuts[0];
        return $"<div class=\"mark cells\" aria-hidden=\"true\" data-drawing style=\"--n:{cut.Columns}\">{string.Concat(cut.Html.Select(box => $"<div class=\"theme-combo\"{box}"))}</div>";

        ScreenBuffer Name(UiTheme theme, int width)
        {
            using IDisposable scope = ThemeManager.Use(theme);
            var banner = new Banner(word).Style(BannerStyles.Depth with { Gradient = true });
            var buffer = ScreenBuffer.Create(width, banner.Measure(width).Height);
            banner.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
            return buffer;
        }
    }

    private static string InstallLine() => SiteMarkdown.CodeBox("dotnet add package Consolette", "sh", "the installation");

    /// <summary>The columns of the start page.</summary>
    private static int LiveWidth => DashboardFilm.Widths[0];

    /// <summary>The picture that stands for a component: colorful, not too high and not too wide.</summary>
    private Example? Best(IReadOnlyList<Example> examples)
    {
        Example? best = null;
        double most = double.MinValue;
        foreach (Example example in examples)
        {
            Cut cut = Drawn(example).Cuts[^1];
            int colors = ClassName().Matches(cut.Html[0]).Select(m => m.Groups[1].Value).Distinct().Count();
            double points = Math.Min(colors, 6) + (cut.Rows is >= 3 and <= 9 ? 3 : cut.Rows > 12 ? -4 : 0) + (cut.Columns is >= 18 and <= 40 ? 2 : 0);
            if (points > most) (best, most) = (example, points);
        }

        return best;
    }

    [GeneratedRegex("<b class=\"?(S\\w+)")] private static partial Regex ClassName();

    // ------------------------------------------------------------------ speed

    /// <summary>The table and the sentence about speed, taken from README.md so there is only one place with numbers.</summary>
    private string SpeedHtml()
    {
        string readme = SiteGenerator.ReadEmbedded("README.md").ReplaceLineEndings("\n");
        int start = readme.IndexOf("\n## Speed\n", StringComparison.Ordinal);
        if (start < 0) return "";
        int end = readme.IndexOf("\n## ", start + 5, StringComparison.Ordinal);
        string html = LinksOfPages(SiteMarkdown.Html(readme[(start + "\n## Speed\n".Length)..(end < 0 ? readme.Length : end)]), "");
        return $"<section class=\"speed\"><div class=\"full\"><h2 id=\"speed\"><a href=\"#speed\">Speed</a></h2><div class=\"both\">{html}{string.Concat(_texts.Where(text => IsLong(text) && text.File != TasksFile).Select(LinkTo))}</div></div></section>";

        static string LinkTo(TextPage text) => $"<p><a href=\"{text.File}\">{SiteText.Escape(text.Page.Title)}</a>: {SiteText.Escape(text.Page.Description)}</p>";
    }
}
