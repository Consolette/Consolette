using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Playground;
using Consolette.Playground.Dashboards;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Site;
using Xunit;

namespace Consolette.Showcase.Tests;

// The dashboards on the site: their windows, their films and the programs that a reader takes.
public sealed partial class SiteGeneratorTests
{
    [GeneratedRegex("<pre class=\"term\" data-columns=\"(\\d+)\">\n(.*?)</pre>", RegexOptions.Singleline)] private static partial Regex WindowText();
    [GeneratedRegex("<pre id=\"([\\w-]+)\" data-file=\"([^\"]+)\"[^>]*><code>(.*?)</code></pre>", RegexOptions.Singleline)] private static partial Regex FileText();
    [GeneratedRegex("^consolette\\.film\\(\"([^\"]+)\",\"([^\"]+)\"\\);\n$")] private static partial Regex FilmFileText();

    public static TheoryData<string> Dashboards => [.. LiveDashboard.All.Select(info => info.Name)];

    private static string TextOf(string html) => WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", ""));

    [Fact]
    public void Every_dashboard_has_a_window_and_a_program_to_take()
    {
        string html = site.Read("dashboards.html"), search = site.Read("search.js");
        MatchCollection files = FileText().Matches(html);
        Assert.Equal(LiveDashboard.All.Count, files.Count);
        foreach ((DashboardInfo info, Match file) in LiveDashboard.All.Zip(files))
        {
            Assert.Contains($"<h2 id=\"{info.Name}\"><a href=\"#{info.Name}\">{info.Title}</a></h2><p>{info.Description}</p>", html);
            Assert.Contains($"data-live=\"{info.Name}\"", html);
            Assert.Contains($"\"dashboards.html#{info.Name}\"", search);

            DashboardCode code = DashboardCode.Of(info.Name);
            Assert.Equal(($"{info.Name}-code", code.File, code.Code), (file.Groups[1].Value, file.Groups[2].Value, TextOf(file.Groups[3].Value)));
            Assert.Contains($"data-copy=\"{info.Name}-code\"", html);
            Assert.Contains($"<code>{code.File}</code> and start it with <code>{code.Run}</code>", html);
        }

        foreach (string part in new[] { "LineChart", "Heatmap", "Progress", "DataGrid", "Split" }) Assert.Contains($"<a href=\"{SiteGenerator.FileOf(part)}\">{part}</a>", html[..html.IndexOf("id=\"commits\"", StringComparison.Ordinal)]);
    }

    [Theory]
    [MemberData(nameof(Dashboards))]
    public void The_program_of_a_dashboard_is_one_file(string name)
    {
        DashboardCode file = DashboardCode.Of(name);
        string[] lines = file.Code.Split('\n');
        Assert.Equal($"{name}.cs", file.File);
        Assert.StartsWith($"dotnet run {name}.cs", file.Run);
        Assert.Equal("#:package Consolette@*", lines[0]);

        string[] usings = [.. lines.Skip(2).TakeWhile(line => line.Length > 0)];
        Assert.Equal("using Consolette;", usings[^1]);
        Assert.All(usings[..^1], line => Assert.StartsWith("using System", line));
        Assert.Equal(usings.Length, lines.Count(line => line.StartsWith("using ", StringComparison.Ordinal) && !line.Contains(" var ")));
        Assert.Equal(usings.Length, usings.Distinct().Count());

        Assert.Contains("UI.FullScreen(", file.Code);
        Assert.Contains("every: TimeSpan.FromSeconds(1)", file.Code);
        foreach (string word in new[] { "namespace ", "Showcase", "Playground", "MadeUp", "\r", "\n\n\n" }) Assert.DoesNotContain(word, file.Code);
        Assert.Throws<ArgumentException>(() => DashboardCode.Of("nothing"));
    }

    [Fact]
    public void A_window_has_a_picture_for_every_width_and_the_start_page_has_all_dashboards_to_choose_from()
    {
        string start = site.Read("index.html");
        foreach (DashboardInfo info in LiveDashboard.All) Assert.Contains($"<input type=\"radio\" name=\"shot\" value=\"{info.Name}\"", start);
        Assert.Contains("<a class=\"code\" href=\"dashboards.html#monitor\">Take the code</a>", start);
        Assert.Equal(DashboardFilm.Widths.Length, WindowText().Count(start));

        using IDisposable scope = ThemeManager.Use(UiThemes.Aurora);
        MatchCollection pictures = WindowText().Matches(site.Read("dashboards.html"));
        Assert.Equal(LiveDashboard.All.Count * DashboardFilm.Widths.Length, pictures.Count);
        foreach (((DashboardInfo info, int columns), Match picture) in LiveDashboard.All.SelectMany(info => DashboardFilm.Widths, (info, columns) => (info, columns)).Zip(pictures))
        {
            Assert.Equal($"{columns}", picture.Groups[1].Value);
            string[] rows = TextOf(picture.Groups[2].Value).Split('\n');
            Assert.Equal(DashboardFilm.Height, rows.Length);
            string drawn = new Place(info.Start().DrawWithKeys(columns, DashboardFilm.Height)).Height(DashboardFilm.Height).ToText(columns);
            Assert.Equal(drawn.TrimEnd(), string.Join('\n', rows.Select(row => row.TrimEnd())).TrimEnd());
        }
    }

    // ------------------------------------------------------------------ films

    /// <summary>A film is made from few drawings. Here one of its pictures is compared with a real drawing of every theme, cell by cell.</summary>
    [Theory]
    [MemberData(nameof(Dashboards))]
    public void A_film_shows_in_every_theme_what_the_library_draws(string name)
    {
        DashboardInfo info = LiveDashboard.Find(name)!;
        foreach ((int i, int columns) in DashboardFilm.Widths.Index())
        {
            DashboardFilm film = DashboardFilm.Of(info, columns);
            Assert.Equal(DashboardFilm.Pictures, film.Frames.Count);
            Assert.All(film.Frames, rows => Assert.Equal(DashboardFilm.Height, rows.Length));

            int at = 5 + 17 * i;
            LiveDashboard live = info.Start();
            for (int picture = 0; picture < at; picture++)
            {
                DashboardFilm.Draw(live, 0, columns); // a list remembers where it was drawn the last time
                info.Next(live, picture);
            }

            for (int theme = 0; theme < ThemeNames.All.Count; theme++)
            {
                Drawing drawing = DashboardFilm.Draw(live, theme, columns);
                Assert.Equal(drawing.Front, film.Fronts[theme]);
                List<(char Letter, string Front, string Back, string Effects)> drawn = [.. drawing.Runs.SelectMany(run => run.Text.Where(c => c != '\n').Select(c => (c, run.Front == drawing.Front ? "" : run.Front, run.Back, run.Effects)))];
                List<(char Letter, string Front, string Back, string Effects)> shown = [.. film.Frames[at].SelectMany(row => film.Rows[row])
                    .SelectMany(piece => piece.Text.Select(c => (c, film.Looks[piece.Look].Front[theme], film.Looks[piece.Look].Back[theme], film.Looks[piece.Look].Effects[theme])))];
                Assert.Equal(drawn.Count, shown.Count);
                int other = drawn.Zip(shown).ToList().FindIndex(pair => (pair.First.Letter, pair.First.Effects) != (pair.Second.Letter, pair.Second.Effects)
                    || !DashboardFilm.AreNear([pair.First.Front, pair.First.Back], [pair.Second.Front, pair.Second.Back]));
                Assert.True(other < 0, $"{name} with {columns} columns in {ThemeNames.All[theme].Name}: {(other < 0 ? "" : $"{drawn[other]} is {shown[other]} in the film")}");
            }
        }
    }

    /// <summary>The first key brings the library itself in the place of the film, in the middle of it too. Nobody sees a cut.</summary>
    [Theory]
    [MemberData(nameof(Dashboards))]
    public void The_library_goes_on_from_every_picture_of_a_film(string name)
    {
        foreach (int columns in DashboardFilm.Widths)
        {
            DashboardFilm film = DashboardFilm.Of(LiveDashboard.Find(name)!, columns);
            for (int picture = 0; picture < DashboardFilm.Pictures; picture++)
            {
                PlaySession play = Playbook.Open(name);
                play.GoTo(picture, columns, DashboardFilm.Height);
                string[] shown = [.. film.Frames[picture].Select(row => string.Concat(film.Rows[row].Select(piece => piece.Text)).TrimEnd())];
                string[] drawn = [.. play.ToText(columns, DashboardFilm.Height).Split('\n').Select(row => row.TrimEnd())];
                Assert.Equal(shown.Length, drawn.Length);
                int other = shown.Zip(drawn).ToList().FindIndex(pair => pair.First != pair.Second);
                Assert.True(other < 0, $"{name} with {columns} columns, picture {picture}, row {other}:\n{(other < 0 ? "" : $"{shown[other]}\n{drawn[other]}")}");
            }
        }
    }

    /// <summary>What site.js does with the file: it goes from picture to picture by the rows that are new, and after the last one the first comes again.</summary>
    [Fact]
    public void The_file_of_a_film_gives_all_of_its_pictures()
    {
        Assert.Equal(LiveDashboard.All.Count * DashboardFilm.Widths.Length, Directory.GetFiles(Path.Combine(site.Plain, "films")).Length);
        foreach (DashboardInfo info in LiveDashboard.All)
        {
            foreach (int columns in DashboardFilm.Widths)
            {
                Match file = FilmFileText().Match(site.Read($"films/{info.Name}-{columns}.js"));
                Assert.Equal($"{info.Name}-{columns}", file.Groups[1].Value);
                using var packed = new GZipStream(new MemoryStream(Convert.FromBase64String(file.Groups[2].Value)), CompressionMode.Decompress);
                string[] lines = new StreamReader(packed, Encoding.UTF8).ReadToEnd().Split('\n');

                DashboardFilm film = DashboardFilm.Of(info, columns);
                int pictures = int.Parse(lines[0]);
                Assert.Equal(film.Frames.Count, pictures);
                string[] rows = lines[(2 + pictures)..];
                Assert.Equal(film.Rows.Select(row => string.Concat(row.Select(piece => piece.Text))), rows.Select(TextOf));

                int[] now = [.. lines[1].Split(' ').Select(int.Parse)];
                Assert.Equal(film.Frames[0], now);
                for (int picture = 1; picture <= pictures; picture++)
                {
                    foreach (string change in lines[2 + picture % pictures].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        int[] pair = [.. change.Split(':').Select(int.Parse)];
                        now[pair[0]] = pair[1];
                    }

                    Assert.Equal(film.Frames[picture % pictures], now);
                }
            }
        }
    }

    [Fact]
    public void Colors_are_near_when_nobody_sees_a_difference()
    {
        Assert.True(DashboardFilm.AreNear(["#102030", ""], ["#121f30", ""]));
        Assert.False(DashboardFilm.AreNear(["#102030"], ["#132030"]));
        Assert.False(DashboardFilm.AreNear(["#102030"], [""]));
    }
}
