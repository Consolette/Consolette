using System.Text;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Reference;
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
    /// <param name="released">The Consolette.xml of the package on nuget.org. An option that is not in it gets a mark. Without it no option has one.</param>
    public static void Generate(string outputDirectory, string? baseUrl = null, IReadOnlyList<(string Name, string Text)>? texts = null, string? program = null, string? released = null) =>
        new SiteWriter(outputDirectory, Catalog.Entries, baseUrl, texts ?? Texts(), program, released).Write();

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
    private const string Title = "Consolette", Repository = "https://github.com/Consolette/Consolette";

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
    private sealed record TextPage(string File, SiteMarkdown.Page Page, string Text);

    public SiteWriter(string directory, IReadOnlyList<Entry> entries, string? baseUrl, IReadOnlyList<(string Name, string Text)> texts, string? program = null, string? released = null)
    {
        _directory = directory;
        _new = new Unreleased(released);
        _program = program is null ? null : FindProgram(program);
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            _baseUrl = Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https"
                ? uri
                : throw new ArgumentException($"'{baseUrl}' is not a web address. Example: https://name.github.io/Consolette/", nameof(baseUrl));
        }

        var taken = new HashSet<string> { "index.html", "getting-started.html", ComponentsFile, DashboardsFile, ProgramsFile, PlaygroundFile, ReferenceFile, "404.html" };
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
            _texts.Add(new TextPage(Free(SiteText.Slug(Path.GetFileNameWithoutExtension(name))), SiteMarkdown.Read(Path.GetFileNameWithoutExtension(name), text), text));
    }

    public void Write()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "themes"));
        HomePage();
        GettingStartedPage();
        foreach (TextPage text in _texts) MarkdownPage(text);
        foreach (Topic topic in _topics) TopicPage(topic);
        ReferencePage();
        ComponentsPage();
        DashboardsPage();
        ProgramsPage();
        if (HasProgram)
        {
            PlaygroundPage();
            CopyProgram();
        }

        NotFoundPage();
        PlainPages();
        Films();

        // The colors are complete only after the last picture.
        Save("site.css", SiteGenerator.ReadEmbedded("site.css") + "\n/* The styles of the pictures. Their colors are in themes/. */\n" + _book.ClassCss());
        Save("site.js", SiteGenerator.ReadEmbedded("site.js").Replace("{ /* the generator writes them here */ }", ThemeLists(), StringComparison.Ordinal));
        Save("icon.svg", SquareLogo.Svg);
        Save("find.js", SiteGenerator.ReadEmbedded("find.js"));
        Save("search.js", "searchPages([\n" + string.Join(",\n", _index) + "\n],\n{\n" + string.Join(",\n", _topics.Select(t => $"{Quote(t.File)}:{Quote(Small(t))}")) + "\n},\n{\n" + string.Join(",\n", _optionNames) + "\n},\n[\n" + string.Join(",\n", _names) + "\n]);\n");
        for (int t = 0; t < ThemeNames.All.Count; t++)
            Save("themes/" + SiteText.Slug(ThemeNames.All[t].Name) + ".css", _book.ThemeCss(t));
        if (_baseUrl is null) return;
        File.WriteAllBytes(Path.Combine(_directory, LinkPicture.Name), LinkPicture.Png());
        Save("sitemap.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n"
            + string.Concat(_pages.Select(p => $"<url><loc>{Address(p.File)}</loc></url>\n")) + "</urlset>\n");
        Save("robots.txt", $"User-agent: *\nAllow: /\nSitemap: {Address("sitemap.xml")}\n");
    }

    private void Save(string file, string text) => File.WriteAllText(Path.Combine(_directory, file), text);

    private string Address(string file) => SiteText.Escape(new Uri(_baseUrl!, file == "index.html" ? "" : file).AbsoluteUri);

    // ------------------------------------------------------------------ the frame of every page

    private enum Kind { Home, Show, Page, Component, Play, NotFound }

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
            <meta name="theme-color" content="{ThemePaint.Of(ThemeNames.All[0].Theme).Page}">
            <title>{SiteText.Escape(name)}</title>
            <meta name="description" content="{SiteText.Escape(description)}">
            <meta property="og:type" content="website">
            <meta property="og:site_name" content="{Title}">
            <meta property="og:title" content="{SiteText.Escape(title)}">
            <meta property="og:description" content="{SiteText.Escape(description)}">

            """);
        if (_baseUrl is not null && kind != Kind.NotFound)
        {
            html.Append($"""
                <link rel="canonical" href="{Address(file)}">
                <meta property="og:url" content="{Address(file)}">
                <meta property="og:image" content="{Address(LinkPicture.Name)}">
                <meta property="og:image:width" content="{LinkPicture.Width}">
                <meta property="og:image:height" content="{LinkPicture.Height}">
                <meta property="og:image:alt" content="{LinkPicture.Text}">
                <meta name="twitter:card" content="summary_large_image">

                """);
        }

        // A web server shows this page for any address, also for /a/b/c, so the links start at the root of the site.
        if (kind == Kind.NotFound) html.Append(_baseUrl is null ? "<meta name=\"robots\" content=\"noindex\">\n" : $"<meta name=\"robots\" content=\"noindex\">\n<base href=\"{_baseUrl.AbsolutePath}\">\n");
        html.Append($"""
            <link rel="icon" href="icon.svg">
            <link rel="stylesheet" href="site.css">
            <link rel="stylesheet" id="theme" href="themes/{SiteText.Slug(ThemeNames.All[0].Name)}.css">
            <script>{HeadScript}</script>
            {head}</head>
            <body class="{kind switch { Kind.Home => "home", Kind.Show => "home show", Kind.Play => "inside wide", Kind.Component => "inside component", _ => "inside" }}">
            <a class="skip" href="{(kind == Kind.NotFound ? file : "")}#content">Skip to the content</a>
            <header class="top ground">
            <a class="brand" href="index.html"{(kind == Kind.Home ? " aria-current=\"page\"" : "")}><img src="icon.svg" alt="" width="28" height="28">{Title}</a>
            <nav class="links" aria-label="Main pages">{string.Concat(MainPages().Select(p => Link(p.File, p.Label, file)))}</nav>
            <button type="button" class="find" id="search" aria-haspopup="dialog" aria-label="Find a component" hidden>{Icons.Search}<span>Find a component</span><kbd></kbd></button>
            <label class="pick" title="Theme of the pictures" hidden><span class="pad" aria-hidden="true"></span><select id="themepick" aria-label="Theme of the pictures"></select></label>
            <button type="button" class="tool" id="scheme" aria-label="Light or dark page" title="Light or dark page" hidden>{Icons.HalfMoon}</button>
            <a class="tool code-link" href="{Repository}">GitHub</a>
            </header>
            <div class="frame">
            {Menu(file, kind)}
            <main id="content">
            {body}
            </main>
            </div>
            <footer class="bottom ground"><div><p>Every picture here is drawn by the library, and every example is compiled and run before a commit.</p><p><a href="{ReferenceFile}">Reference</a><a href="{ReferenceFile}#ai">For an AI</a><a href="{Repository}">Source</a><a href="{Repository}/issues">Questions and bugs</a><a href="{Repository}/blob/main/LICENSE">MIT license</a></p></div></footer>
            <p class="quiet" id="spoken" role="status"></p>
            <script src="site.js"></script>
            </body>
            </html>

            """);
        Save(file, html.ToString());
    }

    /// <summary>The theme of the last visit and the light or dark page are there before the first picture is shown.</summary>
    private static string HeadScript { get; } =
        "try{var t=localStorage.getItem('consolette-theme'),l=document.getElementById('theme'),s=localStorage.getItem('consolette-scheme');"
        + "if(s)document.documentElement.dataset.scheme=s;"
        + "if(t){l.onerror=function(){l.onerror=null;l.href='themes/" + SiteText.Slug(ThemeNames.All[0].Name) + ".css'};"
        + "l.href='themes/'+t.toLowerCase().replace(/[^a-z0-9]+/g,'-')+'.css'}}catch(e){}";

    /// <summary>The names for the list in the bar. They are once in site.js and not on every page, and the list works only with the script.</summary>
    private static string ThemeLists() => "{ " + string.Join(", ", ThemeNames.All.GroupBy(t => t.Theme.IsLight)
        .Select(g => $"{(g.Key ? "Light" : "Dark")}: [{string.Join(", ", g.Select(t => $"'{t.Name}'"))}]")) + " }";

    private static string Link(string file, string label, string current) =>
        $"<a href=\"{file}\"{(file.Split('#')[0] == current ? " aria-current=\"page\"" : "")}>{SiteText.Escape(label)}</a>";

    /// <summary>The pages in the bar at the top. It is the same on every page.</summary>
    private IEnumerable<(string File, string Label)> MainPages()
    {
        yield return ("getting-started.html", "Getting started");
        yield return (ComponentsFile, "Components");
        yield return (DashboardsFile, "Dashboards");
        yield return (ProgramsFile, "Programs");
        // "#try" says that somebody wants to play: the page begins at once.
        if (HasProgram) yield return (PlaygroundFile + "#try", "Playground");
        foreach (Topic topic in _topics.Where(t => t.Name is "Themes" or "Recipes")) yield return (topic.File, topic.Name);
        foreach (TextPage text in _texts.Where(text => !IsLong(text))) yield return (text.File, text.Page.Title);
    }

    /// <summary>All pages: a column beside the text, and a sheet when the window is narrow.</summary>
    private string Menu(string current, Kind kind)
    {
        var html = new StringBuilder($"<details class=\"menu\"><summary aria-label=\"Menu\">{Icons.Menu}</summary><nav aria-label=\"All pages\"><div class=\"pages\">");
        foreach (var (file, label) in MainPages()) html.Append(Link(file, label, current));
        foreach (TextPage text in _texts.Where(IsLong)) html.Append(Link(text.File, text.Page.Title, current));
        html.Append(Link(ReferenceFile, "Reference", current)).Append("</div>");
        if (kind == Kind.Play) html.Append(PlayFilter);
        foreach (var group in _topics.GroupBy(t => t.Group))
        {
            // Only the group of this page is open. In the playground and on the page of all components every group is.
            bool open = kind == Kind.Play || group.Any(t => t.File == current);
            html.Append($"<details{(open ? " open" : "")}><summary>{SiteText.Escape(group.Key)} <small>{group.Count()}</small></summary><div class=\"names\">")
                .AppendJoin("", group.Select(t => kind == Kind.Play ? PlayLink(t) : Link(t.File, t.Name, current))).Append("</div></details>");
        }

        return html.Append("</nav></details>").ToString();
    }

    /// <summary>A page whose title is too long for the bar at the top. It has a link in the text of the start page.</summary>
    private static bool IsLong(TextPage text) => text.Page.Title.Length > 20;

    /// <summary>One thing that the search finds.</summary>
    /// <param name="kind">page, component, example, looks (a list of them) or look.</param>
    /// <param name="group">The group of a component, or the name of the component or page that it is on.</param>
    /// <param name="words">Other words for it.</param>
    private void Index(string kind, string title, string address, string group, string text = "", IEnumerable<string>? words = null, IEnumerable<(string Name, string When)>? similar = null)
    {
        var entry = new StringBuilder($"[{Quote(kind)},{Quote(title)},{Quote(address)},{Quote(group)},{Quote(text)}");
        if (words is not null) entry.Append(",[").AppendJoin(',', words.Select(Quote)).Append(']');
        if (similar is not null) entry.Append(",[").AppendJoin(',', similar.Select(s => $"[{Quote(s.Name)},{Quote(s.When)}]")).Append(']');
        _index.Add(entry.Append(']').ToString());
    }

    private static string Quote(string text) => "\"" + System.Text.Json.JsonEncodedText.Encode(text, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"";

    // ------------------------------------------------------------------ pages of text

    private void MarkdownPage(TextPage text)
    {
        Index("page", text.Page.Title, text.File, "", text.Page.Description, text.Page.Title == "In your shell" ? ["bash", "zsh", "fish", "powershell", "cui", "shell script", "command line tool"] : null);
        foreach (var (id, words) in text.Page.Headings) Index("example", words, $"{text.File}#{id}", text.Page.Title);
        string html = LinksOfPages(text.Page.Html, "docs/"), source = LinksOfText(text.Text.ReplaceLineEndings("\n"), "docs/");
        string[] later = [.. _new.CommandsIn(source).Select(command => $"`{command}`")];
        string note = text.File == TasksFile && MarkTasks(ref html, ref source) ? $"{SoonMeans}\n"
            : later.Length > 0 ? $"Only in the next version: {string.Join(", ", later)}.\n" : "";
        Page(text.File, text.Page.Title, Short(text.Page.Description),
            Intro(text.Page.Title, ref html) + $"<div class=\"body\">{OnThisPage(text.Page.Headings)}<div class=\"text\">{SiteMarkdown.Html(note)}{html}</div></div>", head: PlainLink(text.File));
        _plain.Add(new PlainPage(Start, text.Page.Title, PlainOf(text.File), text.Page.Description, note + string.Join('\n', source.Split('\n').SkipWhile(line => !line.StartsWith("# ", StringComparison.Ordinal)).Skip(1))));
    }

    /// <summary>The top of a page of text. The first paragraph says what it is about, so it stands there and no longer in the text.</summary>
    private static string Intro(string title, ref string html)
    {
        const string From = "<p>", To = "</p>";
        string first = "";
        if (html.TrimStart().StartsWith(From, StringComparison.Ordinal) && html.IndexOf(To, StringComparison.Ordinal) is > 0 and var end)
            (first, html) = (html[(html.IndexOf(From, StringComparison.Ordinal) + From.Length)..end], html[(end + To.Length)..]);
        return $"<div class=\"intro ground\"><h1>{SiteText.Escape(title)}</h1>{(first.Length == 0 ? "" : $"<p class=\"lead\">{first}</p>")}</div>\n";
    }

    /// <summary>A link to another Markdown file goes to its page, or to the file on GitHub when it has none. The text comes from a file in this folder.</summary>
    private string LinksOfPages(string html, string folder) => RelativeLink().Replace(html, m =>
        m.Groups[1].Value.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ? m.Value : $"href=\"{PageOrFile(m.Groups[1].Value, folder)}{m.Groups[2].Value}\"");

    /// <summary>The same for the text of a page that stays Markdown.</summary>
    private string LinksOfText(string text, string folder) =>
        MarkdownLink().Replace(text, m => $"]({PlainOf(PageOrFile(m.Groups[1].Value, folder))}{m.Groups[2].Value})");

    private string PageOrFile(string path, string folder)
    {
        string file = SiteText.Slug(Path.GetFileNameWithoutExtension(path)) + ".html";
        if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && _texts.Exists(t => t.File == file)) return file;
        return $"{Repository}/blob/main{new Uri(new Uri("https://github.com/" + folder), path).AbsolutePath}";
    }

    private static string Short(string text) => text.Length <= 160 ? text : text[..text.LastIndexOf(' ', 157)] + "…";

    [GeneratedRegex("href=\"([^\":#]+)(#[^\"]*)?\"")] private static partial Regex RelativeLink();
    [GeneratedRegex(@"\]\(([^):#\s]+\.md)(#[^)\s]*)?\)")] private static partial Regex MarkdownLink();

    private void GettingStartedPage()
    {
        const string Description = "The first steps with Consolette: add the library, print a table, put parts into each other, choose a theme.";
        Index("page", "Getting started", "getting-started.html", "", Description, ["install", "nuget", "package", "quick start", "hello world", "first steps", "requirements", ".net 10", "tutorial"]);
        var body = new StringBuilder("<div class=\"intro ground\"><h1>Getting started</h1><p class=\"lead\">Add the project, print a table, choose a theme. Every block works alone, only <code>using Consolette;</code> has to stand at the top of the file.</p></div>\n<div class=\"body\"><div class=\"text\">");
        int listed = body.Length - "<div class=\"text\">".Length;
        var parts = new List<(string Id, string Text)>();
        var plain = new StringBuilder();
        void Text(string markdown)
        {
            body.Append(SiteMarkdown.Html(markdown, parts));
            plain.Append(markdown.ReplaceLineEndings("\n")).Append("\n\n");
        }

        void Shown(Func<UiComponent> build, UiTheme? theme = null) => body.Append(Plain(build, theme));

        Text("""
            ## Add the library

            You need .NET 10. The first two lines make a new program, leave them out when you have one:

            ```sh
            dotnet new console -o MyApp
            cd MyApp
            dotnet add package Consolette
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

            `UI.Theme = UiThemes.Nord;` sets the theme for the whole program. For one part of it, write:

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
        Text($"""
            ## Let an AI write it

            Every page of this website exists as Markdown too, with all examples and all options. Put this into the file with the rules for your assistant, for example `AGENTS.md`:

            ```markdown
            {PlainSentence}
            ```
            """);
        body.Append("<h2 id=\"next\">Where to go next</h2><ul>");
        foreach (var (name, why) in new[] { ("Recipes", "short answers to “how do I do that?”"), ("Table", "all looks and options of tables"), ("Themes", "every set of colors with the same picture") })
            if (_topics.FirstOrDefault(t => t.Name == name) is { } topic) body.Append($"<li><a href=\"{topic.File}\">{name}</a>: {why}</li>");
        foreach (TextPage text in _texts) body.Append($"<li><a href=\"{text.File}\">{SiteText.Escape(text.Page.Title)}</a></li>");
        body.Append($"<li><a href=\"{ProgramsFile}\">Programs to copy</a>: a chat with an AI model, a setup, a deployment and more, each in one file</li>");
        body.Append($"<li><a href=\"{ComponentsFile}\">Components</a>: everything at a glance</li></ul></div></div>");
        Page("getting-started.html", "Getting started", Description, body.Insert(listed, OnThisPage(parts)).ToString(), head: PlainLink("getting-started.html"));
        _plain.Add(new PlainPage(Start, "Getting started", "getting-started.md", Description, plain.ToString()));
    }

    /// <summary>The list of the parts of a page. It stands beside the text when there is room.</summary>
    private static string OnThisPage(IReadOnlyList<(string Id, string Text)> parts) => parts.Count < 4 ? "" :
        $"<details class=\"toc\"><summary>On this page</summary><nav aria-label=\"On this page\">{string.Concat(parts.Select(p => $"<a href=\"#{p.Id}\">{SiteText.Escape(p.Text)}</a>"))}</nav></details>\n";

    private void NotFoundPage() =>
        Page("404.html", "Page not found", "This page does not exist.",
            $"<div class=\"lost ground\">{Letters("404")}<h1>Page not found</h1><p class=\"lead\">There is no page at this address. It may have a new name.</p>"
            + $"<p><a class=\"button\" href=\"index.html\">Go to the start page</a> <a href=\"{ComponentsFile}\">See all components</a></p></div>", Kind.NotFound);
}
