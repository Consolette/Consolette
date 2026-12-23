namespace Consolette.Showcase.Catalog;

/// <summary>
/// The film at the top of README.md: --pictures draws it too. The work in it takes real time, so two films are never the same
/// byte for byte; a test compares the last picture.
/// </summary>
public static class ReadmeFilm
{
    public const string Name = "demo";

    private static readonly (string Name, double Size, double Seconds)[] Services = [("api", 48.2, 1.6), ("web", 96.4, 2.3), ("worker", 21.7, 1.1), ("mail", 8.3, 0.7)];

    /// <summary>Plays the program. The work in it can be quicker than in the film, for a test.</summary>
    public static Film Take(double seconds = 1)
    {
        using IDisposable scope = ThemeManager.Use(UiThemes.Aurora);
        return UI.Film(
            () => Release(seconds),
            keys => keys.Wait(0.6).Type("prod").Wait(0.5).Enter().Wait(0.4).Space().Down().Space().Down().Space().Wait(0.4).Enter().Wait(0.6).Type("y"),
            width: 80, height: 21);
    }

    private static void Release(double seconds)
    {
        UI.Line().Gradient("shop 2.4").Muted("  a release in the terminal").Print();
        string place = UI.Select("Where should it go?", ["Test", "Staging", "Production"]);
        IReadOnlyList<string> chosen = UI.SelectMany("Which services?", Services.Select(service => service.Name));
        if (!UI.Confirm($"Send {chosen.Count} services to {place}?")) return;

        UI.Progress(progress =>
        {
            var work = Services.Where(service => chosen.Contains(service.Name)).Select(service => (service.Seconds, Task: progress.Add(service.Name, 40))).ToList();
            Parallel.ForEach(work, item =>
            {
                for (int i = 0; i < 40; i++)
                {
                    Thread.Sleep(TimeSpan.FromSeconds(item.Seconds * seconds / 40));
                    item.Task.Advance();
                }
            });
        });

        new Columns(
            new BarChart().Add("api", 41).Add("web", 78).Add("worker", 12).Style(BarChartStyles.Gradient).Title("Load after the release"),
            new StatCard("Answers", "23 ms").Change(-18).Trend(31, 30, 33, 29, 27, 24, 23)).Gap(4).Print();
        UI.Ok($"{place} runs shop 2.4");
        Thread.Sleep(TimeSpan.FromSeconds(2.5 * seconds)); // time to read it, before the film starts again
    }
}
