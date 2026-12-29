using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Site;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

// The start page: a large picture that follows its width, three examples, all components, the speed.
internal sealed partial class SiteWriter
{
    /// <summary>The windows of the large picture, always six columns apart. Moving the edge shows the drawing for the new width.</summary>
    private static readonly int[] Widths = [.. Enumerable.Range(0, 15).Select(i => 120 - 6 * i)];

    /// <summary>The components that the start page shows with a picture. All others are in the list below them.</summary>
    private static readonly string[] Chosen = ["Table", "LineChart", "Select", "TaskList", "Tree", "CodeBlock", "Calendar", "Charts", "Form"];

    /// <summary>The large pictures of the start page. Their code is on the page and is tested like every other.</summary>
    private static IReadOnlyList<Example> Shots { get; } =
    [
        Example.Of("Home", "Dashboard", "", () => new Stack(
            new Columns(
                new StatCard("Orders", 1420).Change(6.8).Trend(820, 932, 901, 934, 1290, 1330, 1420),
                new StatCard("Revenue", 18204).Change(2.1).Trend(12, 14, 13, 17, 16, 18, 19),
                new StatCard("Errors", 3).Change(-40, downIsGood: true).Trend(9, 8, 8, 5, 6, 4, 3),
                new Stack(
                    new ProgressBar("Backup", 78).Style(ProgressBarStyles.Gradient),
                    new ProgressBar("Upload", 31).Style(ProgressBarStyles.Gradient)).InPane("Jobs"))
                .Gap(1),
            new Columns(
                BarChart.From(servers, s => s.Name, s => s.Cpu).Style(BarChartStyles.ByValue).InPane("Servers"),
                new Timeline()
                    .Add("09:12", "Build", Tone.Success)
                    .Add("09:14", "Tests", Tone.Success)
                    .Add("09:20", "Online", Tone.Success)
                    .Add("09:31", "Load", Tone.Warning)
                    .InPane("Today"))
                .Gap(1))),
        Example.Of("Home", "Table", "", () => new Table("Service", "Load", "Last hour", "State")
            .Row("api", new ProgressBar(value: 41).Style(ProgressBarStyles.Gradient), new Sparkline(3, 5, 9, 6, 7, 12, 8), new Badge("ok", Tone.Success))
            .Row("worker", new ProgressBar(value: 93).Style(ProgressBarStyles.Gradient), new Sparkline(1, 2, 4, 8, 9, 11, 12), new Badge("busy", Tone.Warning))
            .Row("search", new ProgressBar(value: 64).Style(ProgressBarStyles.Gradient), new Sparkline(6, 5, 6, 7, 6, 5, 6), new Badge("ok", Tone.Success))
            .Row("mail", new ProgressBar(value: 0).Style(ProgressBarStyles.Gradient), new Sparkline(9, 8, 5, 3, 1, 0, 0), new Badge("down", Tone.Error))
            .Style(TableStyles.RoundedLines)
            .Expand()),
        new()
        {
            Component = "Home", Name = "Progress", Description = "",
            Build = _ => Release(0),
            Steps = _ => Step.Work(300, [.. Enumerable.Range(0, 13).Select(Release)]),
            Code = """
                UI.Live(live =>
                {
                    for (int i = 0; i < 13; i++)
                    {
                        live.Show(new Stack(
                            UI.Line().Accent("Release 2.0"),
                            new ProgressBar("Build  ", Math.Min(100, i * 25)),
                            new ProgressBar("Tests  ", Math.Clamp(i * 18 - 54, 0, 100)),
                            new ProgressBar("Upload ", Math.Clamp(i * 25 - 200, 0, 100)),
                            i < 12 ? UI.Line().Muted("3 jobs, they run one after the other") : UI.Line().Success("Version 2.0 is online")).Gap(1));
                        Thread.Sleep(300);
                    }
                });
                """,
        },
        new()
        {
            Component = "Home", Name = "Questions", Description = "",
            Build = _ => Questions(0),
            Steps = _ => [.. Step.Keys([.. Enumerable.Range(0, 11).Select(Questions)]).Select((step, i) => i is > 0 and < 4 ? new Step(step.Picture, TypedMs) : step)],
            Code = """
                string name = UI.Ask("Project name?");
                bool docker = UI.Confirm("Use Docker?", defaultToYes: true);
                string? region = UI.Select("Region?", ["London", "Durham", "Leeds"]);
                UI.Ok($"{name} runs in {region}");
                """,
        },
    ];

    private static UiComponent Release(int i) => new Stack(
        UI.Line().Accent("Release 2.0"),
        new ProgressBar("Build  ", Math.Min(100, i * 25)),
        new ProgressBar("Tests  ", Math.Clamp(i * 18 - 54, 0, 100)),
        new ProgressBar("Upload ", Math.Clamp(i * 25 - 200, 0, 100)),
        i < 12 ? UI.Line().Muted("3 jobs, they run one after the other") : UI.Line().Success("Version 2.0 is online")).Gap(1);

    /// <summary>A letter in the middle of a word stays as long as somebody needs to type the next one.</summary>
    private const int TypedMs = 200;

    /// <summary>The questions one key after the other.</summary>
    private static UiComponent Questions(int i)
    {
        const string Answer = "shop";
        var rows = new List<UiComponent> { UI.Line("Project name? ").Accent(Answer[..Math.Min(i, 4)]).Text(i < 5 ? "▏" : "") };
        if (i >= 5) rows.Add(UI.Line("Use Docker? ").Muted("[Y/n] ").Accent(i >= 6 ? "y" : "").Text(i < 6 ? "▏" : ""));
        if (i >= 7)
        {
            rows.Add(UI.Line("Region?"));
            string[] regions = ["London", "Durham", "Leeds"];
            rows.AddRange(regions.Select((r, n) => n == Math.Min(i - 7, 2) ? (UiComponent)UI.Line().Accent($"▶ {r}") : UI.Line($"  {r}")));
        }

        if (i >= 10) rows.Add(Lines.Ok("shop runs in Leeds"));
        while (rows.Count < 7) rows.Add(UI.Line(" "));
        return new Stack([.. rows]);
    }

    /// <summary>Three examples with their code: data, nesting, work.</summary>
    private static IReadOnlyList<Example> Pairs { get; } =
    [
        Example.Of("Home", "Give it your objects",
            "The properties become columns, numbers go to the right, and the table is as wide as it needs to be. There is no width to choose.",
            () => Table.From(servers)
                .Title("Servers")
                .Style(TableStyles.Rounded)),
        Example.Of("Home", "Put everything into everything",
            "Every component can hold every other one: cards beside bars, in a frame, below tabs. It is one expression.",
            () => new Pane(
                new TabBar("Overview", "Logs"),
                new Columns(
                    new StatCard("Orders", 1420).Change(6.8),
                    new Stack(
                        new ProgressBar("Backup", 78),
                        new ProgressBar("Upload", 31)
                            .Style(ProgressBarStyles.Warning)))
                    .Gap(3))
                .Title("Shop")
                .Style(PaneStyles.Gradient)),
        Example.Of("Home", "Say what happened",
            "Messages, warnings with details and small charts take their colors from the theme. In a file or a pipe they become plain text.",
            () => new Stack(
                Callout.Warning("The certificate of shop.example.com ends in 5 days."),
                new Sparkline(load).Label("Load").ShowNumbers(),
                Badge.From(servers, s => s.Name)
                    .Style(BadgeStyles.Dot))
                .Gap(1)),
    ];

    private void HomePage()
    {
        string themes = ThemeNames.All.Count.ToString(CultureInfo.InvariantCulture);
        string description = $"A .NET library that draws your data as tables, charts, progress and questions in the terminal. It follows the size of the window and has {themes} themes.";
        Index("page", "Consolette", "index.html", "", "The start page", ["home", "start page", "about", "speed", "performance", "benchmark", "aot"]);
        List<SitePicture> shots = [.. Shots.Select(s => _book.Draw((theme, width) => s.DrawFilm(theme, width), Widths, s.Theme))];

        var body = new StringBuilder("<section class=\"hero\"><div class=\"wrap\"><h1>Console output that people like to read</h1>");
        body.Append("<div class=\"pitch\"><p>Consolette is a library for .NET. You give it your data, it draws tables, charts, progress and questions that follow the size of the window.</p>");
        body.Append($"<p><a class=\"button\" href=\"getting-started.html\">Get started</a> <a href=\"{ComponentsFile}\">See all {_topics.Count} components</a></p></div></div></section>");
        body.Append(Console(shots));
        body.Append("<section class=\"pairs wrap\">");
        if (HasProgram) body.Append(ExampleHtml(Living, SiteText.Slug(Living.Name), "h2", tile: false, living: "Select"));
        foreach (Example pair in Pairs) body.Append(ExampleHtml(pair, SiteText.Slug(pair.Name), "h2", tile: false));
        body.Append(SampleDataHtml()).Append("</section>");
        body.Append($"<section class=\"parts\"><div class=\"wrap\"><h2 id=\"components\"><a href=\"#components\">{_topics.Count} components</a></h2><div class=\"tiles names-below\">");
        foreach (Topic topic in Chosen.Select(name => _topics.Find(t => t.Name == name)).OfType<Topic>()) body.Append(Cover(topic, topic.Blurb)).Append('\n');
        body.Append("</div><div class=\"index\">");
        foreach (var group in _topics.GroupBy(t => t.Group))
            body.Append($"<div><h3><a href=\"{ComponentsFile}#{GroupId(group.Key)}\">{SiteText.Escape(group.Key)}</a></h3>").AppendJoin("", group.Select(t => $"<a href=\"{t.File}\">{SiteText.Escape(t.Name)}</a>")).Append("</div>");
        body.Append("</div></div></section>");
        body.Append("<section class=\"install\"><div class=\"wrap\"><h2>Add it to your project</h2><p>.NET 10 is needed. There is no NuGet package yet, so take the project from the repository:</p><div class=\"codebox\">")
            .Append(SiteMarkdown.CopyButton("the installation")).Append(SiteText.Code("git clone https://github.com/fihorvat/Consolette\ndotnet add reference Consolette/src/Consolette/Consolette.csproj", "sh")).Append("</div></div></section>");
        body.Append(SpeedHtml());
        Page("index.html", "Console output that people like to read", description, body.ToString(), Kind.Home, $"<style>{ShotCss(shots)}</style>\n");
    }

    /// <summary>The large window with its ruler. The right edge can be moved. Below it: which picture, and which theme.</summary>
    private static string Console(List<SitePicture> shots)
    {
        var html = new StringBuilder($"<section class=\"console wrap\" aria-label=\"Pictures of the library\"><div class=\"window\" id=\"monitor\" data-widths=\"{string.Join(' ', Widths)}\" style=\"--from:{Widths[^1]}\"><div class=\"ruler\" aria-hidden=\"true\"><div>");
        for (int column = 10; column <= Widths[0]; column += 10) html.Append($"<span style=\"left:calc({column}*var(--step))\">{column}</span>");
        html.Append("</div></div>");
        for (int i = 0; i < shots.Count; i++)
        {
            Example shot = Shots[i];
            string id = SiteText.Slug(shot.Name);
            html.Append($"<div class=\"example shot{(i == 0 ? " on" : "")}\" id=\"{id}\"{(shots[i].Frames > 1 ? TimesOf(shots[i]) : "")}><div hidden><span class=\"name\">{shot.Name}</span></div>");
            for (int c = 0; c < shots[i].Cuts.Count; c++)
                foreach (string box in FilmText.Short(shots[i].Cuts[c].Html)) html.Append($"<div class=\"theme-combo{(c > 0 ? $" at-{shots[i].Cuts[c].Smallest}" : "")}\"{box}");
            html.Append(CodeHtml(shot.Code, open: false, shot.Name)).Append("</div>");
        }

        html.Append($"<input type=\"range\" id=\"width\" aria-label=\"Width of the window\" min=\"0\" max=\"{Widths.Length - 1}\" value=\"{Widths.Length - 1}\" hidden><div class=\"edge\" hidden><output id=\"columncount\" for=\"width\">{Widths[0]} columns</output></div>");
        html.Append("</div><div class=\"desk\"><fieldset class=\"keys\"><legend class=\"quiet\">Picture</legend>");
        for (int i = 0; i < shots.Count; i++)
            html.Append($"<label><input type=\"radio\" name=\"shot\" value=\"{SiteText.Slug(Shots[i].Name)}\"{(i == 0 ? " checked" : "")}><span>{Shots[i].Name}</span></label>");
        html.Append($"</fieldset><fieldset class=\"pads\"><legend class=\"quiet\">Theme</legend><p>{ThemeNames.All.Count} themes, and this is <b id=\"padname\">{ThemeNames.All[0].Name}</b>. One line in your program changes all colors.</p><div>");
        for (int t = 0; t < ThemeNames.All.Count; t++)
        {
            string name = SiteText.Escape(ThemeNames.All[t].Name);
            html.Append($"<label title=\"{name}\"><input type=\"radio\" name=\"pad\" value=\"{name}\" aria-label=\"{name}\"><span class=\"pad\" style=\"{ThemePaint.Of(ThemeNames.All[t].Theme).Pad}\"></span></label>");
        }

        return html.Append("</div></fieldset></div><ul class=\"facts\"><li>.NET 10</li><li>Windows, macOS and Linux</li><li>No dependencies</li><li>Ready for Native AOT</li><li>MIT license</li></ul></section>").ToString();
    }

    /// <summary>
    /// Which drawing of a large picture is visible at which width of the window, and how high the window is. A column has 9 pixels,
    /// and 7.5 on a phone, see --step in site.css.
    /// </summary>
    private static string ShotCss(List<SitePicture> shots) =>
        $"@media (min-width:861px){{\n{ShotCss(shots, 9)}}}\n@media (max-width:860px){{\n{ShotCss(shots, 7.5)}}}\n";

    private static string ShotCss(List<SitePicture> shots, double cell)
    {
        var css = new StringBuilder();
        string Below(int columns) => (columns * cell - 1).ToString(CultureInfo.InvariantCulture) + "px";
        for (int s = 0; s < shots.Count; s++)
        {
            string id = SiteText.Slug(Shots[s].Name);
            IReadOnlyList<Cut> cuts = shots[s].Cuts;
            for (int c = 1; c < cuts.Count; c++)
                css.Append($"@container monitor (max-width:{Below(cuts[c - 1].Smallest)}){{#{id}>.theme-combo{(c > 1 ? $".at-{cuts[c - 1].Smallest}" : ":not([class*=at-])")}{{display:none}}#{id}>.at-{cuts[c].Smallest}{{display:block}}}}\n");
        }

        // The box has the height of the highest picture, so nothing below it jumps when the picture changes.
        for (int w = 0; w < Widths.Length; w++)
        {
            int rows = shots.Max(p => p.Cuts.First(c => c.Smallest <= Widths[w]).Rows);
            css.Append(w == 0 ? $".shot{{--rows:{rows}}}\n" : $"@container monitor (max-width:{Below(Widths[w - 1])}){{.shot{{--rows:{rows}}}}}\n");
        }

        return css.ToString();
    }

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
        return $"<section class=\"speed\"><div class=\"wrap\"><h2 id=\"speed\"><a href=\"#speed\">Speed</a></h2>{html}{string.Concat(_texts.Where(IsLong).Select(LinkTo))}</div></section>";

        static string LinkTo(TextPage text) => $"<p><a href=\"{text.File}\">{SiteText.Escape(text.Page.Title)}</a>: {SiteText.Escape(text.Page.Description)}</p>";
    }
}
