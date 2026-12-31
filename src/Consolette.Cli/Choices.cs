using System.Text;

namespace Consolette.Cli;

/// <summary>One line of a list: its number, what is shown, what is printed when it is chosen, its group and the quiet text behind it.</summary>
internal sealed record Choice(int Number, string Name, string More, string Answer, string Group, string Hint);

/// <summary>What a list can choose from: words, lines, or rows with columns.</summary>
internal sealed record Choices(string? File, string From, string? Columns, string? Take, string? Group, string? Hint, bool Header, bool Unique)
{
    public static UiOptions<Choices> Options(UiCommand command) => command
        .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
        .Option("from", "What the items are: lines, or rows with columns", "lines").OneOf([.. Data.Formats])
        .Option<string?>("columns|c", "Of rows: show only these columns", null).Called("a,b")
        .Option<string?>("take", "Of rows: print this column as the answer, else the first one", null).Called("column")
        .Option<string?>("group", "Of rows: this column is the title above the items", null).Called("column")
        .Option<string?>("hint", "Of rows: show this column as a quiet text behind the item", null).Called("column")
        .Flag("header", "The first line is an item too, not the names of the columns", true)
        .Flag("unique", "Show equal items only once")
        .As((file, from, columns, take, group, hint, header, unique) => new Choices(file, from, columns, take, group, hint, header, unique));

    // Who names a column has rows, and does not need to say it.
    private bool AreRows => From != "lines" || !Header || (Columns ?? Take ?? Group ?? Hint) is not null;

    /// <summary>All items, at least one.</summary>
    public List<Choice> Of(string[] words)
    {
        List<Choice> all;
        if (Source.AreGiven(words))
        {
            all = AreRows ? Rows(Data.Parse(string.Join('\n', words), From is "lines" or "auto" ? "csv" : From)) : [.. words.Select((word, i) => Simple(i, word, word))];
        }
        else
        {
            string text = Source.Piped(File) ?? throw new UiAppException("There is nothing to choose from. Send lines through a pipe, or give words.", 2);
            all = AreRows
                ? Rows(Data.Parse(text, From == "lines" ? "auto" : From))
                : [.. Items(text).Where(l => l.Trim().Length > 0).Select((line, i) => Simple(i, Source.WithoutColors(line).Trim().Replace("\n", " ↵ ", StringComparison.Ordinal), line))];
        }

        if (Unique) all = [.. all.DistinctBy(c => c.Answer)];
        return all.Count > 0 ? all : throw Nothing();
    }

    // "git ls-files -z", "find -print0" and the old commands of a shell: every item ends with a zero, because it can have more than one line.
    private static IEnumerable<string> Items(string text) => text.Contains('\0') ? text.Split('\0').Select(Source.Lines) : Source.Lines(text).Split('\n');

    public static UiAppException Nothing() => new("There is nothing to choose from.", 1);

    private static Choice Simple(int index, string name, string answer) => new(index + 1, name, "", answer, "", "");

    private List<Choice> Rows(Data data)
    {
        if (!Header) data = data.WithoutHeader();
        if (data.Rows.Count == 0) return []; // only the names of the columns, or nothing
        int take = Take is null ? 0 : data.Column(Take), group = Group is null ? -1 : data.Column(Group), hint = Hint is null ? -1 : data.Column(Hint);
        Data shown = Columns is not null ? data.Pick(Columns) : data.Without(group, hint);
        int count = shown.Headers.Count;
        bool[] numeric = [.. Enumerable.Range(0, count).Select(shown.StandsRight)];
        int[] widths = [.. Enumerable.Range(0, count).Select(c => shown.Rows.Max(row => Width(row[c])))];
        // The columns stand below each other: the first one is the name, the others are muted.
        return [.. shown.Rows.Select((row, i) => new Choice(i + 1, count > 1 ? Pad(row, 0) : row[0] ?? "",
            string.Join("  ", Enumerable.Range(1, count - 1).Select(c => Pad(row, c))).TrimEnd(),
            data.Rows[i][take] ?? "", group < 0 ? "" : data.Rows[i][group] ?? "", hint < 0 ? "" : data.Rows[i][hint] ?? ""))];

        string Pad(string?[] row, int column)
        {
            string cell = row[column] ?? "", space = new(' ', widths[column] - Width(cell));
            return numeric[column] && column > 0 ? space + cell : cell + space;
        }
    }

    // Letters such as 語 need two places, and a tab has its own width.
    private static int Width(string? text) => text is null ? 0 : text.AsSpan().ContainsAnyExceptInRange(' ', '~') ? UI.Line(text).Measure(int.MaxValue).Width : text.Length;

    /// <summary>Puts the items into a list.</summary>
    public TList Fill<TList, TResult>(ListPrompt<TList, Choice, TResult> list, List<Choice> items) where TList : ListPrompt<TList, Choice, TResult>
    {
        list.Show(c => c.More.Length > 0 ? UI.Line(c.Name).Muted("  " + c.More) : UI.Line(c.Name));
        if (Group is not null) list.GroupBy(c => c.Group.Length > 0 ? c.Group : "Other");
        if (Hint is not null) list.Describe(c => c.Hint);
        return list.Items(items);
    }
}
