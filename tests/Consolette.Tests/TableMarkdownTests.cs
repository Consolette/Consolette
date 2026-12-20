namespace Consolette.Tests;

/// <summary>A table in Markdown must stay a table in the document, whatever stands in it.</summary>
public class TableMarkdownTests
{
    private static readonly string Long = string.Join(' ', Enumerable.Repeat("word", 30));

    [Fact]
    public void Headers_keep_their_lines_and_breaks() =>
        Shown.Is("""
            | a\|b | c<br>d |
            | ---: | -----: |
            |    1 |      2 |
            """, new Table("a|b", "c\nd").Row(1, 2).Style(TableStyles.Markdown));

    [Fact]
    public void A_long_cell_stays_in_its_row()
    {
        string expected = $"| A   | {"B",-149} |\n| --- | {new string('-', 149)} |\n| x   | {Long} |";
        Assert.Equal(expected, new Table("A", "B").Row("x", Long).Style(TableStyles.Markdown).ToText(80));
        Assert.Equal(expected, UI.Capture(() => new Table("A", "B").Row("x", Long).Style(TableStyles.Markdown).Print(), width: 60).TrimEnd());
        Assert.Equal(expected, new Table("A", "B").Row("x", Long).Column("B", c => c.MaxWidth(20)).Style(TableStyles.Markdown).ToText(80));
        Assert.Equal(expected, Table.From([("x", Long)]).Column("A", x => x.Item1).Column("B", x => x.Item2).Style(TableStyles.Markdown).ToText(80));
    }

    [Fact]
    public void Inside_of_others_it_does_not_leave_its_place()
    {
        foreach (string row in new Pane(new Table("A", "B").Row("x", Long).Style(TableStyles.Markdown)).ToText(40).Split('\n')) Assert.Equal(40, row.Length);
        foreach (string row in new Pane(Table.From([Long]).Style(TableStyles.Markdown)).ToText(40).Split('\n')) Assert.Equal(40, row.Length);
        Assert.Equal(40, new Table("A", "B").Row("x", Long).Style(TableStyles.Markdown).Measure(40).Width);
    }

    [Fact]
    public void Components_with_several_rows_stay_in_one_cell() =>
        Shown.Is("""
            | A   | B          |
            | --- | ---------- |
            | 1   | one<br>two |
            | 2   | x\|y       |
            """, new Table("A", "B").Row("1", new Stack("one", "two")).Row("2", new Stack("x|y")).Style(TableStyles.Markdown));

    [Fact]
    public void Lines_and_empty_rows_would_end_the_table() =>
        Shown.Is("""
            | A   |
            | --- |
            | x   |
            | y   |
            """, new Table("A").Row("x").Line().Row("y").Style(TableStyles.Markdown with { RowLines = true, Spacious = true }));

    [Fact]
    public void The_name_of_a_section_is_one_row() =>
        Shown.Is("""
            | A                   | B   |
            | ------------------- | --- |
            | All\|of us and them |     |
            | x                   | y   |
            | Others              |     |
            """, new Table("A", "B").Section("All|of us and them").Row("x", "y").Section("Others").Style(TableStyles.Markdown));

    [Fact]
    public void A_wide_cell_does_not_move_the_cells_behind_it() =>
        Shown.Is("""
            | A    | B   | C   |
            | ---- | --- | --- |
            | wide |     | z   |
            | x    | y   | z   |
            """, new Table("A", "B", "C").Row(new TableCell("wide").Span(2), "z").Row("x", "y", "z").Style(TableStyles.Markdown));

    [Fact]
    public void Without_a_header_the_names_are_empty() =>
        Shown.Is("""
            |     |     |
            | --- | --- |
            | x   | y   |
            """, new Table("A", "B").Row("x", "y").ShowHeader(false).Style(TableStyles.Markdown));

    [Fact]
    public void A_note_is_no_row_of_the_table() =>
        Shown.Is("""
            | A   |
            | --- |
            | x   |

             and 1 more row
             Source: ps
            """, new Table("A").Row("x").Row("y").MaxRows(1).Caption("Source: ps").Style(TableStyles.Markdown));

    [Fact]
    public void Another_look_before_does_not_matter()
    {
        Table table = new Table("A").Row("|||||");
        table.ToText();
        Assert.Equal("| A          |\n| ---------- |\n| \\|\\|\\|\\|\\| |", table.Style(TableStyles.Markdown).ToText());
    }
}
