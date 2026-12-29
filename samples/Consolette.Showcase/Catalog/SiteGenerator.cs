using System.Text;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// Generates the static website into a directory. Every page works from file:// with no server, and in any folder
/// of a web server. The pages come from <see cref="Catalog.Entries"/>, from docs/SHELLS.md and from docs/pages/*.md.
/// </summary>
public static class SiteGenerator
{
    /// <summary>Writes the whole site into <paramref name="outputDirectory"/>.</summary>
    /// <param name="outputDirectory">The folder. It is created when it does not exist.</param>
    /// <param name="baseUrl">The address of the site on the web, for the site map and for the page "not found". Optional.</param>
    /// <param name="texts">Markdown files that become pages: name and text. Null takes the files of the repository.</param>
    /// <param name="program">The folder with the published samples/Consolette.Web. Without it nothing can be tried out on the site.</param>
    public static void Generate(string outputDirectory, string? baseUrl = null, IReadOnlyList<(string Name, string Text)>? texts = null, string? program = null) =>
        new SiteWriter(outputDirectory, Catalog.Entries, baseUrl, texts ?? Texts(), program).Write();

    /// <summary>The page of a component.</summary>
    public static string FileOf(string component) => SiteText.Slug(component) + ".html";

    /// <summary>The Markdown files that were there when the showcase was built.</summary>
    private static List<(string Name, string Text)> Texts() =>
        [.. typeof(SiteGenerator).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("page:", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => (n["page:".Length..], ReadEmbedded(n)))];

    internal static string ReadEmbedded(string fileName)
    {
        var assembly = typeof(SiteGenerator).Assembly;
        string name = assembly.GetManifestResourceNames().First(n => n == fileName || n.EndsWith("." + fileName, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }
}

/// <summary>One run of the generator.</summary>
internal sealed partial class SiteWriter
{
    private const string Title = "Consolette", Repository = "https://github.com/fihorvat/Consolette";

    private readonly string _directory;
    private readonly Uri? _baseUrl;
    private readonly PictureBook _book = new();
    private readonly List<Topic> _topics = [];
    private readonly List<TextPage> _texts = [];
    private readonly List<(string File, string Title)> _pages = [];
    private readonly List<string> _index = [];

    /// <summary>A component with its page.</summary>
    private sealed record Topic(string Group, string Name, string Blurb, string File, IReadOnlyList<Example> Examples);

    /// <summary>A page that comes from a Markdown file.</summary>
    private sealed record TextPage(string File, SiteMarkdown.Page Page);

    public SiteWriter(string directory, IReadOnlyList<Entry> entries, string? baseUrl, IReadOnlyList<(string Name, string Text)> texts, string? program = null)
    {
        _directory = directory;
        _program = program is null ? null : FindProgram(program);
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            _baseUrl = Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https"
                ? uri
                : throw new ArgumentException($"'{baseUrl}' is not a web address. Example: https://name.github.io/Consolette/", nameof(baseUrl));
        }

        var taken = new HashSet<string> { "index.html", "getting-started.html", "gallery.html", PlaygroundFile, "404.html" };
        string Free(string name)
        {
            string file = name + ".html";
            for (int n = 2; !taken.Add(file); n++) file = $"{name}-{n}.html";
            return file;
        }

        foreach (Entry entry in entries)
        {
            _topics.Add(new Topic(string.IsNullOrWhiteSpace(entry.Group) ? "More" : entry.Group, entry.Name, entry.Blurb ?? "",
                Free(SiteText.Slug(entry.Name)), [.. (entry.Examples ?? []).Where(e => e is not null)]));
        }

        foreach (var (name, text) in texts)
            _texts.Add(new TextPage(Free(SiteText.Slug(Path.GetFileNameWithoutExtension(name))), SiteMarkdown.Read(Path.GetFileNameWithoutExtension(name), text)));
    }

    public void Write()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "themes"));
        HomePage();
        GettingStartedPage();
        foreach (TextPage text in _texts) MarkdownPage(text);
        foreach (Topic topic in _topics) TopicPage(topic);
        GalleryPage();
        if (HasProgram)
        {
            PlaygroundPage();
            CopyProgram();
        }

        NotFoundPage();

        // The colors are complete only after the last picture.
        Save("site.css", SiteGenerator.ReadEmbedded("site.css") + "\n/* The styles of the pictures. Their colors are in themes/. */\n" + _book.ClassCss());
        Save("site.js", SiteGenerator.ReadEmbedded("site.js"));
        Save("search.js", "searchPages([\n" + string.Join(",\n", _index) + "\n]);\n");
        for (int t = 0; t < ThemeNames.All.Count; t++)
            Save("themes/" + SiteText.Slug(ThemeNames.All[t].Name) + ".css", _book.ThemeCss(t));
        if (_baseUrl is null) return;
        Save("sitemap.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n"
            + string.Concat(_pages.Select(p => $"<url><loc>{Address(p.File)}</loc></url>\n")) + "</urlset>\n");
        Save("robots.txt", $"User-agent: *\nAllow: /\nSitemap: {Address("sitemap.xml")}\n");
    }

    private void Save(string file, string text) => File.WriteAllText(Path.Combine(_directory, file), text);

    private string Address(string file) => SiteText.Escape(new Uri(_baseUrl!, file == "index.html" ? "" : file).AbsoluteUri);

    // ------------------------------------------------------------------ the frame of every page

    private enum Kind { Home, Page, Play, NotFound }

    private void Page(string file, string title, string description, string body, Kind kind = Kind.Page, string head = "")
    {
        if (kind != Kind.NotFound) _pages.Add((file, title));
        string name = kind == Kind.Home ? $"{Title}: {title}" : $"{title} · {Title}";
        var html = new StringBuilder($"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{SiteText.Escape(name)}</title>
            <meta name="description" content="{SiteText.Escape(description)}">
            <meta property="og:type" content="website">
            <meta property="og:site_name" content="{Title}">
            <meta property="og:title" content="{SiteText.Escape(title)}">
            <meta property="og:description" content="{SiteText.Escape(description)}">

            """);
        if (_baseUrl is not null && kind != Kind.NotFound)
            html.Append($"<link rel=\"canonical\" href=\"{Address(file)}\">\n<meta property=\"og:url\" content=\"{Address(file)}\">\n");
        // A web server shows this page for any address, also for /a/b/c, so the links start at the root of the site.
        if (kind == Kind.NotFound) html.Append(_baseUrl is null ? "<meta name=\"robots\" content=\"noindex\">\n" : $"<meta name=\"robots\" content=\"noindex\">\n<base href=\"{_baseUrl.AbsolutePath}\">\n");
        html.Append($"""
            <link rel="icon" href="{Icon}">
            <link rel="stylesheet" href="site.css">
            <link rel="stylesheet" id="theme" href="themes/{SiteText.Slug(ThemeNames.All[0].Name)}.css">
            <script>{HeadScript}</script>
            {head}</head>
            <body class="{kind switch { Kind.Home => "home", Kind.Play => "inside wide", _ => "inside" }}">
            <a class="skip" href="{(kind == Kind.NotFound ? file : "")}#content">Skip to the content</a>
            <header class="top">
            <a class="brand" href="index.html"{(kind == Kind.Home ? " aria-current=\"page\"" : "")}><span class="pad" aria-hidden="true"></span>{Title}</a>
            {(kind == Kind.Home ? Menu(file, kind) : "")}
            <div class="find"><input id="search" type="search" role="combobox" aria-expanded="false" aria-controls="found" aria-autocomplete="list" aria-label="Search the website" placeholder="Search" autocomplete="off" spellcheck="false"><kbd>/</kbd><div id="found" role="listbox" aria-label="Search results" hidden></div></div>
            {ThemePicker}
            <a class="code-link" href="{Repository}">GitHub</a>
            </header>
            <div class="frame">
            {(kind == Kind.Home ? "" : Menu(file, kind))}
            <main id="content">
            {body}
            </main>
            </div>
            <footer class="bottom"><p>Every picture on this website is drawn by the library, and every example is compiled and run before a commit.</p><p>Keys: <kbd>/</kbd> search, <kbd>t</kbd> next theme, <kbd>Shift</kbd> <kbd>t</kbd> theme before.</p></footer>
            <script src="site.js"></script>
            </body>
            </html>

            """);
        Save(file, html.ToString());
    }

    /// <summary>The theme of the last visit is there before the first picture is shown.</summary>
    private static string HeadScript { get; } =
        "try{var t=localStorage.getItem('consolette-theme'),l=document.getElementById('theme');"
        + "if(t){l.onerror=function(){l.onerror=null;l.href='themes/" + SiteText.Slug(ThemeNames.All[0].Name) + ".css'};"
        + "l.href='themes/'+t.toLowerCase().replace(/[^a-z0-9]+/g,'-')+'.css'}}catch(e){}";

    /// <summary>The sign of the site is the small picture of the theme: three bars on its background.</summary>
    private static string Icon { get; } = "data:image/svg+xml," + Uri.EscapeDataString(
        "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect width='16' height='16' rx='3' fill='#0f1220'/>"
        + "<path fill='#9d8cff' d='M3 3h10v2.4H3z'/><path fill='#5eead4' d='M3 6.8h6v2.4H3z'/><path fill='#fbbf24' d='M3 10.6h8V13H3z'/></svg>");

    private static string ThemePicker { get; } =
        "<label class=\"pick\"><span>Theme</span><select id=\"themepick\" aria-label=\"Theme\">"
        + string.Concat(ThemeNames.All.GroupBy(t => t.Theme.IsLight).Select(g => $"<optgroup label=\"{(g.Key ? "Light" : "Dark")}\">"
            + string.Concat(g.Select(t => $"<option value=\"{SiteText.Escape(t.Name)}\">{SiteText.Escape(t.Name)}</option>")) + "</optgroup>"))
        + "</select></label>";

    private string Menu(string current, Kind kind)
    {
        string Link(string file, string label) =>
            $"<a href=\"{file}\"{(file == current ? " aria-current=\"page\"" : "")}>{SiteText.Escape(label)}</a>";

        var html = new StringBuilder("<details class=\"menu\" open><summary>Menu</summary><nav aria-label=\"Pages\">");
        html.Append("<div>").Append(Link("getting-started.html", "Getting started"));
        if (kind == Kind.Home) html.Append("<a href=\"#components\">Components</a>");
        html.Append(Link("gallery.html", "Gallery"));
        // "#try" says that somebody wants to play: the page begins at once.
        if (HasProgram) html.Append(Link(PlaygroundFile, "Playground").Replace(PlaygroundFile, PlaygroundFile + "#try", StringComparison.Ordinal));
        // The home page has a list of all components in its text, so its menu stays short and in one row.
        foreach (TextPage text in _texts.Where(text => kind != Kind.Home || !IsLong(text))) html.Append(Link(text.File, text.Page.Title));
        if (kind == Kind.Home)
            foreach (Topic topic in _topics.Where(t => t.Name is "Themes" or "Recipes")) html.Append(Link(topic.File, topic.Name));
        html.Append("</div>");
        if (kind == Kind.Play) html.Append(PlayFilter);
        if (kind != Kind.Home)
            foreach (var group in _topics.GroupBy(t => t.Group))
                html.Append($"<div><h2>{SiteText.Escape(group.Key)}</h2>").AppendJoin("", group.Select(t => kind == Kind.Play ? PlayLink(t) : Link(t.File, t.Name))).Append("</div>");
        return html.Append("</nav></details>").ToString();
    }

    /// <summary>A page whose title is too long for the menu of the home page. It has a link in the text there.</summary>
    private static bool IsLong(TextPage text) => text.Page.Title.Length > 20;

    private void Index(string title, string address, string kind, string text = "") =>
        _index.Add($"[{Quote(title)},{Quote(address)},{Quote(kind)},{Quote(text)}]");

    private static string Quote(string text) => "\"" + System.Text.Json.JsonEncodedText.Encode(text, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"";

    // ------------------------------------------------------------------ pages of text

    private void MarkdownPage(TextPage text)
    {
        Index(text.Page.Title, text.File, "Page", text.Page.Description);
        foreach (var (id, words) in text.Page.Headings) Index(words, $"{text.File}#{id}", text.Page.Title);
        string html = LinksOfPages(text.Page.Html, "docs/");
        Page(text.File, text.Page.Title, Short(text.Page.Description), $"<h1>{SiteText.Escape(text.Page.Title)}</h1>\n<div class=\"text\">{html}</div>");
    }

    /// <summary>A link to another Markdown file goes to its page, or to the file on GitHub when it has none. The text comes from a file in this folder.</summary>
    private string LinksOfPages(string html, string folder) => RelativeLink().Replace(html, m =>
    {
        string path = m.Groups[1].Value, part = m.Groups[2].Value;
        if (path.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) return m.Value;
        string file = SiteText.Slug(Path.GetFileNameWithoutExtension(path)) + ".html";
        if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && _texts.Any(t => t.File == file)) return $"href=\"{file}{part}\"";
        string onGitHub = new Uri(new Uri("https://github.com/" + folder), path).AbsolutePath;
        return $"href=\"{Repository}/blob/main{onGitHub}{part}\"";
    });

    private static string Short(string text) => text.Length <= 160 ? text : text[..text.LastIndexOf(' ', 157)] + "…";

    [GeneratedRegex("href=\"([^\":#]+)(#[^\"]*)?\"")] private static partial Regex RelativeLink();

    private void GettingStartedPage()
    {
        const string Description = "The first steps with Consolette: add the library, print a table, put parts into each other, choose a theme.";
        Index("Getting started", "getting-started.html", "Page", Description);
        var body = new StringBuilder("<h1>Getting started</h1><p class=\"lead\">Add the project, print a table, choose a theme. Every block works alone, only <code>using Consolette;</code> has to stand at the top of the file.</p><div class=\"text\">");
        void Text(string markdown) => body.Append(SiteMarkdown.Html(markdown));
        void Shown(Func<UiComponent> build, UiTheme? theme = null) => body.Append(Plain(build, theme));

        Text("""
            ## Add the library

            You need .NET 10. There is no NuGet package yet, so add the project from the repository to yours:

            ```sh
            git clone https://github.com/fihorvat/Consolette
            dotnet add reference Consolette/src/Consolette/Consolette.csproj
            ```

            ## Print your first table

            Give your list to `UI.Table`. The names of the properties become the headers, and numbers go to the right.

            ```csharp
            using Consolette;

            var people = new[]
            {
                new { Name = "Ann", City = "London", Score = 95 },
                new { Name = "Marty", City = "Durham", Score = 87 },
            };

            UI.Table(people);
            ```
            """);
        var people = new[] { new { Name = "Ann", City = "London", Score = 95 }, new { Name = "Marty", City = "Durham", Score = 87 } };
        Shown(() => Table.From(people));
        Text("""
            ## Change the look

            Everything after the data is optional. Write one call after the other and end with `Print()`. Values that are not in a list yet go in row by row.

            ```csharp
            new Table("Name", "City", "Score")
                .Row("Ann", "London", 95)
                .Row("Marty", "Durham", 87)
                .Title("Results")
                .Style(TableStyles.Rounded)
                .Print();
            ```
            """);
        Shown(() => new Table("Name", "City", "Score").Row("Ann", "London", 95).Row("Marty", "Durham", 87).Title("Results").Style(TableStyles.Rounded));
        Text("""
            ## Put things into each other

            Every component can stand in every other one, and a text is a component too. `Columns` puts parts side by side and moves them below each other when the window is narrow.

            ```csharp
            new Columns(
                new Pane("2 people", "91 points on average").Title("Summary"),
                new BarChart().Add("Ann", 95).Add("Marty", 87))
                .Print();
            ```
            """);
        Shown(() => new Columns(new Pane("2 people", "91 points on average").Title("Summary"), new BarChart().Add("Ann", 95).Add("Marty", 87)));
        Text("""
            ## Say how it went

            One call for each kind of message. The colors come from the theme.

            ```csharp
            UI.Heading("Import");
            UI.Ok("2 people imported");
            UI.Warn("1 row had no city");
            ```
            """);
        Shown(() => new Stack(Lines.Heading("Import"), Lines.Ok("2 people imported"), Lines.Warn("1 row had no city")));
        Text("""
            ## Choose a theme

            `ThemeManager.Current = UiThemes.Nord;` sets the theme for the whole program. For one part of it, write:

            ```csharp
            using (ThemeManager.Use(UiThemes.Ember))
            {
                UI.Heading("Release notes");
                UI.Ok("Everything is warm now");
            }
            ```
            """);
        Shown(() => new Stack(Lines.Heading("Release notes"), Lines.Ok("Everything is warm now")), UiThemes.Ember);
        Text("""
            ## Good to know

            - There is no width to choose. A component takes the width of the window and becomes simpler when the window is narrow.
            - When the output goes into a file or a pipe, the colors are left out and only the text is written.
            - `ToText()`, `ToAnsi()` and `ToHtml()` give you the picture as a text, for logs, tests and web pages.
            """);
        body.Append("<h2 id=\"next\">Where to go next</h2><ul>");
        foreach (var (name, why) in new[] { ("Recipes", "short answers to “how do I do that?”"), ("Table", "all looks and options of tables"), ("Themes", "every set of colors with the same picture") })
            if (_topics.FirstOrDefault(t => t.Name == name) is { } topic) body.Append($"<li><a href=\"{topic.File}\">{name}</a>: {why}</li>");
        foreach (TextPage text in _texts) body.Append($"<li><a href=\"{text.File}\">{SiteText.Escape(text.Page.Title)}</a></li>");
        body.Append("<li><a href=\"gallery.html\">Gallery</a>: everything at a glance</li></ul></div>");
        Page("getting-started.html", "Getting started", Description, body.ToString());
    }

    private void NotFoundPage() =>
        Page("404.html", "Page not found", "This page does not exist.",
            "<h1>Page not found</h1><p class=\"lead\">There is no page at this address. It may have a new name.</p>"
            + Plain(() => Callout.Warning("Nothing to show here.").Title("404").Add("Search with / or go back to the start.").Style(CalloutStyles.Box))
            + "<p><a class=\"button\" href=\"index.html\">Go to the start page</a> <a href=\"gallery.html\">See the gallery</a></p>", Kind.NotFound);
}
