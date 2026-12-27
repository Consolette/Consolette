using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Lists that do more: branches that open, new items, keys of the program, items from a server, an order.</summary>
public static class ListExamples
{
    public static IReadOnlyList<Example> Select { get; } =
    [
        Asked.Of("Select", "Name and text below", "A roomy look for a few important choices. The bar shows the current item.", "Server server",
            () => new Select<Server>("Move to which server?")
                .Items(servers.Take(3), s => s.Name)
                .Describe(s => $"{s.Region}, {s.Cpu}% busy")
                .Style(SelectStyles.Cards),
            x => x.Press(ConsoleKey.DownArrow)),
        Example.Of("Select", "Start on an item", "An enum needs no list, and the words come from the names of its values.",
            () => new Select<DayOfWeek>("Backup on").Default(DayOfWeek.Friday),
            code: "DayOfWeek day = UI.Select(\"Backup on\", DayOfWeek.Friday);"),
        Asked.Of("Select", "Groups that open", "→ opens, ← closes, and typing finds the items in closed groups too.", "Server server",
            () => new Select<Server>("Server").Items(servers, s => s.Name).GroupBy(s => s.Region).Folded(),
            x => x.Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow)),
        Asked.Of("Select", "Your own keys", "The list stays open. Your code can ask, print and change the list.", "string branch",
            () => new Select<string>("Branch")
                .Items("main", "fix/login", "old/menu")
                .On("Ctrl+D", "delete", (list, name) =>
                {
                    if (UI.Confirm($"Delete {name}?")) list.Remove(name);
                }),
            x => x.Press(ConsoleKey.DownArrow)),
        Asked.Of("Select", "Show the choice at once", "OnMove runs with every step, for example to try a theme. Without items nobody is asked, and the text says why.", "UiTheme theme",
            () => new Select<UiTheme>("Theme")
                .Items(UiThemes.All.Take(4), t => t.Name)
                .OnMove(t => UI.Theme = t)
                .WhenEmpty("There are no themes yet.")),
    ];

    public static IReadOnlyList<Example> MultiSelect { get; } =
    [
        Asked.Of("MultiSelect", "Take a new word", "The last row makes a new item from the typed text.", "IReadOnlyList<string> tags",
            () => new MultiSelect<string>("Tags").Items("red", "green").Preselect("red").OrNew(text => text.ToLowerInvariant()),
            x => x.Type("Blue")),
        Asked.Of("MultiSelect", "Always chosen", "An item that is chosen and closed stays chosen, and it counts.", "IReadOnlyList<string> parts",
            () => new MultiSelect<string>("Install")
                .Items("Core", "Docs", "Samples")
                .Preselect("Core")
                .Disable(part => part == "Core" ? "always" : null)),
    ];

    public static IReadOnlyList<Example> SearchBox { get; } =
    [
        Asked.Of("SearchBox", "Items from a server", "The user goes on typing while the items load. An older request is stopped, and an error is shown in the list.", "string user",
            () => new SearchBox<string>("User").Source(async (text, stop) =>
            {
                await Task.CompletedTask.WaitAsync(stop); // here: await http.GetFromJsonAsync<string[]>($"users?q={text}", stop)
                return new[] { "ann", "anton", "brenda" }.Where(name => name.StartsWith(text));
            }),
            x => x.Type("an")),
    ];

    public static IReadOnlyList<Example> Arrange { get; } =
    [
        Example.Of("Arrange", "One line of code", "Space takes an item, the arrows move it, Space puts it down, Enter is the end.",
            () => Asked.Both(new Arrange<string>("Most important first").Items("Speed", "Looks", "Size").Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar).Press(ConsoleKey.UpArrow),
                new Arrange<string>("Most important first").Items("Speed", "Looks", "Size").Press(ConsoleKey.DownArrow, ConsoleModifiers.Control).Press(ConsoleKey.Enter)),
            code: "IReadOnlyList<string> goals = UI.Arrange(\"Most important first\", [\"Speed\", \"Looks\", \"Size\"]);"),
        Asked.Of("Arrange", "Your own objects", "Ctrl or Alt with an arrow moves the current item at once.", "IReadOnlyList<Server> order",
            () => new Arrange<Server>("Start in this order")
                .Items(servers.Take(4), s => s.Name)
                .Describe(s => s.Region),
            x => x.Press(ConsoleKey.DownArrow, ConsoleModifiers.Control)),
        Asked.Of("Arrange", "Find it by typing", "Letters filter like in every list, and Tab takes the item. A digit is the new place.", "IReadOnlyList<string> order",
            () => new Arrange<string>("Meals of the week").Items("Soup", "Pasta", "Fish", "Risotto", "Stew"),
            x => x.Type("ris")),
        Asked.Of("Arrange", "Items that stay", "An item with a reason cannot be taken.", "IReadOnlyList<string> steps",
            () => new Arrange<string>("Steps").Items("Build", "Test", "Sign", "Publish").Disable(step => step == "Build" ? "always first" : null)),
        Asked.Of("Arrange", "Another look", "The looks of the lists fit here too.", "IReadOnlyList<string> order",
            () => new Arrange<string>("Order").Items("Build", "Test", "Publish").Style(SelectStyles.Boxed),
            x => x.Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar)),
    ];
}
