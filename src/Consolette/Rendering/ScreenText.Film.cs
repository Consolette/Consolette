using System.Globalization;
using System.Text;

namespace Consolette.Rendering;

// A film as an SVG picture that plays by itself. Every row that changes is written once for every look that it has, and CSS shows
// it at its time. Without a script, so it plays in a README too.
public static partial class ScreenText
{
    /// <summary>The pictures of a film are this far from each other. More of them make a large file and look the same.</summary>
    private const double FilmStep = 0.08;

    /// <summary>What one row shows from one picture to another one.</summary>
    private readonly record struct RowTime(int Row, string Content, int From, int To);

    /// <summary>The pictures with their times in seconds, played again and again.</summary>
    internal static string Film(IReadOnlyList<(double At, ScreenBuffer Picture)> pictures, double seconds, int width, UiTheme theme, string? title)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(seconds / FilmStep)), rows = 0;
        var frames = new List<(int Step, ScreenBuffer Picture)>();
        foreach ((double at, ScreenBuffer picture) in pictures)
        {
            int step = Math.Min(steps - 1, (int)Math.Round(at / FilmStep));
            if (frames.Count > 0 && frames[^1].Step == step) frames.RemoveAt(frames.Count - 1); // nobody sees two in one step
            frames.Add((step, picture));
            for (int row = picture.Height; row > rows; row--)
            {
                if (End(picture, row - 1) > 0) rows = row;
            }
        }

        List<RowTime> times = [];
        for (int row = 0; row < rows; row++) AddRow(times, frames, row, steps, theme);

        // The names of the rules belong to this film: a page can have several.
        string id = Id(times);
        StringBuilder svg = SvgWindow(width, Math.Max(1, rows), theme, title, Rules(times, steps, id));
        svg.Append($"<g {Words(theme)}>\n");
        Dictionary<string, int> uses = [];
        foreach (RowTime time in times) uses[time.Content] = uses.GetValueOrDefault(time.Content) + 1;
        var known = new Dictionary<string, int>();
        foreach (RowTime time in times)
        {
            bool always = time.From == 0 && time.To == steps;
            if (always) svg.Append("<g>");
            else svg.Append(CultureInfo.InvariantCulture, $"<g class=\"f{id} l{time.To - time.From}{id}\"{(time.To == steps ? "" : " visibility=\"hidden\"")} style=\"animation-delay:{(time.From - steps) * FilmStep:0.##}s\">");
            // What comes back, such as a turning sign, is written only once.
            if (known.TryGetValue(time.Content, out int number)) svg.Append($"<use href=\"#r{number}{id}\"/>");
            else if (uses[time.Content] > 1)
            {
                known[time.Content] = known.Count;
                svg.Append($"<g id=\"r{known.Count - 1}{id}\">").Append(time.Content).Append("</g>");
            }
            else svg.Append(time.Content);
            svg.Append("</g>\n");
        }

        return svg.Append("</g>\n</g>\n</svg>\n").ToString();
    }

    private static void AddRow(List<RowTime> times, List<(int Step, ScreenBuffer Picture)> frames, int row, int steps, UiTheme theme)
    {
        for (int from = 0; from < frames.Count;)
        {
            int to = from + 1;
            while (to < frames.Count && IsSame(frames[from].Picture, frames[to].Picture, row)) to++;
            if (Content(frames[from].Picture, row, theme) is { Length: > 0 } content)
                times.Add(new RowTime(row, content, frames[from].Step, to < frames.Count ? frames[to].Step : steps));
            from = to;
        }
    }

    private static bool IsSame(ScreenBuffer one, ScreenBuffer other, int row) => RowOf(one, row).SequenceEqual(RowOf(other, row));

    private static ReadOnlySpan<Cell> RowOf(ScreenBuffer picture, int row) => row < picture.Height ? picture.Cells.AsSpan(row * picture.Width, picture.Width) : [];

    private static string Content(ScreenBuffer picture, int row, UiTheme theme)
    {
        if (row >= picture.Height) return string.Empty;
        var shapes = new SvgShapes();
        var words = new StringBuilder();
        SvgRow(picture, row, theme, shapes, words);
        var content = new StringBuilder();
        shapes.AppendTo(content);
        return content.Append(words).ToString().TrimEnd('\n');
    }

    /// <summary>
    /// All rows play the same long loop and begin at another place of it. A rule says how long a row is seen, so there are only a few
    /// rules. A program that knows no movement shows the last picture.
    /// </summary>
    private static string Rules(List<RowTime> times, int steps, string id)
    {
        var rules = new StringBuilder();
        rules.Append(CultureInfo.InvariantCulture, $".f{id}{{animation:0s step-end infinite;animation-duration:{steps * FilmStep:0.##}s}}\n");
        foreach (int length in times.Where(time => time.From > 0 || time.To < steps).Select(time => time.To - time.From).Distinct().Order())
        {
            string name = $"l{length}{id}";
            rules.Append(CultureInfo.InvariantCulture, $".{name}{{animation-name:{name}}}@keyframes {name}{{0%{{visibility:visible}}{100.0 * length / steps:0.####}%{{visibility:hidden}}}}\n");
        }

        return rules.Append($"@media (prefers-reduced-motion:reduce){{.f{id}{{animation:none}}}}\n").ToString();
    }

    /// <summary>A short name that is the same for the same film on every computer.</summary>
    private static string Id(List<RowTime> times)
    {
        uint hash = 2166136261;
        foreach (RowTime time in times)
        {
            foreach (char c in time.Content) hash = (hash ^ c) * 16777619;
        }

        return $"-{hash & 0xFFFF:x4}";
    }
}
