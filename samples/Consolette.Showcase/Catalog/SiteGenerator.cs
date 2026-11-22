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
    private const string PageCss = """
:root { color-scheme: light dark; }
* { box-sizing: border-box; }
body { margin: 0; font-family: system-ui, sans-serif; background: #0d1117; color: #e6edf3; }
a { color: #58a6ff; text-decoration: none; }
a:hover { text-decoration: underline; }
.layout { display: flex; min-height: 100vh; }
nav.sidenav { width: 220px; flex-shrink: 0; background: #161b22; border-right: 1px solid #30363d; padding: 16px; }
nav.sidenav .brand { font-weight: 700; font-size: 18px; margin-bottom: 12px; }
nav.sidenav a { display: block; padding: 4px 0; color: #e6edf3; }
nav.sidenav a:hover { color: #58a6ff; }
main { flex: 1; padding: 24px 32px; max-width: 980px; }
h1 { font-size: 28px; margin: 0 0 8px; }
h2 { font-size: 20px; margin: 28px 0 8px; }
p.sub { color: #8b949e; margin-top: 0; }
pre.term { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 13px; line-height: 1.2; padding: 12px 16px; border-radius: 8px; border: 1px solid #30363d; overflow-x: auto; margin: 8px 0; }
.example { margin: 20px 0; border: 1px solid #30363d; border-radius: 10px; background: #161b22; }
.example .head { display: flex; justify-content: space-between; align-items: center; padding: 10px 16px; border-bottom: 1px solid #30363d; }
.example .head .name { font-weight: 600; }
.example .head .desc { color: #8b949e; font-size: 13px; margin-left: 10px; }
.example pre.term { margin: 0; border: 0; border-radius: 0 0 10px 10px; }
.example details.code { border-top: 1px solid #30363d; }
.example details.code summary { cursor: pointer; padding: 8px 16px; color: #8b949e; font-size: 13px; }
.example details.code pre { margin: 0; padding: 12px 16px; overflow-x: auto; font-size: 12.5px; line-height: 1.4; background: #0d1117; border-radius: 0 0 10px 10px; }
.copybtn { background: #21262d; color: #e6edf3; border: 1px solid #30363d; border-radius: 6px; padding: 4px 10px; cursor: pointer; font-size: 12px; }
.copybtn:hover { background: #30363d; }
.controls { display: flex; gap: 12px; align-items: center; margin: 16px 0; flex-wrap: wrap; }
.controls label { color: #8b949e; font-size: 13px; }
.controls select { background: #161b22; color: #e6edf3; border: 1px solid #30363d; border-radius: 6px; padding: 6px 10px; font-size: 14px; }
.grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(340px, 1fr)); gap: 16px; }
.card { border: 1px solid #30363d; border-radius: 10px; background: #161b22; padding: 14px 16px; }
.card h3 { margin: 0 0 6px; font-size: 16px; }
.card p { color: #8b949e; font-size: 13px; margin: 0 0 10px; }
table.options { border-collapse: collapse; width: 100%; margin: 12px 0; font-size: 14px; }
table.options th, table.options td { border: 1px solid #30363d; padding: 6px 10px; text-align: left; }
table.options th { background: #161b22; }
.search { width: 100%; padding: 8px 12px; background: #0d1117; border: 1px solid #30363d; border-radius: 8px; color: #e6edf3; font-size: 14px; margin-bottom: 16px; }
.combo { display: none; }
.combo.active { display: block; }
.hidden { display: none; }
.playbar { display: flex; gap: 10px; align-items: center; padding: 8px 16px; border-top: 1px solid #30363d; }
.playbtn { background: #238636; color: #fff; border: 0; border-radius: 6px; padding: 4px 14px; cursor: pointer; font-size: 13px; }
.playbtn:hover { background: #2ea043; }
.frameno { color: #8b949e; font-size: 12px; }
.badge { display: inline-block; background: #1f6feb33; border: 1px solid #1f6feb; color: #58a6ff; border-radius: 20px; padding: 2px 10px; font-size: 12px; margin-left: 8px; }
footer { margin-top: 40px; padding-top: 16px; border-top: 1px solid #30363d; color: #8b949e; font-size: 13px; }
@media (max-width: 720px) { .layout { flex-direction: column; } nav.sidenav { width: 100%; border-right: 0; border-bottom: 1px solid #30363d; } main { padding: 16px; } }
""";

    private const string PageJs = """
function copyCode(btn) {
  const pre = btn.closest('.example').querySelector('details.code pre');
  if (!pre) return;
  navigator.clipboard.writeText(pre.textContent).then(() => {
    btn.textContent = 'Copied';
    setTimeout(() => { btn.textContent = 'Copy'; }, 1200);
  });
}
function pickTheme(sel) {
  document.querySelectorAll('.theme-combo').forEach(el => {
    const frame = el.dataset.frame === undefined ? '0' : el.dataset.frame;
    el.classList.toggle('active', el.dataset.theme === sel.value && frame === activeFrame);
  });
  localStorage.setItem('consolette-theme', sel.value);
}
let activeFrame = '0';
let playTimer = null;
function showFrame(f) {
  activeFrame = String(f);
  pickTheme(document.getElementById('themepick'));
  document.querySelectorAll('.frameno').forEach(el => {
    const n = parseInt(el.closest('.playbar').dataset.frames, 10);
    el.textContent = (f % n + 1) + '/' + n;
  });
}
function togglePlay(btn) {
  const bar = btn.closest('.playbar');
  const n = parseInt(bar.dataset.frames, 10);
  if (playTimer) { clearInterval(playTimer); playTimer = null; btn.textContent = '\u25b6 Play'; return; }
  btn.textContent = '\u23f8 Pause';
  let f = 0;
  playTimer = setInterval(() => { f = (f + 1) % n; showFrame(f); }, 220);
  showFrame(f);
}
document.addEventListener('click', ev => {
  const btn = ev.target.closest('.playbtn');
  if (btn) togglePlay(btn);
});
function initThemePicker() {
  const sel = document.getElementById('themepick');
  if (!sel) return;
  const saved = localStorage.getItem('consolette-theme');
  if (saved) { sel.value = saved; }
  pickTheme(sel);
  sel.addEventListener('change', () => pickTheme(sel));
}
function initSearch() {
  const input = document.getElementById('search');
  if (!input) return;
  input.addEventListener('input', () => {
    const q = input.value.toLowerCase();
    document.querySelectorAll('[data-search]').forEach(el => {
      el.style.display = el.dataset.search.toLowerCase().includes(q) ? '' : 'none';
    });
  });
}
document.addEventListener('DOMContentLoaded', () => { initThemePicker(); initSearch(); });
""";

    /// <summary>Writes the whole site into <paramref name="outputDirectory"/>.</summary>
    public static void Generate(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        File.WriteAllText(Path.Combine(outputDirectory, "site.css"), PageCss);
        File.WriteAllText(Path.Combine(outputDirectory, "site.js"), PageJs);

        WriteHome(outputDirectory);
        WriteGettingStarted(outputDirectory);
        WriteGallery(outputDirectory);
        WriteThemes(outputDirectory);
        foreach (string component in Catalog.Components)
            WriteComponentPage(outputDirectory, component);
    }

    private static string ThemePickerHtml()
    {
        var options = new StringBuilder();
        foreach (var (name, _) in ThemeNames.All)
            options.Append($"<option value=\"{name}\">{name}</option>");
        return $"<div class=\"controls\"><label for=\"themepick\">Theme</label><select id=\"themepick\" onchange=\"pickTheme(this)\">{options}</select></div>";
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
        links.Append("<a href=\"themes.html\">Themes</a>");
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
        body.Append(CodeBlock("dotnet add package Consolette"));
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

    private static void WriteThemes(string dir)
    {
        var body = new StringBuilder();
        body.Append("<h1>Themes</h1>");
        body.Append("<p class=\"sub\">Ten built-in themes. Every component adapts; switch with ThemeManager.Use.</p>");
        body.Append("<table class=\"options\"><tr><th>Theme</th><th>Style</th></tr>");
        foreach (var (name, theme) in ThemeNames.All)
        {
            body.Append($"<tr><td>{name}</td><td>{ScreenBufferHtml.ToHtml(ThemeExamples.All.First(e => e.Name == name).Render(theme), theme)}</td></tr>");
        }
        body.Append("</table>");
        File.WriteAllText(Path.Combine(dir, "themes.html"), WrapPage("Themes", "", body.ToString()));
    }

    private static void WriteComponentPage(string dir, string component)
    {
        var body = new StringBuilder();
        body.Append($"<h1>{component}</h1>");
        body.Append($"<p class=\"sub\">{ComponentBlurb(component)}</p>");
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
        if (showCode) html.Append("<button class=\"copybtn\" onclick=\"copyCode(this)\">Copy</button>");
        html.Append("</div>");

        // Pre-rendered for every theme; the picker shows the selected one.
        // Animated examples record every frame; the player steps through them.
        bool animated = example.Frames is not null;
        foreach (var (themeName, theme) in ThemeNames.All)
        {
            IReadOnlyList<ScreenBuffer> buffers;
            try
            {
                buffers = animated ? example.Frames!(theme) : [example.Render(theme)];
            }
            catch (Exception ex)
            {
                var err = ScreenBuffer.Create(40, 1);
                err.WriteText(0, 0, $"(render error: {ex.Message})", Consolette.Style.UiStyle.Plain);
                buffers = [err];
            }
            for (int f = 0; f < buffers.Count; f++)
            {
                string css = animated
                    ? $"theme-combo frame-combo{(themeName == "Aurora" ? " active" : "")}{(f == 0 ? "" : " hidden")}"
                    : $"theme-combo{(themeName == "Aurora" ? " active" : "")}";
                html.Append($"<div class=\"{css}\" data-theme=\"{themeName}\" data-example=\"{exampleIndex}\" data-frame=\"{f}\">");
                html.Append(ScreenBufferHtml.ToHtml(buffers[f], theme));
                html.Append("</div>");
            }
        }
        if (animated)
        {
            int frames = 1;
            try { frames = Math.Max(1, example.Frames!(ThemeNames.All[0].Theme).Count); } catch { }
            html.Append($"<div class=\"playbar\" data-frames=\"{frames}\"><button class=\"playbtn\" onclick=\"togglePlay(this)\">▶ Play</button><span class=\"frameno\">1/{frames}</span></div>");
        }

        if (showCode)
        {
            string? code = ExampleSource.Get(example);
            if (code is not null)
            {
                html.Append("<details class=\"code\"><summary>Show code</summary><pre>");
                html.Append(Escape(code));
                html.Append("</pre></details>");
            }
        }
        html.Append("</div>");
        return html.ToString();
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