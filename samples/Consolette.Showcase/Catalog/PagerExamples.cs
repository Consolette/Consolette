using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Long content to scroll in. The pictures show the first rows, a real pager fills the window.</summary>
public static class PagerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Pager", "A long text", "Arrows and Space scroll, q closes it. What fits into the window is simply printed, and so is everything in a pipe or a file.",
            () => new Pager(serverLog).Title("server.log"),
            code: "UI.Pager(\"server.log\", File.ReadAllText(\"server.log\"));"),
        Shown("Search", "The key / looks for a text, n goes to the next match. Your program can start with a search.",
            () => new Pager(serverLog)
                .Title("server.log")
                .Search("error")),
        Shown("Start at the end", "The newest lines of a log are the last ones.",
            () => new Pager(serverLog)
                .Style(PagerStyles.Lines)
                .Title("server.log")
                .StartAtEnd()),
        Shown("A text that grows", "It stays at the end. When the user goes up it stands still and counts the new lines, and End follows again. Every thread can add lines.",
            () => new Pager()
                .Title("server.log")
                .Follow()
                .Add("10:41:07 INFO  GET /products/137 took 21 ms")
                .Add("10:41:08 WARN  GET /products/174 took 812 ms")),
        Example.Of("Pager", "Lines that come later", "The lines of an IAsyncEnumerable, for example of a server or a program. Closing the window stops the source.",
            () => Built(3),
            code: """
                await UI.Pager("build", Steps());

                static async IAsyncEnumerable<string> Steps()
                {
                    for (int i = 1; i <= 3; i++)
                    {
                        await Task.Delay(500);
                        yield return $"step {i}";
                    }
                }
                """) with
        {
            Steps = _ => Step.Work(500, Built(0), Built(1), Built(2), Built(3)),
        },
        Example.Of("Pager", "A long table", "Any component can be shown. The header of a table stays, and the arrows left and right show the columns that do not fit.",
            () => new Pager(Table.From(sales)).Title("Sales"),
            code: "UI.Pager(\"Sales\", Table.From(sales));"),
        Shown("A text to read", "Lines that are too long are hard to read, so the text stands on a page in the middle. The key o shows the headings, ] and [ go to the next and the last one.",
            () => new Pager(new Markdown(readme)).Style(PagerStyles.Page)),
        Shown("Long lines", "Without wrapping every line is one row. The key w changes it.",
            () => new Pager(serverLog)
                .Wrap(false)
                .StartAt(8)
                .Style(PagerStyles.Numbered)),
        .. Presets.Examples<PagerStyle>("Pager", typeof(PagerStyles), style => new Pager(serverLog).Title("server.log").Style(style)).Select(Show),
    ];

    /// <summary>The window after so many lines have come.</summary>
    private static Pager Built(int lines) => Enumerable.Range(1, lines).Aggregate(new Pager().Title("build").Follow(), (pager, i) => pager.Add($"step {i}"));

    private static Example Shown(string name, string description, Func<UiComponent> build,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(build))] string code = "") =>
        Show(Example.Of("Pager", name, description, build, code));

    /// <summary>A user shows it on the whole window and does not print the picture.</summary>
    private static Example Show(Example example) => example with { Code = example.Code.Replace(".Print();", ".Show();", StringComparison.Ordinal) };
}
