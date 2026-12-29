using Consolette.Rendering;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// A recording of something that moves. The code runs on a <see cref="MemoryScreen"/>, a terminal in memory whose clock
/// moves only when the code calls <c>wait</c>. So the pictures are the real ones, the same on every computer, and
/// they are ready at once. Every picture keeps the time that it had on that clock.
/// </summary>
internal sealed partial class Movie(Func<int, List<Step>> record)
{
    /// <summary>The window of the recording that decides which pictures the film has.</summary>
    private const int UsualWidth = 64;

    /// <summary>A place in the recording where the picture changes, and the time until the next one.</summary>
    private readonly record struct Scene(int Number, int Milliseconds, bool AfterKey);

    private readonly Dictionary<(string Language, bool Plain), List<Scene>> _scenes = [];
    private readonly Dictionary<(int Width, UiTheme Theme, string Language, bool Plain), (List<UiComponent> Pictures, int Height)> _films = [];
    private readonly Lock _lock = new();

    /// <summary>An example whose picture is a recording. <paramref name="still"/> is the moment that is shown first, from 0 to 1.</summary>
    /// <remarks>With <paramref name="moves"/> false it is only this picture, for something that prints and is done.</remarks>
    public static Example Example(string component, string name, string description, string code, Action<Action<double>> play,
        double still = 0.6, int rows = 14, double every = 0.1, bool moves = true)
    {
        var movie = new Movie(width => Play(play, width, rows, every));
        return new Example
        {
            Component = component,
            Name = name,
            Description = description,
            Code = code,
            Build = _ => new Picture(movie, () => movie.SceneAt(still), sameHeight: false),
            Steps = moves ? movie.Steps : null,
        };
    }

    /// <summary>One round of a component that moves by itself in a live picture. A short message goes by itself, so it is shown as one.</summary>
    internal static Func<UiTheme, IReadOnlyList<Step>> Round(Func<UiTheme, UiComponent> build, int pictures, int milliseconds) => new Movie(width =>
    {
        var steps = new List<Step>();
        var screen = new MemoryScreen(width, 40);
        screen.Run(() => UI.Live(live =>
        {
            UiComponent shown = build(UI.Theme);
            if (shown is Toast toast) toast.At(Spot.TopLeft).Show();
            else live.Show(shown);
            screen.Wait(0.001); // draws how it begins
            for (int i = 0; i < pictures; i++)
            {
                steps.Add(new Step(screen.Picture(), milliseconds));
                screen.Wait(milliseconds / 1000.0);
            }
        }));
        return steps;
    }).Steps;

    private IReadOnlyList<Step> Steps(UiTheme theme) =>
        [.. Scenes().Select((scene, i) => new Step(new Picture(this, () => i, sameHeight: true), scene.Milliseconds, scene.AfterKey))];

    /// <summary>
    /// Pictures that look like the one before are one picture that stays longer. One recording decides it for all themes and widths, so
    /// the film has the same pictures everywhere.
    /// </summary>
    private List<Scene> Scenes()
    {
        lock (_lock)
        {
            if (_scenes.TryGetValue((UI.Language, UI.Plain), out List<Scene>? scenes)) return scenes;
            scenes = [];
            using IDisposable theme = ThemeManager.Use(UiThemes.Aurora);
            string before = string.Empty;
            foreach ((int i, Step step) in record(UsualWidth).Index())
            {
                string now = step.Picture.ToHtml(UsualWidth);
                if (i > 0 && now == before && !step.AfterKey) scenes[^1] = scenes[^1] with { Milliseconds = scenes[^1].Milliseconds + step.Milliseconds };
                else scenes.Add(new Scene(i, step.Milliseconds, step.AfterKey));
                before = now;
            }

            return _scenes[(UI.Language, UI.Plain)] = scenes;
        }
    }

    /// <summary>The scene at a part of the work. The rest at the end does not count.</summary>
    private int SceneAt(double part)
    {
        List<Scene> scenes = Scenes();
        double left = part * (scenes.Sum(scene => scene.Milliseconds) - Step.EndMs);
        for (int i = 0; i < scenes.Count - 1; i++)
        {
            left -= scenes[i].Milliseconds;
            if (left < 0) return i;
        }

        return scenes.Count - 1;
    }

    private (List<UiComponent> Pictures, int Height) Film(int width)
    {
        lock (_lock)
        {
            var key = (width, ThemeManager.Current, UI.Language, UI.Plain);
            if (_films.TryGetValue(key, out var film)) return film;
            List<Scene> scenes = Scenes();
            List<Step> all = record(width);
            List<UiComponent> pictures = [.. scenes.Select(scene => all[Math.Min(scene.Number, all.Count - 1)].Picture)];
            return _films[key] = (pictures, pictures.Max(picture => picture.Measure(width).Height));
        }
    }

    private static List<Step> Play(Action<Action<double>> play, int width, int rows, double every)
    {
        var screen = new MemoryScreen(width, rows);
        var steps = new List<Step>();
        screen.Run(() => play(seconds =>
        {
            for (double left = seconds; left > 0.001; left -= every)
            {
                double part = Math.Min(every, left);
                screen.Wait(part);
                steps.Add(new Step(screen.Picture(), (int)Math.Round(part * 1000)));
            }
        }));
        steps.Add(new Step(screen.Picture(), Step.EndMs)); // what stays
        return steps;
    }

    private sealed class Picture(Movie movie, Func<int> number, bool sameHeight) : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth)
        {
            (List<UiComponent> pictures, int highest) = movie.Film(availableWidth);
            (int width, int height) = pictures[number()].Measure(availableWidth);
            return (width, sameHeight ? highest : height); // the page below a film must not jump
        }

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            if (width < 1 || height < 1) return 0;
            movie.Film(width).Pictures[number()].RenderComponent(buffer, x, y, width, height);
            return Math.Min(height, Measure(width).Height);
        }
    }
}
