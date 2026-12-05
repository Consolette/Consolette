using System.Text;
using Consolette.Progress;
using Consolette.Rendering;
using Consolette.Theming;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// Generates the static website into a directory. Every page works from file:// with no server.
/// </summary>
public static class SiteGenerator
{
    private const string Title = "Consolette";

    /// <summary>Writes the whole site into <paramref name="outputDirectory"/>.</summary>
    public static void Generate(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        File.WriteAllText(Path.Combine(outputDirectory, "site.css"), ReadEmbedded("site.css"));
        File.WriteAllText(Path.Combine(outputDirectory, "site.js"), ReadEmbedded("site.js"));
        Write(outputDirectory, "index.html", "Home", HomeHtml());
        Write(outputDirectory, "getting-started.html", "Getting started", GettingStartedHtml());
        Write(outputDirectory, "gallery.html", "Gallery", GalleryHtml());
        foreach (string component in Catalog.Components)
            Write(outputDirectory, ComponentFile(component), component, ComponentHtml(component));
    }

    private static string ReadEmbedded(string fileName)
    {
        var assembly = typeof(SiteGenerator).Assembly;
        string name = assembly.GetManifestResourceNames().First(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    private static void Write(string directory, string file, string title, string body)
    {
        string Link(string target, string label) =>
            $"<a href=\"{target}\"{(target == file ? " class=\"current\" aria-current=\"page\"" : "")}>{label}</a>";
        string components = string.Concat(Catalog.Components.Select(c => Link(ComponentFile(c), c)));
        File.WriteAllText(Path.Combine(directory, file), $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{Escape(title)} · {Title}</title>
            <link rel="stylesheet" href="site.css">
            </head>
            <body>
            <div class="layout">
            <nav class="sidenav"><div class="brand">{Title}</div>{Link("index.html", "Home")}{Link("getting-started.html", "Getting started")}{Link("gallery.html", "Gallery")}<div class="group">Components</div>{components}</nav>
            <main>
            {body}
            <footer>Every picture on this site is drawn by the library, and every example is compiled and run before a commit.</footer>
            </main>
            </div>
            <script src="site.js"></script>
            </body>
            </html>
            """);
    }

    // ------------------------------------------------------------------ pages

    private static string HomeHtml()
    {
        var body = new StringBuilder();
        body.Append("<h1>Console programs that are nice to look at</h1>");
        body.Append("<p class=\"sub\">Consolette is a library for .NET. You give it your data, it draws tables, charts, progress and whole screens that follow the size of the window.</p>");
        body.Append(ThemePickerHtml());
        body.Append(ShowcaseHtml("A table from your objects",
            Table.From(servers).Style(TableStyles.Rounded).Title("Servers").Build,
            "Table.From(servers).Style(TableStyles.Rounded).Title(\"Servers\").Print();"));
        body.Append(ShowcaseHtml("A chart from the same objects",
            BarChart.From(servers, s => s.Name, s => s.Cpu).Style(BarChartStyles.ByValue).Build,
            "BarChart.From(servers, s => s.Name, s => s.Cpu).Style(BarChartStyles.ByValue).Print();"));
        body.Append(ShowcaseHtml("Progress of three jobs",
            () => new Stack(
                new ProgressBar { Progress = 100 }.WithLabel("Tests   ").Style(ProgressBarStyles.Success),
                new ProgressBar { Progress = 64 }.WithLabel("Package "),
                new ProgressBar { Progress = 12 }.WithLabel("Upload  ").Style(ProgressBarStyles.Error)),
            """
            new ProgressBar { Progress = 100 }.WithLabel("Tests   ").Style(ProgressBarStyles.Success).Print();
            new ProgressBar { Progress = 64 }.WithLabel("Package ").Print();
            new ProgressBar { Progress = 12 }.WithLabel("Upload  ").Style(ProgressBarStyles.Error).Print();
            """));
        body.Append(SampleDataHtml());
        body.Append("<h2>Components</h2><div class=\"grid\">");
        foreach (string component in Catalog.Components)
        {
            int count = Catalog.ForComponent(component).Count;
            body.Append($"<a class=\"card\" href=\"{ComponentFile(component)}\"><h3>{component}<span class=\"badge\">{count}</span></h3><p>{Escape(Blurb(component))}</p></a>");
        }

        return body.Append("</div>").ToString();
    }

    private static string ShowcaseHtml(string name, Func<IUiComponent> build, string code) =>
        ExampleHtml(new Example { Component = "Home", Name = name, Description = string.Empty, Build = _ => build(), Code = code }, showCode: true);

    private static string GettingStartedHtml()
    {
        var body = new StringBuilder();
        body.Append("<h1>Getting started</h1>");
        body.Append("<p class=\"sub\">Add the project, print a table, choose a theme.</p>");
        body.Append("<h2>Add the library</h2><p>There is no package yet. Add the project from this repository to yours:</p>");
        body.Append(CodeBlock("dotnet add reference path/to/Consolette/src/Consolette/Consolette.csproj"));
        body.Append("<h2>Your first table</h2>");
        body.Append(CodeBlock("""
            using Consolette;

            UI.Table(
                ["Service", "Region", "CPU"],
                [
                    ["api-1", "London", "41.5"],
                    ["worker-1", "Durham", "12.0"],
                ]);
            """));
        body.Append("<h2>A table from a list</h2><p>The names of the properties become the headers, numbers go to the right.</p>");
        body.Append(CodeBlock("""
            using Consolette;

            var people = new[] { new { Name = "Ann", Score = 95 }, new { Name = "Marty", Score = 87 } };
            UI.Table(people);
            """));
        body.Append("<h2>Choose a theme</h2><p>For one part of the program, or for all of it with <code>ThemeManager.Current</code>.</p>");
        body.Append(CodeBlock("""
            using Consolette.Theming;

            using (ThemeManager.Use(UiThemes.Lagoon))
            {
                UI.Heading("Hello");
            }
            """));
        body.Append("<h2>Next</h2><p>");
        body.Append(string.Join(", ", Catalog.Components.Select(c => $"<a href=\"{ComponentFile(c)}\">{c}</a>")));
        return body.Append(". The <a href=\"gallery.html\">gallery</a> shows everything on one page.</p>").ToString();
    }

    private static string GalleryHtml()
    {
        var body = new StringBuilder();
        body.Append("<h1>Gallery</h1><p class=\"sub\">Every example on one page. The code is on the page of the component.</p>");
        body.Append(ToolsHtml());
        foreach (string component in Catalog.Components)
        {
            body.Append($"<h2 data-search=\"{Escape(component)}\"><a href=\"{ComponentFile(component)}\">{component}</a></h2>");
            foreach (Example example in Catalog.ForComponent(component)) body.Append(ExampleHtml(example, showCode: false));
        }

        return body.ToString();
    }

    private static string ComponentHtml(string component)
    {
        IReadOnlyList<Example> examples = Catalog.ForComponent(component);
        var body = new StringBuilder();
        body.Append($"<h1>{component}</h1><p class=\"sub\">{Escape(Blurb(component))}</p>");
        // Examples that show one theme each need no picker.
        if (examples.Any(e => e.Theme is null)) body.Append(ToolsHtml());
        body.Append(SampleDataHtml());
        foreach (Example example in examples) body.Append(ExampleHtml(example, showCode: true));
        return body.ToString();
    }

    // ------------------------------------------------------------------ parts

    private static string ThemePickerHtml() =>
        "<div class=\"controls\"><label for=\"themepick\">Theme</label><select id=\"themepick\">"
        + string.Concat(ThemeNames.All.Select(t => $"<option value=\"{t.Name}\">{t.Name}</option>")) + "</select></div>";

    private static string ToolsHtml() =>
        "<input id=\"search\" class=\"search\" type=\"search\" aria-label=\"Search examples\" placeholder=\"Search examples…\">" + ThemePickerHtml();

    private static string SampleDataHtml() =>
        "<details class=\"sample\"><summary>The data of the examples: <code>servers</code> and <code>project</code></summary><pre>"
        + Escape(ReadEmbedded("SampleData.cs").Split('\n', 3)[2].TrimEnd()) + "</pre></details>";

    private static string ExampleHtml(Example example, bool showCode)
    {
        var html = new StringBuilder();
        string search = Escape($"{example.Component} {example.Name} {example.Description}".ToLowerInvariant());
        string own = example.Theme is null ? "" : $" data-fixed-theme=\"{ThemeNames.All.First(t => ReferenceEquals(t.Theme, example.Theme)).Name}\"";
        html.Append($"<div class=\"example\"{own} data-search=\"{search}\"><div class=\"head\"><div class=\"what\"><span class=\"name\">{Escape(example.Name)}</span>");
        html.Append($"<span class=\"desc\">{Escape(example.Description)}</span></div>");
        if (showCode) html.Append("<button class=\"copybtn\">Copy</button>");
        html.Append("</div>");

        // Drawn before for every theme, the picker only shows another one.
        int frames = 1;
        foreach (var (name, theme) in ThemeNames.All)
        {
            if (example.Theme is not null && !ReferenceEquals(example.Theme, theme)) continue;
            IReadOnlyList<ScreenBuffer> pictures = example.DrawFrames(theme);
            frames = pictures.Count;
            for (int f = 0; f < frames; f++)
                html.Append($"<div class=\"theme-combo\" data-theme=\"{name}\" data-frame=\"{f}\">{ScreenBufferHtml.ToHtml(pictures[f], theme)}</div>");
        }

        if (example.Steps is not null)
            html.Append($"<div class=\"playbar\" data-frames=\"{frames}\"><button class=\"playbtn\">▶ Play</button><span class=\"frameno\">1/{frames}</span></div>");
        if (showCode) html.Append($"<details class=\"code\"><summary>Show code</summary><pre>{Escape(example.Code)}</pre></details>");
        return html.Append("</div>").ToString();
    }

    private static string CodeBlock(string code) => $"<pre class=\"term\" style=\"background:#0d1117;\">{Escape(code)}</pre>";

    private static string ComponentFile(string component) => component.ToLowerInvariant() + ".html";

    private static string Blurb(string component) => component switch
    {
        "Text" => "Messages, headings and several colors in one line.",
        "Table" => "Your objects as a table, in many ready-made looks.",
        "Charts" => "Bars for comparing and shares of a total.",
        "Progress" => "Bars that move while your program works.",
        "Spinner" => "For work of which you do not know the end.",
        "Status" => "One line that says how something is.",
        "Tree" => "Folders, menus and everything else with levels.",
        "Pane" => "A frame with a title around any other component.",
        "TabBar" => "A row of tabs.",
        "Layout" => "Components beside and below each other.",
        "Columns" => "Components side by side, below each other when the window is narrow.",
        "Rule" => "A line that separates two parts of the output.",
        "Callout" => "Messages that must not be overlooked.",
        "Badge" => "Short facts as small labels.",
        "KeyValueList" => "Names and values, for settings and details.",
        "StatCard" => "One important number and how it changed.",
        "Sparkline" => "A very small chart in one line.",
        "Themes" => "Ten sets of colors, for dark and for light terminals.",
        "Recipes" => "Short answers to the question: how do I do that?",
        _ => string.Empty,
    };

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
