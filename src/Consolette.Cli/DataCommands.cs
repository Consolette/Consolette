using System.Globalization;
using System.Text.Json;

namespace Consolette.Cli;

/// <summary>The commands that show rows, numbers and paths.</summary>
internal static class DataCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("table", "Shows JSON, CSV or the output of a command as a table", c => c
            .Arguments<string>("rows", "Rows like \"api,41\"; the first one has the names")
            .Group("Data", Source.TableOptions)
            .Option<string?>("title|t", "A title", null)
            .Option<TableStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TableStyle>(typeof(TableStyles))).Called("name")
            .Flag("numbered", "A number before every row")
            .Flag("total", "Sums below the columns with numbers")
            .Flag("expand", "As wide as the window")
            .Do(Table)
            .Example("curl -s https://api.github.com/users/dotnet/repos | cui table -c name,language,stargazers_count:Stars --sort -stargazers_count -n 5", "Any JSON")
            .Example("df -h | cui table --style Rounded", "The output of another command")
            .Example("cui table --file hosts.csv --group region", "The rows of every region together")
            .Example("cui table Name,Load api,41 worker,12", "Directly"));

        cui.AddCommand("list", "Shows names and values below each other", c => c
            .Arguments<string>("pairs", "Pairs like Host=api-1")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A title", null)
            .Option<KeyValueListStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<KeyValueListStyle>(typeof(KeyValueListStyles))).Called("name")
            .Do(List)
            .Example("cui list Host=api-1 Region=London Load=41%", "Facts about a server"));

        cui.AddCommand("tree", "Shows paths or JSON as a tree", c => c
            .Arguments<string>("paths", "Paths like src/app/main.cs")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("title|t", "A title", null)
            .Option<TreeStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TreeStyle>(typeof(TreeStyles))).Called("name")
            .Flag("browse", "Move through it, open and close the branches")
            .Do(ShowTree)
            .Example("git ls-files | cui tree --title \"My project\"", "The files of a project")
            .Example("cui tree --file package.json", "JSON")
            .Example("git ls-files | cui tree --browse", "On the whole window, q closes it"));

        cui.AddCommand("chart", "Compares numbers with bars", c => c
            .Arguments<string>("pairs", "Pairs like api=41")
            .Group("Data", Source.Options)
            .Option<string?>("title|t", "A title", null)
            .Option<string?>("style|s", "How it looks", null).OneOf(() => ChartLooks).Called("name")
            .Flag("standing", "Standing bars")
            .Flag("share", "Parts of a whole, in percent")
            .Do(Chart)
            .Example("cui chart api=41 worker=12 db=77", "From words")
            .Example("du -sk * | sort -rn | head -8 | cui chart --title \"Size in KB\"", "The largest folders"));

        cui.AddCommand("spark", "Shows a very small chart in one line", c => c
            .Arguments<string>("numbers", "The numbers, from left to right")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("label|l", "A text before it", null)
            .Flag("numbers", "Also show the lowest, highest and last number")
            .Option<SparklineStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SparklineStyle>(typeof(SparklineStyles))).Called("name")
            .Do(Spark)
            .Example("cui spark 3 7 4 9 12 8 --label Requests --numbers", "Numbers"));

        cui.AddCommand("card", "Shows one important number", c => c
            .Argument<string>("name", "What it is")
            .Argument<string>("value", "The number or text")
            .Option<double?>("change", "How it changed, in percent", null)
            .Option<string?>("trend", "Numbers for a small line", null).Called("1,2,3")
            .Option<string?>("note", "A small text below", null)
            .Option<StatCardStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<StatCardStyle>(typeof(StatCardStyles))).Called("name")
            .Do(Card)
            .Example("cui card Visitors 12400 --change 8.2 --trend 3,5,4,8,9", "With a change"));
    }

    /// <summary>The looks of lying and of standing bars.</summary>
    public static IEnumerable<string> ChartLooks => Lying.Keys.Union(Standing.Keys);

    private static Dictionary<string, BarChartStyle?> Lying => new(Styles.Of<BarChartStyle>(typeof(BarChartStyles)), StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, ColumnChartStyle?> Standing => new(Styles.Of<ColumnChartStyle>(typeof(ColumnChartStyles)), StringComparer.OrdinalIgnoreCase);

    private static void Table(string[] words, Source source, string? title, TableStyle? style, bool numbered, bool total, bool expand)
    {
        // The heading can be a column that is not shown, so it comes along behind the chosen ones.
        if (source is { Group: not null, Columns: not null }) source = source with { Columns = $"{source.Columns},{source.Group}" };
        Data data = source.Rows(words, source.Header ? null : rows => rows.WithoutHeader());
        if (data.Headers.Count == 0)
        {
            SayNoData();
            return;
        }

        string?[]? headings = null;
        if (source.Group is not null)
        {
            int at = source.Columns is null ? data.Column(source.Group) : data.Headers.Count - 1;
            headings = [.. data.Rows.Select(row => row[at])];
            data = data.Without(at);
        }

        Table table = TableOf(data, headings: headings).ShowHeader(source.Header).Numbered(numbered).Expand(expand);
        if (total)
        {
            table.Footer([.. Enumerable.Range(0, data.Headers.Count).Select(object? (c) =>
                data.IsNumeric(c) ? data.Sum(c) : c == 0 ? "Total" : "")]);
        }

        if (title is not null) table.Title(title);
        if (style is not null) table.Style(style);
        Program.Print(table);
    }

    /// <summary>The rows with their names. Numbers stand on the right.</summary>
    /// <param name="data">The rows.</param>
    /// <param name="shorten">Long texts end with "…" and do not wrap.</param>
    /// <param name="headings">For every row what it stands under. Rows with the same heading come together.</param>
    public static Table TableOf(Data data, bool shorten = false, string?[]? headings = null)
    {
        var table = new Table([.. data.Headers]);
        for (int c = 0; c < data.Headers.Count; c++)
        {
            if (data.StandsRight(c)) table.Column(data.Headers[c], column => column.Right());
            else if (shorten) table.Column(data.Headers[c], column => column.Shorten());
        }

        IEnumerable<object?[]> rows = data.Rows.Select(row => row.Select(object? (cell) => cell).ToArray());
        if (headings is null) return table.Rows(rows);
        foreach (IGrouping<string, object?[]> part in headings.Zip(rows).GroupBy(one => string.IsNullOrWhiteSpace(one.First) ? "Other" : one.First, one => one.Second))
            table.Section(part.Key).Rows(part);
        return table;
    }

    /// <summary>A server without entries is no mistake, so a script goes on.</summary>
    public static void SayNoData() => Program.Print(UI.Line().Muted("(no data)"));

    private static void List(string[] words, Source source, string? title, KeyValueListStyle? style)
    {
        Data data = source.DataOf(words, all => Pairs(all.Select(word => Fact(word) ?? Cut(word, word.IndexOf(':')) ?? throw NoPair(word))),
            rows => rows.Format == "lines" ? Pairs(rows.Rows.Select(row => Fact(row[0]!) ?? [row[0], ""])) : rows);
        var list = new KeyValueList();
        // One row with many columns, or many rows with a name and a value.
        if (data.Rows.Count == 1 && data.Headers.Count > 2) foreach (var (i, name) in data.Headers.Index()) list.Add(name, data.Rows[0][i]);
        else foreach (string?[] row in data.Rows) list.Add(row[0] ?? "", string.Join("  ", row.Skip(1)));
        if (title is not null) list.Title(title);
        if (style is not null) list.Style(style);
        Program.Print(list);
    }

    // "Host=api-1" or "Host: api-1". The value of a fact can have more of these signs: "URL=https://example.com/?q=1".
    private static string?[]? Fact(string text)
    {
        int equals = text.IndexOf('='), colon = text.IndexOf(": ", StringComparison.Ordinal);
        return Cut(text, equals < 0 || (colon >= 0 && colon < equals) ? colon : equals);
    }

    // "api=41", also "api:41". The value is a number, so the name can have more of these signs: "a=b=41".
    private static string?[]? Load(string text) => Cut(text, text.LastIndexOf('=') is >= 0 and int at ? at : text.LastIndexOf(':'));

    private static string?[]? Cut(string text, int at) => at < 0 ? null : [text[..at].Trim(), text[(at + 1)..].Trim()];

    private static Data Pairs(IEnumerable<string?[]> pairs) => Data.Of(["Name", "Value"], pairs);

    private static UiAppException NoPair(string word) => new($"\"{word}\" needs a name and a value: name=value", 2);

    private static void Chart(string[] words, Source source, string? title, string? style, bool standing, bool share)
    {
        List<(string Name, double Value)> values = Values(words, source);
        if (share) Show(ShareChart.From(values, v => v.Name, v => v.Value));
        else if (standing || (style is not null && !Lying.ContainsKey(style))) // some looks exist only for standing bars
        {
            ColumnChart chart = ColumnChart.From(values, v => v.Name, v => v.Value);
            if (style is not null) chart.Style(Standing.GetValueOrDefault(style) ?? throw new UiAppException($"Standing bars have no style \"{style}\".", 2));
            Show(chart);
        }
        else Show(BarChart.From(values, v => v.Name, v => v.Value).If(style, (chart, name) => chart.Style(Lying[name]!)));

        void Show<TChart>(TChart chart)
            where TChart : UiBlock<TChart> => Program.Print(title is null ? chart : chart.Title(title));
    }

    // The columns of lines that begin with the number.
    private static readonly string[] CountedLines = ["Value", "Name"];

    /// <summary>Names and numbers: the first column with numbers and the first one with texts.</summary>
    private static List<(string Name, double Value)> Values(string[] words, Source source)
    {
        // In data without names of columns, for example the output of "du", the first line is data too.
        Data data = source.DataOf(words, PairsWithNumbers, rows => rows.Headers.Count == 1 ? OfLines(rows) : rows.WithFirstLine());
        if (data.IsEmpty) return [];
        int[] numeric = [.. Enumerable.Range(0, data.Headers.Count).Where(data.IsNumeric)];
        if (numeric.Length == 0) throw new UiAppException("There is no column with numbers.", 2) { More = $"Columns: {string.Join(", ", data.Headers)}" };
        int name = Enumerable.Range(0, data.Headers.Count).Except(numeric).DefaultIfEmpty(-1).First();
        int value = numeric[0];
        if (name < 0 && numeric.Length > 1)
        {
            // Two columns with numbers: the first one names the bars, "2025,41". Only "du" and "uniq -c" write the number before the name.
            bool numberFirst = source.Columns is null && (data is { HasNames: false, Format: "tsv" } || data.Headers.SequenceEqual(CountedLines));
            (name, value) = numberFirst ? (numeric[1], numeric[0]) : (numeric[0], numeric[1]);
        }

        return [.. data.Rows.Select((row, i) => (name < 0 ? $"{i + 1}" : row[name] ?? "", Data.ToNumber(row[value])))];
    }

    // In "2025=41" the number stands behind, also when the name looks like one.
    private static Data PairsWithNumbers(string[] words)
    {
        Data pairs = Pairs(words.Select(word => Load(word) ?? throw NoPair(word)));
        return pairs.IsNumeric(1) ? pairs : throw new UiAppException($"\"{pairs.Rows.Select(row => row[1]!).FirstOrDefault(value => value.Length > 0 && !Data.IsNumber(value))}\" is not a number.", 2);
    }

    /// <summary>Lines like "api 41", "41 api" (uniq -c) or only numbers. The columns stay in the order of the first line, so "--sort -1" means what one sees.</summary>
    private static Data OfLines(Data lines)
    {
        var pairs = lines.Rows.Index().Where(row => !string.IsNullOrWhiteSpace(row.Item[0])).Select(row => OfLine(row.Item[0]!.Trim(), row.Index + 1)).ToList();
        bool numberFirst = pairs.Count > 0 && pairs[0].NumberFirst;
        return Data.Of(numberFirst ? CountedLines : ["Name", "Value"], pairs.Select(pair =>
        {
            string number = pair.Value.ToString("R", CultureInfo.InvariantCulture);
            return numberFirst ? new string?[] { number, pair.Name } : [pair.Name, number];
        }));
    }

    // "api 41", "api=41", "41 api", or only a number.
    private static (string Name, double Value, bool NumberFirst) OfLine(string line, int number)
    {
        char[] marks = [' ', '\t', '='];
        string[] parts = line.Split(marks, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return ($"{number}", Need(line), false);
        // Before "=" stands always the name, also when it is a number.
        bool pair = line[parts[0].Length..].TrimStart().StartsWith('=');
        if (!pair && Data.TryNumber(parts[0], out double first)) return (parts[1], first, true);
        int at = line.LastIndexOfAny(marks);
        return (line[..at].TrimEnd(marks), Need(line[(at + 1)..]), false);
    }

    internal static double Need(string text) =>
        Data.TryNumber(text.Trim().TrimEnd('%'), out double number) ? number : throw new UiAppException($"\"{text}\" is not a number.", 2);

    internal static double[] Numbers(string text) => [.. text.Split([' ', ',', ';', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(Need)];

    private static void Spark(string[] words, string? file, string? label, bool numbers, SparklineStyle? style)
    {
        Sparkline line = new Sparkline(Numbers(Source.TextOf(words, file, "numbers"))).ShowNumbers(numbers);
        if (label is not null) line.Label(label);
        if (style is not null) line.Style(style);
        Program.Print(line);
    }

    private static void Card(string name, string value, double? change, string? trend, string? note, StatCardStyle? style)
    {
        StatCard card = Data.TryNumber(value, out double number) ? new StatCard(name, number) : new StatCard(name, value);
        if (change is not null) card.Change(change.Value);
        if (trend is not null) card.Trend(Numbers(trend));
        if (note is not null) card.Note(note);
        if (style is not null) card.Style(style);
        Program.Print(card);
    }

    private static void ShowTree(string[] words, string? file, string? title, TreeStyle? style, bool browse)
    {
        string text = words.Length > 0 ? string.Join('\n', words) : Source.TextOf(words, file, "paths");
        Tree tree = text.TrimStart() is ['{' or '[', ..]
            ? JsonTree(text)
            : Tree.FromPaths(text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (title is not null) tree.Title(title);
        if (style is not null) tree.Style(style);
        if (browse && UI.Output.IsInteractive) UI.Browse(tree);
        else Program.Print(tree);
    }

    private static Tree JsonTree(string text)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException e)
        {
            throw new UiAppException($"This is not correct JSON (line {(e.LineNumber ?? 0) + 1}).", 2);
        }

        using (document)
        {
            var tree = new Tree();
            Fill(name => tree.Add(name), document.RootElement);
            return tree;
        }

        static void Fill(Func<string, TreeNode> add, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Object) foreach (JsonProperty property in value.EnumerateObject()) One(property.Name, property.Value);
            else if (value.ValueKind == JsonValueKind.Array) foreach (var (i, item) in value.EnumerateArray().Index()) One($"[{i}]", item);
            else add(value.ToString());

            void One(string name, JsonElement item)
            {
                if (item.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)) add($"{name}: {(item.ValueKind == JsonValueKind.Null ? "–" : item.ToString())}");
                else
                {
                    TreeNode node = add(name);
                    Fill(child => node.Add(child), item);
                }
            }
        }
    }
}
