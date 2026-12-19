using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Tags and filters.</summary>
public static class ChipsExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Chips", "Tags", "Short words beside each other. What does not fit goes into the next row.",
            () => new Chips("console", "colors", "charts", "tables", "input", "themes", "pictures", "progress")),
        Example.Of("Chips", "Filters that are on", "Selected fills the chosen ones, all others become quiet.",
            () => new Chips("Travel", "Food", "Music", "Films", "Books").Selected("Food", "Books")),
        Example.Of("Chips", "From your objects", "The text and the color come from each item.",
            () => Chips.From(servers, s => s.Name, s => s.Online ? Tone.Success : Tone.Error)),
        Example.Of("Chips", "Only some rows", "MaxRows keeps a long list short and says how many there are more.",
            () => Chips.From(sales.Select(s => s.Customer).Distinct(), name => name).MaxRows(1).Width(50).Style(ChipsStyles.Quiet)),
        Example.Of("Chips", "In a frame", "Chips are a component like all others, so they can stand in a pane, a table or a column.",
            () => new Chips("C#", "Rust", "Go", "Python").Style(ChipsStyles.Framed).InPane("Languages")),
        .. Presets.Examples<ChipsStyle>("Chips", typeof(ChipsStyles),
            style => new Chips("Travel", "Food", "Music", "Films", "Books").Selected("Music").Style(style)),
    ];
}
