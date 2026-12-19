using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>How often values come.</summary>
public static class HistogramExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Histogram", "Raw numbers", "Give it the values. It chooses good steps and counts by itself.",
            () => Histogram.From(requests, r => r.Time).Title("Answer times").Unit(" ms")),
        Example.Of("Histogram", "The middle and a limit", "MarkMiddle shows the value that half of the others are below. Mark draws a line of your own.",
            () => Histogram.From(requests, r => r.Time).Unit(" ms").MarkMiddle().Mark(150, "limit")),
        Example.Of("Histogram", "Your own steps", "Step sets how wide one bar is, Steps how many there are.",
            () => new Histogram(1.2, 1.9, 2.1, 2.4, 2.6, 2.7, 3.1, 3.3, 3.3, 4.2, 5.8).Step(0.5).Unit(" kg").Height(5)),
        Example.Of("Histogram", "One line", "For a table or a small place.",
            () => Histogram.From(requests, r => r.Time).Style(HistogramStyles.Strip)),
        Example.Of("Histogram", "In words too", "Summary says how many values there are, the smallest, the middle and the largest.",
            () => Histogram.From(day, d => d.Cpu).Unit(" %").Summary().Height(5).Width(60)),
        .. Presets.Examples<HistogramStyle>("Histogram", typeof(HistogramStyles),
            style => Histogram.From(requests, r => r.Time).Unit(" ms").Height(6).Style(style)),
    ];
}
