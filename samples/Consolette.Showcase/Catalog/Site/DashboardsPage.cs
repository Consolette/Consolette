using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Playground.Dashboards;
using Consolette.Showcase.Catalog.Site;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

// The dashboards: each one lives in a window of its own, and below it stands the whole program.
internal sealed partial class SiteWriter
{
    private const string DashboardsFile = "dashboards.html";

    private static readonly double[] Loads = [38, 44, 41, 57, 63, 60, 72, 68, 81, 77, 64, 59, 52, 61, 48, 43];

    /// <summary>What people type when they look for one of the dashboards.</summary>
    private static readonly Dictionary<string, string[]> OtherWords = new()
    {
        ["monitor"] = ["monitor", "server monitor", "cpu", "memory", "processes", "resources"],
        ["commits"] = ["commits", "repository", "contributors", "git log"],
        ["traffic"] = ["access log", "requests", "web server", "visitors", "statistics"],
        ["uptime"] = ["health check", "ping", "status page", "services", "availability"],
    };

    /// <summary>The smallest dashboard: two areas, what is in them, and how often it is drawn.</summary>
    private static Example YourOwn { get; } = new()
    {
        Component = "Dashboards",
        Name = "Two areas, once a second",
        Description = "Name the areas, fill them and say how often. The picture fits every window, and only what has changed is written.",
        Build = _ => Own(Loads.Length),
        Steps = _ => Step.Round(1000, [.. Enumerable.Range(6, Loads.Length - 5).Select(Own)]),
        Code = """
            var load = new List<double>();
            UI.FullScreen(() =>
            {
                load.Add(Random.Shared.Next(100)); // your number
                var chart = new LineChart().Add("Load", load);
                return new Split("load", "servers")
                    .Show("load", chart.Min(0).Max(100))
                    .Show("servers", Table.From(servers));
            }, every: TimeSpan.FromSeconds(1));
            """,
    };

    private static UiComponent Own(int moments) => new Split("load", "servers")
        .Show("load", new LineChart().Add("Load", Loads.Take(moments)).Min(0).Max(100))
        .Show("servers", Table.From(servers))
        .Height(20);

    private void DashboardsPage()
    {
        const string Description = "Whole screens for the terminal that fit every window and refresh by themselves: a system monitor, a git history, web traffic and uptime. Each one is a single file of C#.";
        Index("page", "Dashboards", DashboardsFile, "", Description, ["dashboard", "live", "refresh", "real time", "full screen", "resize"]);
        var body = new StringBuilder("<section class=\"hero ground\"><div class=\"full\"><h1>Dashboards</h1>")
            .Append("<p class=\"lead\">Whole screens that fit every window and refresh by themselves. Each one is a single file that you can take. The numbers on this page are made up, in your terminal they are real.</p></div></section>\n");
        foreach (DashboardInfo info in LiveDashboard.All)
        {
            Index("example", info.Title, $"{DashboardsFile}#{info.Name}", "Dashboards", info.Description, OtherWords[info.Name]);
            body.Append($"<section class=\"board ground\"><div class=\"full\"><h2 id=\"{info.Name}\"><a href=\"#{info.Name}\">{SiteText.Escape(info.Title)}</a></h2><p>{SiteText.Escape(info.Description)}</p>")
                .Append(LiveWindow([info], info.Name + "-live")).Append(FileHtml(DashboardCode.Of(info.Name), info.Name + "-code")).Append("</div></section>\n");
        }

        body.Append("<section class=\"lines own cells\"><h2 id=\"own\"><span>Build your own</span> <span></span></h2>").Append(LineHtml(YourOwn)).Append("</section>\n");
        Page(DashboardsFile, "Dashboards", Description, body.ToString(), Kind.Show, PlainLink(DashboardsFile));
        string programs = string.Concat(LiveDashboard.All.Select(info => (info, code: DashboardCode.Of(info.Name))).Select(one =>
            $"## {one.info.Title}\n\n{one.info.Description} {one.code.About} Save it as `{one.code.File}` and start it with `{one.code.Run}`.\n\n```csharp\n{one.code.Code}\n```\n\n"));
        _plain.Add(new PlainPage(Start, "Dashboards", PlainOf(DashboardsFile), Description, $"## {YourOwn.Name}\n\n{YourOwn.Description}\n\n```csharp\n{YourOwn.Code}\n```\n\n{programs}"));
    }

    /// <summary>The program: a button that takes it, how it is run, what it is made of, and all of its lines.</summary>
    private string FileHtml(DashboardCode file, string id)
    {
        string lines = file.Code.Split('\n').Length.ToString(CultureInfo.InvariantCulture);
        IEnumerable<string> parts = _topics.Where(topic => Uses(file.Code, topic.Name)).Select(topic => $"<a href=\"{topic.File}\">{SiteText.Escape(topic.Name)}</a>");
        string code = SiteText.Code(file.Code).Replace("<pre ", $"<pre id=\"{id}\" data-file=\"{file.File}\" ", StringComparison.Ordinal);
        return $"<div class=\"file\"><p class=\"get\"><button type=\"button\" class=\"button\" data-copy=\"{id}\">Copy the code</button> <span>One file with {lines} lines. Save it as <code>{file.File}</code> and start it with <code>{file.Run}</code>. {SiteText.Escape(file.About)}</span></p>"
            + $"<details class=\"whole\"><summary>Show the code</summary>{code}</details><p class=\"near\"><span>Made with</span> {string.Join(" ", parts)}</p></div>";
    }

    /// <summary>True when code makes a component: with new, with a method of its class, or with a method of UI that has its name.</summary>
    private static bool Uses(string code, string component)
    {
        string name = component == "Progress" ? "ProgressBar" : Regex.Escape(component); // this page has a shorter name than its class
        return Regex.IsMatch(code, $@"new {name}(<\w+>)?\(|(?<![.\w]){name}\.[A-Z]\w*\(|\bUI\.{name}\(");
    }
}
