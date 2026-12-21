using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Lists with points, numbers and check marks.</summary>
public static class BulletListExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("BulletList", "Points", "One line of code for a short list.",
            () => new BulletList("Milk", "Bread", "Coffee"),
            code: """
                UI.List("Milk", "Bread", "Coffee");
                """),
        Example.Of("BulletList", "A list in a list", "Every level has a mark of its own, and long texts stay behind it.",
            () => new BulletList()
                .Add("Pack the bag", bag => bag
                    .Add("Passport and tickets")
                    .Add("Clothes", clothes => clothes.Add("Rain jacket").Add("Two pairs of shoes")))
                .Add("Water the plants")
                .Add("Give the key to the neighbours, they feed the cat until Sunday")
                .Width(50)),
        Example.Of("BulletList", "What is done", "With a yes or no every item gets a check mark. What is done becomes quiet.",
            () => new BulletList()
                .Title("Release 2.4")
                .Add("Tests are green", done: true)
                .Add("Change log", done: true)
                .Add("Ask the translators", done: false)
                .Add("Tell everybody", done: false)),
        Example.Of("BulletList", "From your objects", "The text, the mark and the color come from each item. The text can be a component too.",
            () => BulletList.From(servers, s => UI.Line(s.Name).Muted($"  {s.Region}"), done: s => s.Online)),
        Example.Of("BulletList", "Folders and files", "The third function says what stands below an item.",
            () => BulletList.From([project], f => f.Name, f => f.Children).Style(BulletListStyles.Lines)),
        Example.Of("BulletList", "Your own marks", "One mark for every level. A mark with 1, a, A, i or I counts.",
            () => new BulletList()
                .Add("Who may use it", who => who.Add("Everybody at work").Add("Their families"))
                .Add("What it costs", cost => cost.Add("Nothing until March").Add("Then 4 € for a month"))
                .Marks("§ 1", "(a)")),
        Example.Of("BulletList", "A mark from a function", "It gets the number of the item. Any component can be an item.",
            () => new BulletList("London to Leeds", "By boat to Skye", new Pane("Bring a hat").Title("The long walk"))
                .Mark(day => $"Day {day}")
                .Gap()),
        .. Presets.Examples<BulletListStyle>("BulletList", typeof(BulletListStyles), style => new BulletList()
            .Add("Plan", plan => plan.Add("Talk to users").Add("Draw the screens", done: true))
            .Add("Build", build => build.Add("Server").Add("App"))
            .Add("Test", done: false)
            .Style(style)),
    ];
}
