using System.Globalization;
using System.IO.Compression;
using System.Text;
using Consolette.Playground.Dashboards;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// The windows with a dashboard that goes on by itself: the large one of the start page, and one for each dashboard on their own page.
internal sealed partial class SiteWriter
{
    private const string FilmFolder = "films";

    private readonly Dictionary<(string, int), IReadOnlyList<string>> _rows = [];

    /// <summary>
    /// A window with a dashboard. The page has its first picture for every width, and CSS shows the one that fits. site.js plays the film, and
    /// with the first key or click the library itself takes its place. The right edge can be pulled.
    /// </summary>
    /// <param name="choice">The dashboards to choose from. The first one is shown.</param>
    /// <param name="id">The first part of the names of the controls.</param>
    private string LiveWindow(IReadOnlyList<DashboardInfo> choice, string id)
    {
        DashboardInfo first = choice[0];
        var html = new StringBuilder($"<div class=\"monitor\" id=\"{id}\" data-seconds=\"{DashboardFilm.Milliseconds / 1000}\"{(HasProgram ? " data-runs" : "")}>");
        html.Append("<div class=\"live cells\" role=\"img\" data-live=\"").Append(first.Name).Append($"\" data-rows=\"{DashboardFilm.Height}\" aria-label=\"{Picture(first)}\">");
        foreach (int columns in DashboardFilm.Widths)
        {
            IReadOnlyList<string> rows = RowsOf(first, columns);
            html.Append(CultureInfo.InvariantCulture, $"<pre class=\"term\" data-columns=\"{columns}\">\n")
                .AppendJoin('\n', DashboardFilm.Of(first, columns).Frames[0].Select(row => $"<span>{rows[row]}</span>")).Append("</pre>");
        }

        html.Append($"</div><input type=\"range\" id=\"{id}-width\" aria-label=\"Width of the window\" hidden><div class=\"edge\" hidden><output for=\"{id}-width\"></output></div>");
        html.Append("<div class=\"under\">");
        if (choice.Count > 1)
        {
            html.Append("<fieldset class=\"keys\" hidden><legend class=\"quiet\">Dashboard</legend>");
            foreach (DashboardInfo info in choice)
                html.Append($"<label><input type=\"radio\" name=\"shot\" value=\"{info.Name}\" data-label=\"{Picture(info)}\"{(info == first ? " checked" : "")}><span>{SiteText.Escape(info.Title)}</span></label>");
            html.Append("</fieldset>");
        }

        string code = choice.Count > 1 ? $"<a class=\"code\" href=\"{DashboardsFile}#{first.Name}\">Take the code</a>" : "";
        return html.Append($"<p class=\"said\" hidden></p>{code}<button type=\"button\" class=\"playbtn\" hidden>Pause</button></div></div>").ToString();

        static string Picture(DashboardInfo info) => $"{SiteText.Escape(info.Title)}: {SiteText.Escape(info.Description)}";
    }

    private IReadOnlyList<string> RowsOf(DashboardInfo info, int columns) =>
        _rows.TryGetValue((info.Name, columns), out IReadOnlyList<string>? rows) ? rows : _rows[(info.Name, columns)] = _book.Rows(DashboardFilm.Of(info, columns));

    /// <summary>
    /// One file for every dashboard and width. A film is half a megabyte of text that repeats itself, and packed it is as large as a small photo.
    /// It is a script with one call, because a page that is opened from a disk may load nothing else.
    /// </summary>
    private void Films()
    {
        Directory.CreateDirectory(Path.Combine(_directory, FilmFolder));
        foreach (DashboardInfo info in LiveDashboard.All)
            foreach (int columns in DashboardFilm.Widths)
                Save($"{FilmFolder}/{info.Name}-{columns}.js", $"consolette.film(\"{info.Name}-{columns}\",\"{Convert.ToBase64String(Packed(FilmLines(DashboardFilm.Of(info, columns), RowsOf(info, columns))))}\");\n");
    }

    /// <summary>
    /// A film as text: the number of its pictures, all rows of the first one, then a line for every picture with the rows that are new in it
    /// ("5:38" is row 38 at the place 5; the first picture comes after the last one), and then the rows themselves.
    /// </summary>
    internal static string FilmLines(DashboardFilm film, IReadOnlyList<string> rows)
    {
        var text = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{film.Frames.Count}\n").AppendJoin(' ', film.Frames[0]).Append('\n');
        for (int picture = 0; picture < film.Frames.Count; picture++)
        {
            int[] now = film.Frames[picture], before = film.Frames[picture > 0 ? picture - 1 : ^1];
            text.AppendJoin(' ', now.Index().Where(row => row.Item != before[row.Index]).Select(row => $"{row.Index}:{row.Item}")).Append('\n');
        }

        return text.AppendJoin('\n', rows).ToString();
    }

    private static byte[] Packed(string text)
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.SmallestSize)) zip.Write(Encoding.UTF8.GetBytes(text));
        return packed.ToArray();
    }
}
