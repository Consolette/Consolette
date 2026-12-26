using Consolette.Rendering;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// A recording of something that moves. The code runs on a <see cref="MemoryScreen"/>, a terminal in memory whose clock
/// moves only when the code calls <c>wait</c>. So the pictures are the real ones, the same on every computer, and
/// they are ready at once.
/// </summary>
internal sealed partial class Movie(Func<int, List<UiComponent>> record)
{
    /// <summary>The website holds every picture once for every theme, so a long recording is shown in fewer pictures.</summary>
    private const int MostPictures = 14;

    private readonly Dictionary<(int Width, UiTheme Theme, string Language), List<UiComponent>> _films = [];
    private readonly Lock _lock = new();

    /// <summary>An example whose picture is a recording. <paramref name="still"/> is the picture that is shown first, from 0 to 1.</summary>
    /// <remarks>With <paramref name="moves"/> false it is only this picture, for something that prints and is done.</remarks>
    public static Example Example(string component, string name, string description, string code, Action<Action<double>> play,
        double still = 0.6, int rows = 14, double every = 0.2, bool moves = true)
    {
        var movie = new Movie(width => Play(play, width, rows, every));
        return new Example
        {
            Component = component,
            Name = name,
            Description = description,
            Code = code,
            Build = _ => new Picture(movie, still, sameHeight: false),
            Steps = !moves ? null : _ => [.. Chosen(movie.Film(64).Count).Select(i => new Picture(movie, i, sameHeight: true))],
        };
    }

    private static IEnumerable<int> Chosen(int count)
    {
        int shown = Math.Min(count, MostPictures);
        return Enumerable.Range(0, shown).Select(i => shown < 2 ? 0 : (int)Math.Round((double)i * (count - 1) / (shown - 1)));
    }

    private List<UiComponent> Film(int width)
    {
        lock (_lock)
        {
            var key = (width, ThemeManager.Current, UI.Language);
            if (_films.TryGetValue(key, out List<UiComponent>? film)) return film;
            return _films[key] = record(width);
        }
    }

    private static List<UiComponent> Play(Action<Action<double>> play, int width, int rows, double every)
    {
        var screen = new MemoryScreen(width, rows);
        var pictures = new List<UiComponent>();
        screen.Run(() => play(seconds =>
        {
            for (double left = seconds; left > 0.001; left -= every)
            {
                screen.Wait(Math.Min(every, left));
                pictures.Add(screen.Picture());
            }
        }));
        pictures.Add(screen.Picture()); // what stays
        pictures.Add(screen.Picture());
        return pictures;
    }

    private sealed class Picture : UiComponent
    {
        private readonly Movie _movie;
        private readonly Func<List<UiComponent>, UiComponent> _choose;
        private readonly bool _sameHeight;

        public Picture(Movie movie, int number, bool sameHeight) => (_movie, _choose, _sameHeight) = (movie, f => f[number], sameHeight);

        public Picture(Movie movie, double part, bool sameHeight) =>
            (_movie, _choose, _sameHeight) = (movie, f => f[(int)Math.Round(part * (f.Count - 1))], sameHeight);

        public override (int Width, int Height) Measure(int availableWidth)
        {
            List<UiComponent> film = _movie.Film(availableWidth);
            (int width, int height) = _choose(film).Measure(availableWidth);
            // The page below a movie must not jump.
            return (width, _sameHeight ? film.Max(p => p.Measure(availableWidth).Height) : height);
        }

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            if (width < 1 || height < 1) return 0;
            _choose(_movie.Film(width)).RenderComponent(buffer, x, y, width, height);
            return Math.Min(height, Measure(width).Height);
        }
    }
}
