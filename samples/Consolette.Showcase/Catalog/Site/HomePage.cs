using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Site;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

// The start page: a large picture that follows its width, three examples, all components, the speed.
internal sealed partial class SiteWriter
{
    /// <summary>The windows of the large picture. Moving the edge shows the drawing for the new width.</summary>
    private static readonly int[] Widths = [120, 104, 92, 80, 66, 54, 44, 34];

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
                Tree.From(project, f => f.Name, f => f.Children).InPane("Project"))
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
            Steps = _ => [.. Enumerable.Range(0, 13).Select(Release)],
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
                        Thread.Sleep(200);
                    }
                });
                """,
        },
        new()
        {
            Component = "Home", Name = "Questions", Description = "",
            Build = _ => Questions(0),
            Steps = _ => [.. Enumerable.Range(0, 15).Select(Questions)],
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

    /// <summary>The questions one key after the other.</summary>
    private static UiComponent Questions(int i)
    {
        const string Answer = "shop";
        var rows = new List<UiComponent> { UI.Line("Project name? ").Accent(Answer[..Math.Min(i, 4)]).Text(i < 5 ? "▏" : "") };
        if (i >= 5) rows.Add(UI.Line("Use Docker? ").Muted("[Y/n] ").Accent(i >= 7 ? "y" : "").Text(i < 7 ? "▏" : ""));
        if (i >= 8)
        {
            rows.Add(UI.Line("Region?"));
            int chosen = i < 10 ? 0 : i < 11 ? 1 : 2;
            string[] regions = ["London", "Durham", "Leeds"];
            rows.AddRange(regions.Select((r, n) => n == chosen ? (UiComponent)UI.Line().Accent($"▶ {r}") : UI.Line($"  {r}")));
        }

        if (i >= 13) rows.Add(Lines.Ok("shop runs in Leeds"));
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
        const string Description = "A .NET library that draws your data as tables, charts, progress and questions in the terminal. It follows the size of the window and has 33 themes.";
        string description = Description.Replace("33", ThemeNames.All.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Index("Consolette", "index.html", "Page", "Start");
        List<SitePicture> shots = [.. Shots.Select(s => _book.Draw(s.DrawFrames, Widths, s.Theme))];

        var body = new StringBuilder("<section class=\"hero\"><h1>Console output that people like to read</h1>");
        body.Append("<div class=\"pitch\"><p>Consolette is a library for .NET. You give it your data, it draws tables, charts, progress and questions that follow the size of the window.</p>");
        body.Append("<p><a class=\"button\" href=\"getting-started.html\">Get started</a> <a href=\"#components\">See all components</a></p></div></section>");
        body.Append(Console(shots));
        body.Append("<section class=\"install\"><h2>Add it to your project</h2><p>.NET 10 is needed. There is no NuGet package yet, so add the project from the repository:</p><div class=\"codebox\">")
            .Append(SiteMarkdown.CopyButton).Append(SiteText.Code("dotnet add reference path/to/Consolette/src/Consolette/Consolette.csproj", "sh")).Append("</div></section>");
        body.Append("<section class=\"pairs\">");
        if (HasProgram) body.Append(ExampleHtml(Living, SiteText.Slug(Living.Name), "h2", tile: false, living: "Select"));
        foreach (Example pair in Pairs) body.Append(ExampleHtml(pair, SiteText.Slug(pair.Name), "h2", tile: false));
        body.Append(SampleDataHtml()).Append("</section>");
        body.Append("<section class=\"parts\"><h2 id=\"components\"><a href=\"#components\">Components</a></h2>");
        foreach (var group in _topics.GroupBy(t => t.Group))
        {
            body.Append($"<h3>{SiteText.Escape(group.Key)}</h3><div class=\"tiles\">");
            foreach (Topic topic in group)
                body.Append(Best(topic.Examples) is { } best
                    ? Thumb(best, topic, topic.Name).Replace("</span></a>", $"</span><span class=\"desc\">{SiteText.Escape(topic.Blurb)}</span></a>", StringComparison.Ordinal)
                    : $"<a class=\"thumb\" href=\"{topic.File}\"><span class=\"what\">{SiteText.Escape(topic.Name)}</span><span class=\"desc\">{SiteText.Escape(topic.Blurb)}</span></a>");
            body.Append("</div>");
        }

        body.Append("</section>").Append(SpeedHtml());
        Page("index.html", "Console output that people like to read", description, body.ToString(), Kind.Home, $"<style>{ShotCss(shots)}</style>\n");
    }

    /// <summary>The screen with its controls: which picture, how wide, which theme.</summary>
    private static string Console(List<SitePicture> shots)
    {
        var html = new StringBuilder($"<section class=\"console\" aria-label=\"Pictures of the library\"><div class=\"monitor\" id=\"monitor\" data-widths=\"{string.Join(' ', Widths)}\">");
        for (int i = 0; i < shots.Count; i++)
        {
            Example shot = Shots[i];
            string id = SiteText.Slug(shot.Name);
            html.Append($"<div class=\"example shot{(i == 0 ? " on" : "")}\" id=\"{id}\"{(shots[i].Frames > 1 ? $" data-frames=\"{shots[i].Frames}\" data-step=\"{shots[i].Step}\"" : "")}><div hidden><span class=\"name\">{shot.Name}</span></div>");
            for (int c = 0; c < shots[i].Cuts.Count; c++)
                foreach (string box in shots[i].Cuts[c].Html) html.Append($"<div class=\"theme-combo{(c > 0 ? $" at-{shots[i].Cuts[c].Smallest}" : "")}\"{box}");
            html.Append(CodeHtml(shot.Code, open: false)).Append("</div>");
        }

        html.Append("</div><div class=\"desk\"><fieldset class=\"keys\"><legend>Picture</legend>");
        for (int i = 0; i < shots.Count; i++)
            html.Append($"<label><input type=\"radio\" name=\"shot\" value=\"{SiteText.Slug(Shots[i].Name)}\"{(i == 0 ? " checked" : "")}><span>{Shots[i].Name}</span></label>");
        html.Append("<button type=\"button\" id=\"turn\" aria-pressed=\"false\">Change by itself</button></fieldset>");
        html.Append($"<div class=\"fader\"><label for=\"width\">Window</label><input type=\"range\" id=\"width\" min=\"0\" max=\"{Widths.Length - 1}\" value=\"{Widths.Length - 1}\"><output id=\"columncount\" for=\"width\">{Widths[0]} columns</output></div>");
        html.Append("<fieldset class=\"pads\"><legend>Theme <span id=\"padname\"></span></legend><div>");
        for (int t = 0; t < ThemeNames.All.Count; t++)
        {
            string name = SiteText.Escape(ThemeNames.All[t].Name);
            html.Append($"<label title=\"{name}\"><input type=\"radio\" name=\"pad\" value=\"{name}\" aria-label=\"{name}\"><span class=\"pad\" style=\"{ThemePaint.Of(ThemeNames.All[t].Theme).Pad}\"></span></label>");
        }

        return html.Append("</div></fieldset></div></section>").ToString();
    }

    /// <summary>Which drawing of a large picture is visible at which width of the box, and how high the box is.</summary>
    private static string ShotCss(List<SitePicture> shots)
    {
        var css = new StringBuilder();
        for (int s = 0; s < shots.Count; s++)
        {
            string id = SiteText.Slug(Shots[s].Name);
            IReadOnlyList<Cut> cuts = shots[s].Cuts;
            for (int c = 1; c < cuts.Count; c++)
            {
                css.Append($"@container monitor (max-width:calc({cuts[c - 1].Smallest}ch - 1px)){{#{id}>.theme-combo{(c > 1 ? $".at-{cuts[c - 1].Smallest}" : ":not([class*=at-])")}{{display:none}}#{id}>.at-{cuts[c].Smallest}{{display:block}}}}\n");
            }
        }

        // The box has the height of the highest picture, so nothing below it jumps when the picture changes.
        for (int w = 0; w < Widths.Length; w++)
        {
            int rows = shots.Max(p => p.Cuts.First(c => c.Smallest <= Widths[w]).Rows);
            css.Append(w == 0 ? $".shot{{--rows:{rows}}}\n" : $"@container monitor (max-width:calc({Widths[w - 1]}ch - 1px)){{.shot{{--rows:{rows}}}}}\n");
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
            int colors = ClassName().Matches(cut.Html[0]).Select(m => m.Value).Distinct().Count();
            double points = Math.Min(colors, 6) + (cut.Rows is >= 3 and <= 9 ? 3 : cut.Rows > 12 ? -4 : 0) + (cut.Columns is >= 18 and <= 40 ? 2 : 0);
            if (points > most) (best, most) = (example, points);
        }

        return best;
    }

    [GeneratedRegex("class=\"S\\w+\"")] private static partial Regex ClassName();

    // ------------------------------------------------------------------ speed

    /// <summary>The table and the sentence about speed, taken from README.md so there is only one place with numbers.</summary>
    private string SpeedHtml()
    {
        string readme = SiteGenerator.ReadEmbedded("README.md").ReplaceLineEndings("\n");
        int start = readme.IndexOf("\n## Speed\n", StringComparison.Ordinal);
        if (start < 0) return "";
        int end = readme.IndexOf("\n## ", start + 5, StringComparison.Ordinal);
        string html = SiteMarkdown.Html(readme[(start + "\n## Speed\n".Length)..(end < 0 ? readme.Length : end)]);
        // A bar below every time. Both columns have the same measure (site.css), whatever their width is, or one library looks faster than it is.
        html = BodyRow().Replace(html, row =>
        {
            List<double?> times = [.. BodyCell().Matches(row.Value).Select(c => Milliseconds(c.Groups[1].Value))];
            double longest = times.Max() ?? 0;
            int cell = 0;
            return longest <= 0 ? row.Value : BodyCell().Replace(row.Value, c =>
                times[cell++] is { } time ? $"<td class=\"time\">{c.Groups[1].Value}<span class=\"bar\" style=\"--part:{Math.Max(0.01, time / longest).ToString("0.###", CultureInfo.InvariantCulture)}\"></span></td>" : c.Value);
        });
        return $"<section class=\"speed\"><h2 id=\"speed\"><a href=\"#speed\">Speed</a></h2>{html}{string.Concat(_texts.Where(IsLong).Select(LinkTo))}</section>";

        static string LinkTo(TextPage text) => $"<p><a href=\"{text.File}\">{SiteText.Escape(text.Page.Title)}</a>: {SiteText.Escape(text.Page.Description)}</p>";
    }

    private static double? Milliseconds(string cell) => TimeText().Match(cell) is { Success: true } time
        ? double.Parse(time.Groups[1].Value, CultureInfo.InvariantCulture) * time.Groups[2].Value switch { "s" => 1000, "ms" => 1, "ns" => 0.000001, _ => 0.001 }
        : null;

    [GeneratedRegex("<tr><td.*?</tr>")] private static partial Regex BodyRow();
    [GeneratedRegex("<td[^>]*>(.*?)</td>")] private static partial Regex BodyCell();
    [GeneratedRegex(@"^([\d.]+) (s|ms|µs|μs|ns)$")] private static partial Regex TimeText();
}
