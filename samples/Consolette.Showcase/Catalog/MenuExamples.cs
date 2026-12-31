using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>What can be done with one thing, at the pointer or at the cursor.</summary>
public static class MenuExamples
{
    private static void Servers() => UI.FullScreen(
        new DataGrid<Server>("Servers", servers.Take(4))
            .Column("Name", s => s.Name)
            .Column("Region", s => s.Region)
            .OnMenu((menu, grid, server) => menu
                .Add("Open", () => UI.Toast($"{server.Name} is open"))
                .Add("Restart", async () => await Task.Delay(800))
                .Line()
                .Add("Remove", "Del", () => grid.Remove(server), Tone.Error)),
        keys => keys.Mouse());

    private static void Orders()
    {
        string last = "Click it with the right button";
        UI.FullScreen(
            () => new Stack(
                new Pane("1,420 orders").Title("Today").OnMenu(menu => menu
                    .Add("Load again", () => last = "Loaded")
                    .Add("Export", () => last = "Saved as orders.csv")),
                UI.Line().Accent(last)),
            keys => keys.Mouse());
    }

    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Played("Menu", "For every row", "The right button opens it at the pointer, Shift+F10 at the cursor. It is filled anew for every row.",
            """
            UI.FullScreen(
                new DataGrid<Server>("Servers", servers)
                    .Column("Name", s => s.Name)
                    .Column("Region", s => s.Region)
                    .OnMenu((menu, grid, server) => menu
                        .Add("Open", () => UI.Toast($"{server.Name} is open"))
                        .Add("Restart", async () => await Task.Delay(800))
                        .Line()
                        .Add("Remove", "Del", () => grid.Remove(server), Tone.Error)),
                keys => keys.Mouse());
            """,
            Servers,
            (keys, look) => keys.Look(look).RightClick(4, 4).Look(look).Down().Look(look).Down(2).Look(look).Enter().Look(look).Type("q"), still: 2),
        Movie.Played("Menu", "For everything", "Every component takes one. When things lie in each other, the menu of the inner one opens.",
            """
            string last = "Click it with the right button";
            UI.FullScreen(
                () => new Stack(
                    new Pane("1,420 orders").Title("Today").OnMenu(menu => menu
                        .Add("Load again", () => last = "Loaded")
                        .Add("Export", () => last = "Saved as orders.csv")),
                    UI.Line().Accent(last)),
                keys => keys.Mouse());
            """,
            Orders,
            (keys, look) => keys.Look(look).RightClick(8, 1).Look(look).Down().Look(look).Enter().Look(look).Type("q"), still: 1),
        Example.Of("Menu", "Keys, a line and a color", "A key runs its entry while the menu is open. A letter goes to the next entry that begins with it.",
            () => new Menu("notes.md")
                .Add("Open", () => { })
                .Add("Rename", "F2", () => { })
                .Add("Copy the path", "Ctrl+C", () => { })
                .Line()
                .Add("Delete", "Del", () => { }, Tone.Error)),
        Example.Of("Menu", "Not now", "An entry that cannot be chosen says why.",
            () => new Menu()
                .Add("Undo", () => { })
                .Add("Save", () => { })
                .Add("Close", () => { })
                .Disable(entry => entry.Text == "Undo" ? "nothing was changed" : null)),
        Movie.Played("Menu", "Ask it yourself", "Outside of a window it is a list like all others.",
            """
            new Menu("What now?")
                .Add("Build", () => UI.Ok("Built"))
                .Add("Test", () => UI.Ok("Tested"))
                .Add("Publish", () => UI.Ok("Published"))
                .Run();
            """,
            () => new Menu("What now?").Add("Build", () => UI.Ok("Built")).Add("Test", () => UI.Ok("Tested")).Add("Publish", () => UI.Ok("Published")).Run(),
            (keys, look) => keys.Look(look).Down().Look(look).Enter()),
        .. Presets.Examples<MenuStyle>("Menu", typeof(MenuStyles),
            style => new Menu()
                .Add("Open", () => { })
                .Add("Rename", "F2", () => { })
                .Line()
                .Add("Delete", "Del", () => { }, Tone.Error)
                .Style(style)),
    ];
}
