using System.Globalization;

namespace Consolette.Cli;

/// <summary>The commands that ask for items of a list, for an order, and for rows of a table.</summary>
internal static class ListCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("select", "Shows a list and prints what is chosen", c => c
            .Arguments<string>("items", "The items; without them the lines of the pipe")
            .Group("Items", Choices.Options)
            .Option<string?>("title|t", "A text above the list", null)
            .Flag("many|m", "Choose several with Space, one line for each")
            .Option<string?>("chosen", "Items that are chosen at the beginning", null).Called("a,b")
            .Flag("index", "Print the number of the item, beginning with 1")
            .Option<SelectStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SelectStyle>(typeof(SelectStyles))).Called("name")
            .Do(Select)
            .Example("env=$(cui select dev staging production --title \"Where to?\")", "From words")
            .Example("git branch --format='%(refname:short)' | cui select | xargs git switch", "From a pipe into a pipe")
            .Example("docker ps | cui select --columns NAMES,IMAGE --take \"CONTAINER ID\"", "Rows of another command")
            .Example("cui select --file hosts.csv --columns name --take address --group region --hint state", "Four columns: shown, printed, above and behind")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("search", "Finds a line in a long list while you type", c => c
            .Arguments<string>("items", "The items; without them the lines of the pipe")
            .Group("Items", Choices.Options)
            .Option<string?>("title|t", "A text before the search", null)
            .Option<string?>("query|q", "Text that is already typed", null).Called("text")
            .Flag("new", "Also take a text that is not in the list")
            .Flag("many|m", "Choose several with Space, one line for each")
            .Flag("index", "Print the number of the item, beginning with 1")
            .Do(Search)
            .Example("git ls-files | cui search --title Open | xargs code", "Open a file of a project")
            .Example("git branch --format='%(refname:short)' | cui search --new --title Branch", "An old branch or the name of a new one")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("order", "Lets somebody bring items into an order and prints them", c => c
            .Arguments<string>("items", "The items; without them the lines of the pipe")
            .Group("Items", Choices.Options)
            .Option<string?>("title|t", "A text above the list", null)
            .Flag("index", "Print the old numbers of the items, beginning with 1")
            .Option<SelectStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SelectStyle>(typeof(SelectStyles))).Called("name")
            .Do(Order)
            .Example("cui order Speed Looks Price --title \"Most important first\"", "Space takes an item, the arrows move it")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("pick", "Shows a table and prints the row that is chosen", c => c
            .Arguments<string>("rows", "Rows like \"api,41\"; the first one has the names")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A text above the table", null)
            .Option<string?>("take", "Print only this column, also when it is not shown", null).Called("column")
            .Flag("many|m", "Choose several with Space, one line for each")
            .Flag("json", "Print JSON, one line for each row")
            .Option<TableStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TableStyle>(typeof(TableStyles))).Called("name")
            .Do(Pick)
            .Example("ps aux | cui pick --columns PID,%CPU,COMMAND --take PID --title \"Stop which one?\" | xargs kill", "One column of the row")
            .Example("cui pick --file servers.csv --many --json", "Whole rows")
            .About("Typing filters, Ctrl+S sorts. Without --take the cells of the row have a tab between them.")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("browse", "Shows a table to move, sort and filter in", c => c
            .Arguments<string>("rows", "Rows like \"api,41\"; the first one has the names")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A text above the table", null)
            .Option<TableStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TableStyle>(typeof(TableStyles))).Called("name")
            .Do(Browse)
            .Example("cui browse --file servers.csv", "q closes it")
            .Example("curl -s https://example.com/servers.json | cui browse --title Servers", "Any JSON")
            .About("In a pipe or a file it prints a normal table."));
    }

    private static DataGrid<GridRow> GridOf(string? title, IReadOnlyList<GridRow> rows) => title is null ? new DataGrid<GridRow>(rows) : new DataGrid<GridRow>(title, rows);

    private static StyledLine? Label(string? title) => title is null ? null : UI.Line(title);

    private static void Select(string[] items, Choices choices, string? title, bool many, string? chosen, bool index, SelectStyle? style)
    {
        List<Choice> all = choices.Of(items);
        string[] before = Source.Parts(chosen);
        if (many)
        {
            Print(choices.Fill<MultiSelect<Choice>, IReadOnlyList<Choice>>(new MultiSelect<Choice>(Label(title)), all)
                .Preselect(c => before.Contains(c.Answer, StringComparer.Ordinal)).If(style, (list, look) => list.Style(look)).Answer(), index);
            return;
        }

        Select<Choice> one = choices.Fill<Select<Choice>, Choice>(new Select<Choice>(Label(title)), all).If(style, (list, look) => list.Style(look));
        if (all.Find(c => before.Contains(c.Answer, StringComparer.Ordinal)) is { } first) one.Default(first);
        Print([one.Answer()], index);
    }

    private static void Search(string[] items, Choices choices, string? title, string? query, bool isNew, bool many, bool index)
    {
        static Choice New(string text) => new(0, text, "", text, "", "");
        List<Choice> all = choices.Of(items);
        if (many)
        {
            MultiSelect<Choice> several = choices.Fill<MultiSelect<Choice>, IReadOnlyList<Choice>>(new MultiSelect<Choice>(Label(title)), all).If(query, (list, text) => list.Filter(text));
            if (isNew) several.OrNew(New);
            Print(several.Answer(), index);
            return;
        }

        SearchBox<Choice> one = choices.Fill<SearchBox<Choice>, Choice>(new SearchBox<Choice>(title ?? "Search"), all)
            .Placeholder("type to search").If(query, (list, text) => list.Filter(text));
        if (isNew) one.OrNew(New);
        Print([one.Answer()], index);
    }

    private static void Order(string[] items, Choices choices, string? title, bool index, SelectStyle? style) =>
        Print(choices.Fill<Arrange<Choice>, IReadOnlyList<Choice>>(new Arrange<Choice>(Label(title)), choices.Of(items)).If(style, (list, look) => list.Style(look)).Answer(), index);

    private static void Print(IEnumerable<Choice> chosen, bool index)
    {
        foreach (Choice choice in chosen) Program.Raw(index ? choice.Number.ToString(CultureInfo.InvariantCulture) : choice.Answer);
    }

    // ------------------------------------------------------------------ tables

    /// <summary>A row: the cells that are shown, and all that it has.</summary>
    private sealed record GridRow(string?[] Shown, string?[] All);

    private static (Data Shown, Data All, List<GridRow> Rows) Read(string[] words, Source source)
    {
        // The column that is printed can be one that is not shown.
        Data all = (source with { Columns = null }).Rows(words);
        Data shown = source.Columns is null || all.Headers.Count == 0 ? all : all.Pick(source.Columns);
        return all.Rows.Count > 0 ? (shown, all, [.. shown.Rows.Zip(all.Rows, (a, b) => new GridRow(a, b))]) : throw Choices.Nothing();
    }

    private static TGrid Fill<TGrid, TResult>(GridPrompt<TGrid, GridRow, TResult> grid, Data data, TableStyle? style) where TGrid : GridPrompt<TGrid, GridRow, TResult>
    {
        for (int c = 0; c < data.Headers.Count; c++)
        {
            int column = c;
            // "9Gi" is less than "10Mi" as a text, so numbers are sorted as numbers and shown as they came.
            if (data.IsNumeric(c)) grid.Column(data.Headers[c], row => Data.IsMissing(row.Shown[column]) ? null : Data.ToNumber(row.Shown[column]), cell => cell.Show(row => row.Shown[column]).Right());
            else grid.Column(data.Headers[c], row => row.Shown[column]);
        }

        return ((TGrid)grid).If(style, (table, look) => table.Style(look));
    }

    private static void Pick(string[] words, Source source, string? title, string? take, bool many, bool json, TableStyle? style)
    {
        var (shown, all, rows) = Read(words, source);
        int column = take is null ? -1 : all.Column(take);
        IReadOnlyList<GridRow> chosen = many
            ? Fill<MultiDataGrid<GridRow>, IReadOnlyList<GridRow>>(title is null ? new MultiDataGrid<GridRow>(rows) : new MultiDataGrid<GridRow>(title, rows), shown, style).Answer()
            : [Fill<DataGrid<GridRow>, GridRow>(GridOf(title, rows), shown, style).Answer()];
        foreach (GridRow row in chosen)
        {
            if (column >= 0) Program.Raw(row.All[column] ?? "");
            else if (json) Program.Raw(JsonText.Of(shown.Headers.Zip(row.Shown, (name, cell) => KeyValuePair.Create(name, JsonText.Guess(cell)))));
            else Program.Raw(string.Join('\t', row.Shown));
        }
    }

    private static void Browse(string[] words, Source source, string? title, TableStyle? style)
    {
        var (shown, _, rows) = Read(words, source);
        Fill<DataGrid<GridRow>, GridRow>(GridOf(title, rows), shown, style).Browse();
    }
}
