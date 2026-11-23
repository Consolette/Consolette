using System.Text;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// Generates the static website into a directory. Everything is inlined or in
/// .js files loaded with a script tag, so site/index.html works from file://
/// with no server and no fetch.
/// </summary>
public static class SiteGenerator
{
    private static string PageCss => ReadEmbedded("site.css");

    private static string PageJs => ReadEmbedded("site.js");

    private static string ReadEmbedded(string fileName)
    {
        foreach (string name in typeof(SiteGenerator).Assembly.GetManifestResourceNames())
        {
            if (name.EndsWith("." + fileName, StringComparison.Ordinal) || name == fileName)
            {
                using Stream stream = typeof(SiteGenerator).Assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
        }
        throw new InvalidOperationException($"Embedded resource {fileName} not found.");
    }

    /// <summary>Writes the whole site into <paramref name="outputDirectory"/>.</summary>
    public static void Generate(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        File.WriteAllText(Path.Combine(outputDirectory, "site.css"), PageCss);
        File.WriteAllText(Path.Combine(outputDirectory, "site.js"), PageJs);

        WriteHome(outputDirectory);
        WriteGettingStarted(outputDirectory);
        WriteGallery(outputDirectory);
        foreach (string component in Catalog.Components)
            WriteComponentPage(outputDirectory, component);
    }

    private static string ThemePickerHtml()
    {
        var options = new StringBuilder();
        foreach (var (name, _) in ThemeNames.All)
            options.Append($"<option value=\"{name}\">{name}</option>");
        return $"<div class=\"controls\"><label for=\"themepick\">Theme</label><select id=\"themepick\">{options}</select></div>";
    }

    private static string NavHtml(string current)
    {
        var links = new StringBuilder();
        links.Append("<a href=\"index.html\">Home</a>");
        links.Append("<a href=\"getting-started.html\">Getting started</a>");
        foreach (string component in Catalog.Components)
        {
            string file = ComponentFile(component);
            string label = current == component ? "▸ " : "";
            links.Append($"<a href=\"{file}\">{label}{component}</a>");
        }
        links.Append("<a href=\"gallery.html\">Gallery</a>");
        return $"<nav class=\"sidenav\"><div class=\"brand\">Consolette</div>{links}</nav>";
    }

    private static string WrapPage(string title, string current, string body) =>
        $"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{Escape(title)} — Consolette</title>
<link rel="stylesheet" href="site.css">
</head>
<body>
<div class="layout">
{NavHtml(current)}
<main>
{body}
<footer>Consolette — a terminal UI library for .NET. Generated from the example catalog; the code on every page is the code that runs.</footer>
</main>
</div>
<script src="site.js"></script>
</body>
</html>
""";

    private static void WriteHome(string dir)
    {
        var body = new StringBuilder();
        body.Append("<h1>Consolette</h1>");
        body.Append("<p class=\"sub\">A terminal UI library for .NET: tables, charts, progress, spinners, trees, panes, prompts and themes — all rendered into a character grid you can test.</p>");
        body.Append("<h2>Components</h2><div class=\"grid\">");
        foreach (string component in Catalog.Components)
        {
            int count = Catalog.ForComponent(component).Count;
            body.Append($"<div class=\"card\" data-search=\"{Escape(component)}\"><h3><a href=\"{ComponentFile(component)}\">{component}</a><span class=\"badge\">{count} examples</span></h3><p>{ComponentBlurb(component)}</p></div>");
        }
        body.Append("</div>");
        File.WriteAllText(Path.Combine(dir, "index.html"), WrapPage("Home", "", body.ToString()));
    }

    private static void WriteGettingStarted(string dir)
    {
        var body = new StringBuilder();
        body.Append("<h1>Getting started</h1>");
        body.Append("<p class=\"sub\">Reference the library, pick a theme, print a table.</p>");
        body.Append("<h2>Install</h2>");
        body.Append("<p>The library lives in this repository, so reference the project from your own project:</p>");
        body.Append(CodeBlock("dotnet add reference path/to/Consolette.csproj"));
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
        body.Append("<h2>Pick a theme</h2>");
        body.Append(CodeBlock("""
using Consolette.Theming;

using (ThemeManager.Use(UiThemes.Lagoon))
{
    UI.Heading("Hello");
}
"""));
        body.Append("<h2>Where to go next</h2>");
        body.Append("<p>Every component has a page with runnable examples: ");
        for (int i = 0; i < Catalog.Components.Count; i++)
        {
            string component = Catalog.Components[i];
            body.Append($"<a href=\"{ComponentFile(component)}\">{component}</a>");
            if (i < Catalog.Components.Count - 1) body.Append(", ");
        }
        body.Append(". The <a href=\"gallery.html\">gallery</a> shows every preset side by side, and <a href=\"themes.html\">themes</a> shows the built-in color schemes.</p>");
        File.WriteAllText(Path.Combine(dir, "getting-started.html"), WrapPage("Getting started", "", body.ToString()));
    }

    private static void WriteGallery(string dir)
    {
        var body = new StringBuilder();
        body.Append("<h1>Gallery</h1>");
        body.Append("<p class=\"sub\">Every preset of every component, in the current theme. Use the theme picker to see all combinations.</p>");
        body.Append("<input id=\"search\" class=\"search\" type=\"search\" placeholder=\"Search examples…\">");
        body.Append(ThemePickerHtml());
        foreach (string component in Catalog.Components)
        {
            body.Append($"<h2 data-search=\"{Escape(component)}\">{component}</h2>");
            foreach (Example example in Catalog.ForComponent(component))
            {
                body.Append(ExampleHtml(example, showCode: false));
            }
        }
        File.WriteAllText(Path.Combine(dir, "gallery.html"), WrapPage("Gallery", "", body.ToString()));
    }

    private static void WriteComponentPage(string dir, string component)
    {
        var body = new StringBuilder();
        body.Append($"<h1>{component}</h1>");
        body.Append($"<p class=\"sub\">{ComponentBlurb(component)}</p>");
        if (component == "Themes")
        {
            // The Themes page is a dashboard on each theme's own background,
            // not a swatch list: this is what the library looks like in that theme.
            foreach (var (name, theme) in ThemeNames.All)
            {
                body.Append("<div class=\"example\"><div class=\"head\"><div><span class=\"name\">");
                body.Append(Escape(name));
                body.Append($"</span><span class=\"desc\">{(theme.IsLight ? "light" : "dark")} theme</span></div></div>");
                body.Append($"<div class=\"theme-combo\" data-theme=\"{Escape(name)}\">");
                body.Append(ScreenBufferHtml.ToHtml(ThemeDashboard.Render(theme), theme));
                body.Append("</div>");
                body.Append("<details class=\"code\"><summary>Show code</summary><pre>");
                body.Append(Escape("ThemeManager.Current = UiThemes." + name + ";\nThemeDashboard.Render(ThemeManager.Current);"));
                body.Append("</pre></details>");
                body.Append("</div>");
            }
            File.WriteAllText(Path.Combine(dir, ComponentFile(component)), WrapPage(component, component, body.ToString()));
            return;
        }
        body.Append("<input id=\"search\" class=\"search\" type=\"search\" placeholder=\"Search examples…\">");
        body.Append(ThemePickerHtml());
        foreach (Example example in Catalog.ForComponent(component))
        {
            body.Append(ExampleHtml(example, showCode: true));
        }
        File.WriteAllText(Path.Combine(dir, ComponentFile(component)), WrapPage(component, component, body.ToString()));
    }

    private static int AllExampleIndex(Example example) => Catalog.All.ToList().IndexOf(example);

    private static string ExampleHtml(Example example, bool showCode)
    {
        var html = new StringBuilder();
        int exampleIndex = AllExampleIndex(example);
        string search = Escape((example.Component + " " + example.Name + " " + example.Description).ToLowerInvariant());
        html.Append($"<div class=\"example\" data-search=\"{search}\" data-ex=\"{exampleIndex}\">");
        html.Append("<div class=\"head\"><div><span class=\"name\">");
        html.Append(Escape(example.Name));
        html.Append("</span><span class=\"desc\">");
        html.Append(Escape(example.Description));
        html.Append("</span></div>");
        if (showCode) html.Append("<button class=\"copybtn\">Copy</button>");
        html.Append("</div>");

        // Pre-rendered for every theme; the picker shows the selected one.
        // Animated examples record every frame; the player steps through them.
        // StyledText.Plain captures ThemeManager.Current at call time, so the
        // manager must follow the theme being rendered.
        bool animated = example.Frames is not null;
        foreach (var (themeName, theme) in ThemeNames.All)
        {
            IReadOnlyList<ScreenBuffer> buffers;
            try
            {
                var previous = Consolette.Theming.ThemeManager.Current;
                Consolette.Theming.ThemeManager.Current = theme;
                try
                {
                    buffers = animated ? example.Frames!(theme) : [example.Render(theme)];
                }
                finally
                {
                    Consolette.Theming.ThemeManager.Current = previous;
                }
            }
            catch (Exception ex)
            {
                var err = ScreenBuffer.Create(40, 1);
                err.WriteText(0, 0, $"(render error: {ex.Message})", Consolette.Style.UiStyle.Plain);
                buffers = [err];
            }
            for (int f = 0; f < buffers.Count; f++)
            {
                // Visible combo: the saved theme (default Aurora) and, for animations, the current frame.
                string css = animated ? "theme-combo frame-combo" : "theme-combo";
                html.Append($"<div class=\"{css}\" data-theme=\"{themeName}\" data-example=\"{exampleIndex}\" data-frame=\"{f}\">");
                html.Append(ScreenBufferHtml.ToHtml(buffers[f], theme));
                html.Append("</div>");
            }
        }
        if (animated)
        {
            int frames = 1;
            try { frames = Math.Max(1, example.Frames!(ThemeNames.All[0].Theme).Count); } catch { }
            html.Append($"<div class=\"playbar\" data-frames=\"{frames}\"><button class=\"playbtn\">▶ Play</button><span class=\"frameno\">1/{frames}</span></div>");
        }

        if (showCode) AppendCode(html, example);
        html.Append("</div>");
        return html.ToString();
    }

    private static void AppendCode(StringBuilder html, Example example)
    {
        if (ExampleSource.Get(example) is not { } code) return;
        html.Append("<details class=\"code\"><summary>Show code</summary><pre>");
        html.Append(Escape(code));
        html.Append("</pre></details>");
    }

    private static string CodeBlock(string code) =>
        $"<pre class=\"term\" style=\"background:#0d1117;\">{Escape(code)}</pre>";

    private static string ComponentFile(string component) =>
        component.ToLowerInvariant() + ".html";

    private static string ComponentBlurb(string component) => component switch
    {
        "Text" => "Headings, status lines, inline styles and wrapped text.",
        "Table" => "Grids with 23 frame and layout presets, zebra rows, cards and reports.",
        "Charts" => "Bar charts and share charts with gradients and data binding.",
        "Progress" => "Progress bars with 12 presets and semantic tones.",
        "Spinner" => "Animated spinners with 20 presets.",
        "Status" => "One-line status indicators for info, success, warning and error.",
        "Outline" => "Trees with 9 connector presets, built from objects with Tree.From.",
        "Pane" => "Bordered regions with titles for grouping content.",
        "TabBar" => "Selectable tab strips.",
        "Themes" => "Color schemes and glyph sets for every control.",
        _ => "Component examples.",
    };

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}