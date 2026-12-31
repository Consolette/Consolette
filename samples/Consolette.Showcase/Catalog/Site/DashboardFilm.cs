using System.Collections.Concurrent;
using System.Text;
using Consolette.Playground.Dashboards;
using Consolette.Rendering;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// A dashboard for one width of the window: a picture for every second, and after the last one it begins again without a jump. All
/// pictures have most of their rows from the one before, so a film knows every different row once.
/// </summary>
internal sealed class DashboardFilm
{
    /// <summary>A run of characters and the number of its look.</summary>
    public readonly record struct Piece(string Text, int Look);

    /// <summary>The colors of a run in every theme, empty for the usual one, and its lines and weight. A theme without colors has bold words in code.</summary>
    public sealed record Look(string[] Front, string[] Back, string[] Effects);

    /// <summary>The windows of a dashboard on the site: a wide one, a usual one and a phone. All have the same height, so nothing jumps between them.</summary>
    public static readonly int[] Widths = [124, 80, 44];

    public const int Height = 34;

    public const int Pictures = LiveDashboard.Period, Milliseconds = 1000;

    private static readonly ConcurrentDictionary<(string, int), Lazy<DashboardFilm>> Taken = new();

    private DashboardFilm()
    {
    }

    /// <summary>The usual color of the text in every theme.</summary>
    public IReadOnlyList<string> Fronts { get; private set; } = [];

    public List<Look> Looks { get; } = [];

    /// <summary>Every different row, in the order in which they come.</summary>
    public List<IReadOnlyList<Piece>> Rows { get; } = [];

    /// <summary>For every picture the numbers of its rows.</summary>
    public List<int[]> Frames { get; } = [];

    /// <summary>The film of a dashboard for this width. A program takes every film once.</summary>
    public static DashboardFilm Of(DashboardInfo info, int columns) =>
        Taken.GetOrAdd((info.Name, columns), _ => new Lazy<DashboardFilm>(() => Take(info, columns))).Value;

    /// <summary>Takes all films, some at the same time.</summary>
    public static void TakeAll() => Parallel.ForEach(from info in LiveDashboard.All from columns in Widths select (info, columns),
        new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6) }, film => Of(film.info, film.columns));

    internal static Drawing Draw(LiveDashboard live, int theme, int columns)
    {
        UiTheme colors = ThemeNames.All[theme].Theme;
        using IDisposable scope = ThemeManager.Use(colors);
        var buffer = ScreenBuffer.Create(columns, Height);
        live.DrawWithKeys(columns, Height).RenderComponent(buffer, 0, 0, columns, Height);
        return Drawing.Read(theme, ScreenText.Html(buffer, colors), isExact: true);
    }

    /// <summary>
    /// All themes would be more than a thousand drawings for one film. So every picture is drawn in two themes, and in all of them only when
    /// it has colors that are new: a look is known by its colors in the two. When that is not enough to tell two looks apart, the film is
    /// taken again with all.
    /// </summary>
    private static DashboardFilm Take(DashboardInfo info, int columns)
    {
        int[] all = [.. Enumerable.Range(0, ThemeNames.All.Count)];
        return Take(info, columns, [.. all.Where(theme => ThemeNames.All[theme].Name is "Aurora" or "Contrast")]) ?? Take(info, columns, all)!;
    }

    /// <param name="few">The numbers of the few themes.</param>
    private static DashboardFilm? Take(DashboardInfo info, int columns, int[] few)
    {
        var film = new DashboardFilm();
        var looks = new Dictionary<string, int>();
        var rows = new Dictionary<string, int>();
        int[] places = [.. Enumerable.Range(0, few.Length)];
        LiveDashboard live = info.Start();
        for (int picture = 0; picture < Pictures; picture++)
        {
            Drawing[] some = [.. few.Select(theme => Draw(live, theme, columns))];
            List<(string Text, string Key)> parts = [.. Drawing.Parts(some).Select(part => (part[0].Text, KeyOf(part, some, places)))];
            if (parts.Any(part => !looks.ContainsKey(part.Key)))
            {
                Drawing[] all = [.. ThemeNames.All.Select((_, theme) => Draw(live, theme, columns))];
                if (all.FirstOrDefault(drawing => drawing.Letters != all[0].Letters) is { } odd)
                    throw new InvalidOperationException($"The theme {ThemeNames.All[odd.Theme].Name} draws \"{info.Name}\" with other characters. A film has only one row for all themes.");
                film.Fronts = [.. all.Select(drawing => drawing.Front)];
                foreach (Run[] part in Drawing.Parts(all))
                {
                    string key = KeyOf(part, all, few);
                    string[] fronts = [.. part.Select((run, i) => run.Front == all[i].Front ? "" : run.Front)], backs = [.. part.Select(run => run.Back)], effects = [.. part.Select(run => run.Effects)];
                    if (looks.TryAdd(key, film.Looks.Count)) film.Looks.Add(new Look(fronts, backs, effects));
                    else if (film.Looks[looks[key]] is var known && !(AreNear(known.Front, fronts) && AreNear(known.Back, backs) && known.Effects.SequenceEqual(effects))) return null;
                }
            }

            film.Frames.Add([.. RowsOf(parts.Select(part => new Piece(part.Text, looks[part.Key]))).Select(row =>
            {
                string text = string.Concat(row.Select(piece => $"{piece.Look}\u0001{piece.Text}\u0002"));
                if (rows.TryAdd(text, film.Rows.Count)) film.Rows.Add(row);
                return rows[text];
            })]);
            info.Next(live, picture);
        }

        return film;
    }

    /// <summary>The look of a part in the few themes. The usual color of a theme is empty.</summary>
    private static string KeyOf(Run[] part, Drawing[] drawings, int[] places)
    {
        var key = new StringBuilder();
        foreach (int i in places) key.Append(part[i].Effects).Append(part[i].Front == drawings[i].Front ? "" : part[i].Front).Append('/').Append(part[i].Back).Append('|');
        return key.ToString();
    }

    /// <summary>Two steps of a gradient that lie beside each other can have the same color in some themes. Nobody sees a difference of one.</summary>
    internal static bool AreNear(string[] some, string[] others) => some.Zip(others).All(pair => pair.First == pair.Second
        || pair is { First: ['#', ..], Second: ['#', ..] } && UiColor.Parse(pair.First) is var a && UiColor.Parse(pair.Second) is var b
        && Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2);

    private static IEnumerable<List<Piece>> RowsOf(IEnumerable<Piece> pieces)
    {
        var row = new List<Piece>();
        foreach (Piece piece in pieces)
        {
            string[] lines = piece.Text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    yield return row;
                    row = [];
                }

                if (lines[i].Length > 0) row.Add(piece with { Text = lines[i] });
            }
        }

        yield return row;
    }
}
