using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Tables that the user moves in. The pictures show the first rows, a real grid fills the window.</summary>
public static class DataGridExamples
{
    /// <summary>A film with orders that come one after the other. In the program below it a timer brings them.</summary>
    private static Example Live()
    {
        DataGrid<Sale> orders = null!;
        return Movie.Played("DataGrid", "Rows that come live", "Add puts rows at the end, also from other threads. With Follow the table stays there. Who goes up reads in peace: the last line counts the new rows, and End follows again.",
            """
            var orders = new DataGrid<Sale>("Orders", [])
                .Column("No.", s => s.Number)
                .Column("Customer", s => s.Customer)
                .Column("Product", s => s.Product)
                .Follow();

            int next = 0;
            using var shop = new Timer(_ => orders.Add(sales[next++]), null, dueTime: 0, period: 500);

            orders.Browse();
            """,
            () => (orders = new DataGrid<Sale>("Orders", sales[..6]).Column("No.", s => s.Number).Column("Customer", s => s.Customer).Column("Product", s => s.Product).Follow()).Browse(),
            (keys, look) => Come(Come(Come(keys.Look(look), 6, 7, look).Press(ConsoleKey.UpArrow).Look(look), 7, 8, look), 8, 11, look).Press(ConsoleKey.End).Look(look).Type("q"), still: 4, rows: 12);

        UiKeys Come(UiKeys keys, int from, int to, Action<Recording> look) => keys.Look(_ => orders.Add(sales[from..to])).Wait(0.1).Look(look);
    }

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("DataGrid", "Look at a list", "Every public property is a column. In a pipe or a file it prints a normal table.",
            () => new DataGrid<Sale>("Sales", sales).ViewOnly(),
            code: "UI.Browse(\"Sales\", sales);"),
        Example.Of("DataGrid", "Take a row", "Typing filters at once, and Enter returns the object of the row. The arrows also show the columns that do not fit; the first column always stays.",
            () => new DataGrid<Server>("Which server?", servers).Press(ConsoleKey.DownArrow),
            code: "Server server = UI.Pick(\"Which server?\", servers);"),
        Example.Of("DataGrid", "Choose several rows", "Space chooses a row, Ctrl+A all visible ones, Enter is done. While you type a filter, Tab chooses.",
            () => new MultiDataGrid<Server>("Restart", servers).Press(ConsoleKey.Spacebar).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar),
            code: """
                foreach (Server server in UI.PickMany("Restart", servers))
                    UI.Ok($"{server.Name} starts again");
                """),
        Asked.Of("DataGrid", "Your own columns", "The same columns, formats, colors and looks as in a Table.", "Sale sale",
            () => new DataGrid<Sale>("Open a sale", sales)
                .Column("No.", s => s.Number)
                .Column("Customer", s => s.Customer)
                .Column("Total", s => s.Total, c => c.Format("#,0.00 €").ToneWhen(s => s.Total > 500, Tone.Success))
                .Column("Paid", s => s.Paid)
                .RowTone(s => !s.Paid, Tone.Warning)
                .Style(TableStyles.Rounded)),
        Asked.Of("DataGrid", "Sort", "Ctrl+S sorts by the column of the cursor: first up, then down, then not at all. ↑ goes to the header, where Enter sorts too. Your program can start with an order.", "Server server",
            () => new DataGrid<Server>("Server", servers).SortByDescending("Cpu").Style(TableStyles.Zebra)),
        Asked.Of("DataGrid", "Your own keys", "The grid stays open. Your code can ask, print and change the rows, and the order and the filter stay.", "Server server",
            () => new DataGrid<Server>("Server", servers)
                .SearchBy(s => s.Name)
                .WhenEmpty("No servers yet.")
                .On("Ctrl+R", "restart", (grid, server) => UI.Ok($"{server.Name} starts again"))
                .On("Delete", "delete", (grid, server) => grid.Remove(server)),
            x => x.Type("api")),
        Movie.Played("DataGrid", "Mark and copy rows", "Shift and the arrows mark rows, or the mouse, and Ctrl+A marks all of them. Ctrl+C copies them, and in a spreadsheet every cell has its column.",
            """
            UI.FullScreen(new DataGrid<Server>("Servers", servers), keys => keys.Mouse());
            """,
            () => UI.FullScreen(new DataGrid<Server>("Servers", servers), keys => keys.Mouse()),
            (keys, look) => keys.Look(look).Press(ConsoleKey.DownArrow, with: ConsoleModifiers.Shift).Look(look).Press(ConsoleKey.DownArrow, with: ConsoleModifiers.Shift).Look(look)
                .Press(ConsoleKey.C, with: ConsoleModifiers.Control).Look(look).Drag(3, 6, 3, 8).Look(look).Press(ConsoleKey.C, with: ConsoleModifiers.Control).Look(look).Type("q"), still: 2),
        Live(),
        Example.Of("DataGrid", "Filter while you look", "Typing filters here too. Every word must be in the row, in any column. Accents and capital letters do not matter. q closes the table as long as nothing is typed.",
            () => new DataGrid<Sale>("Sales", sales).Column("Customer", s => s.Customer).Column("City", s => s.City).Column("Product", s => s.Product)
                .ViewOnly().Press(ConsoleKey.DownArrow).Type("kov lamp"),
            code: """
                new DataGrid<Sale>("Sales", sales)
                    .Column("Customer", s => s.Customer)
                    .Column("City", s => s.City)
                    .Column("Product", s => s.Product)
                    .Browse(); // the user types kov lamp
                """),
        Example.Of("DataGrid", "Details of the row", "They stand beside the table, or below it when the window is narrow. Any component can be shown.",
            () => new DataGrid<Server>("Servers", servers)
                .Column("Name", s => s.Name)
                .Column("Region", s => s.Region)
                .Details(s => new Stack(
                    new Gauge().Add("CPU", s.Cpu),
                    s.Online ? UI.Line().Success("● running") : UI.Line().Error("○ stopped")).Gap(1))
                .ViewOnly(),
            code: """
                new DataGrid<Server>("Servers", servers)
                    .Column("Name", s => s.Name)
                    .Column("Region", s => s.Region)
                    .Details(s => new Stack(
                        new Gauge().Add("CPU", s.Cpu),
                        s.Online ? UI.Line().Success("● running") : UI.Line().Error("○ stopped")).Gap(1))
                    .Browse();
                """),
        Example.Of("DataGrid", "A file with data", "Every finished table can be shown on the whole window.",
            () => new DataGrid<string[]>("Cities", [["London", "767131"], ["Leeds", "160577"], ["Durham", "107964"], ["Bolton", "96313"]])
                .Column("City", row => row[0]).Column("People", row => int.Parse(row[1]), c => c.Format("N0")).ViewOnly(),
            code: """
                Table cities = Table.FromCsv(File.ReadAllText("cities.csv")).Title("Cities");
                UI.Browse(cities);
                """),
        Asked.Of("DataGrid", "Marks of another look", "A look of a list gives the pointer and the check marks.", "IReadOnlyList<Server> chosen",
            () => new MultiDataGrid<Server>("Back up", servers)
                .Preselect(s => s.Online)
                .Style(SelectStyles.Radio)
                .Style(TableStyles.Compact)),
        Asked.Of("DataGrid", "Ascii", "For terminals that know only simple characters.", "IReadOnlyList<Server> chosen",
            () => new MultiDataGrid<Server>("Back up", servers)
                .Preselect(s => s.Region == "London")
                .Style(TableStyles.Ascii)),
    ];
}
