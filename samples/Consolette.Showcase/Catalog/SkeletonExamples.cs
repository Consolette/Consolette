namespace Consolette.Showcase.Catalog;

/// <summary>Pictures of what comes.</summary>
public static class SkeletonExamples
{
    /// <summary>In a live picture the light goes over the bars once in 1.6 seconds.</summary>
    private static Example Live(Example example) => example.Moves(16, 100);

    public static IReadOnlyList<Example> All { get; } =
    [
        Live(Example.Of("Skeleton", "A text that loads", "Bars where the words will be.",
            () => new Skeleton(3))),
        Movie.Example("Skeleton", "While it loads", "In a live picture a light goes over the bars. Then show what came in the same place.",
            """
            UI.Live(live =>
            {
                live.Show(new Skeleton(4).InPane("Report"));
                Thread.Sleep(1600); // your work
                live.Show(UI.Markup("<b>12</> orders today").InPane("Report"));
            });
            """,
            wait => UI.Live(live =>
            {
                live.Show(new Skeleton(4).InPane("Report"));
                wait(1.6);
                live.Show(UI.Markup("<b>12</> orders today").InPane("Report"));
                wait(0.4);
            }), still: 0.4),
        Live(Example.Of("Skeleton", "The shape of a component", "Of takes any component, for example a table with made up rows. Lines and frames stay.",
            () => Skeleton.Of(new Table("Server", "Region").Row("api-1", "London").Row("worker-12", "Durham")))),
        Live(Example.Of("Skeleton", "In a pane", "The frame is there at once, so nothing jumps when the content comes.",
            () => new Skeleton(2).InPane("Orders"))),
        Live(Example.Of("Skeleton", "Beside something that is ready", "The other parts of a screen can already be used.",
            () => new Columns("The left side is ready.", new Skeleton(3)))),
        .. Presets.Examples<SkeletonStyle>("Skeleton", typeof(SkeletonStyles),
            style => new Skeleton(3).Style(style)).Select(Live),
    ];
}
