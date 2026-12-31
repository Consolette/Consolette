namespace Consolette.Showcase.Catalog.Site;

/// <summary>A program in one file that a reader can take.</summary>
/// <param name="File">The name of the file.</param>
/// <param name="Run">The command that runs it.</param>
/// <param name="About">What a reader has to know who takes it, as Markdown.</param>
/// <param name="Code">All of it.</param>
internal sealed record CodeFile(string File, string Run, string About, string Code);

/// <summary>
/// A dashboard as one file. It is made from the files of this repository: the program, the dashboard and the class that reads the real numbers.
/// </summary>
internal static class DashboardCode
{
    /// <summary>The file for a dashboard of <see cref="Playground.Dashboards.LiveDashboard.All"/>.</summary>
    public static CodeFile Of(string dashboard) => dashboard switch
    {
        "monitor" => Together("monitor.cs", "", "It reads the numbers of your own computer, on Windows, macOS and Linux.",
            """
            var computer = new ThisComputer();
            var monitor = new SystemMonitor(ThisComputer.Name, ThisComputer.About);

            UI.FullScreen(
                () => monitor.Show(computer.Read()).Draw(UI.Terminal.Size.Width, UI.Terminal.Size.Height - 1),
                keys => keys.On("p", "pause", monitor.Pause),
                every: TimeSpan.FromSeconds(1));
            """, "SystemMonitor.cs", "ThisComputer.cs"),
        "commits" => Together("commits.cs", "", "It reads the repository in which you start it, or the one in the folder that you name.",
            """
            var git = new GitFolder(args.Length > 0 ? args[0] : ".");
            if (git.Read().Count == 0)
            {
                UI.Error("There are no commits here.");
                return;
            }

            var history = new GitHistory(git.Name ?? "", git.Branch, git.ChangesOf);

            UI.FullScreen(
                () => history.Show(DateTime.Now, git.Read()).Draw(UI.Terminal.Size.Width, UI.Terminal.Size.Height - 1),
                keys => keys.On("Enter", "show the diff", history.Open, when: () => history.Page is null)
                    .On("Esc", "back", history.Close, when: () => history.Page is not null)
                    .On("c", "copy the id", () => UI.Copy(history.Commits.CurrentItem?.Id ?? "")),
                every: TimeSpan.FromSeconds(1));
            """, "GitHistory.cs", "GitFolder.cs"),
        "traffic" => Together("traffic.cs", " access.log", "It follows the access log of a web server, line by line.",
            """
            if (args.Length == 0 || !File.Exists(args[0]))
            {
                UI.Error("Which log? For example: dotnet run traffic.cs access.log");
                return;
            }

            var log = new AccessLog(args[0]);
            var traffic = new WebTraffic(Path.GetFileName(args[0]));

            UI.FullScreen(
                () => traffic.Show(DateTime.Now, log.Read()).Draw(UI.Terminal.Size.Width, UI.Terminal.Size.Height - 1),
                keys => keys.On("p", "pause", traffic.Pause),
                every: TimeSpan.FromSeconds(1));
            """, "WebTraffic.cs", "AccessLog.cs"),
        "uptime" => Together("uptime.cs", " https://example.com", "It asks the addresses that you name, all of them every five seconds.",
            """
            if (args.Length == 0)
            {
                UI.Error("Which addresses? For example: dotnet run uptime.cs example.com localhost:5000");
                return;
            }

            Uri[] addresses = [.. args.Select(address => new Uri(address.Contains("://") ? address : $"http://{address}"))];
            Service[] services = [.. addresses.Select(address => new Service(address.Authority, $"{address}"))];
            using var web = new WebQuestions(services);
            var uptime = new Uptime(services).Show(await web.Ask());

            UI.FullScreen(
                () => uptime.Show(web.Read()).Draw(UI.Terminal.Size.Width, UI.Terminal.Size.Height - 1),
                keys => keys.On("p", "pause", uptime.Pause),
                every: TimeSpan.FromSeconds(1));
            """, "Uptime.cs", "WebQuestions.cs"),
        _ => throw new ArgumentException($"There is no program for the dashboard '{dashboard}'.", nameof(dashboard)),
    };

    private static CodeFile Together(string file, string words, string about, string program, params string[] sources)
    {
        string[][] files = [.. sources.Select(source => SiteGenerator.ReadEmbedded("code:" + source).ReplaceLineEndings("\n").Trim().Split('\n'))];
        IEnumerable<string> usings = files.SelectMany(lines => lines.Where(line => IsHead(line) && line.StartsWith("using System", StringComparison.Ordinal))).Distinct().Order(StringComparer.Ordinal);
        string types = string.Join("\n\n", files.Select(lines => string.Join('\n', lines.Where(line => !IsHead(line))).Trim()));
        return new CodeFile(file, $"dotnet run {file}{words}", about,
            $"#:package Consolette@*\n\n{string.Join('\n', usings.Append("using Consolette;"))}\n\n{program.ReplaceLineEndings("\n")}\n\n{types}");

        static bool IsHead(string line) => line.StartsWith("using ", StringComparison.Ordinal) || line.StartsWith("namespace ", StringComparison.Ordinal);
    }
}
