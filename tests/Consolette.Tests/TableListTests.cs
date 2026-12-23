using System.Data;
using Xunit;

namespace Consolette.Tests;

/// <summary>Tables of any list: simple values, tuples, dictionaries, rows of a database.</summary>
public class TableListTests
{
    private sealed class Broken
    {
        public int Id => 1;

        public int Size => throw new InvalidOperationException("no size yet");
    }

    [Fact]
    public void Simple_values_are_one_column()
    {
        Shown.Is("""
            Value
            ─────
            one
            two
            """, Table.From(["one", "two"]));
        Assert.Contains("2027-01-02", Table.From([new DateOnly(2027, 1, 2)]).ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_parts_of_a_tuple_are_columns_without_names() =>
        Shown.Is("""
            a   1
            b  12
            """, Table.From([("a", 1), ("b", 12)]));

    [Fact]
    public void The_keys_of_dictionaries_are_the_columns() =>
        Shown.Is("""
            Name  Age  City
            ────────────────
            Ann    31  –
            Bo      –  Leeds
            """, Table.From([new Dictionary<string, object?> { ["Name"] = "Ann", ["Age"] = 31 }, new Dictionary<string, object?> { ["Name"] = "Bo", ["City"] = "Leeds" }]));

    [Fact]
    public void A_property_that_throws_says_so_in_its_cell() =>
        Shown.Is("""
            Id  Size
            ─────────────────
             1  ✗ no size yet
            """, Table.From([new Broken()]));

    [Fact]
    public void Values_without_a_header_are_not_lost()
    {
        Shown.Is("""
            A
            ───────
            1  more
            """, new Table("A").Row(1, "more"));
        Shown.Is("1  more", new Table().Row(1, "more"));
    }

    [Fact]
    public void Rows_of_a_database()
    {
        using var data = new DataTable();
        data.Columns.Add("Name");
        data.Columns.Add("Age", typeof(int));
        data.Rows.Add("Ann", 31);
        data.Rows.Add("Bo", DBNull.Value);
        const string all = """
            Name  Age
            ─────────
            Ann    31
            Bo      –
            """;
        Shown.Is(all, Table.From(data));
        Shown.Is(all, Table.From(data.Rows.Cast<DataRow>()));
        using IDataReader reader = data.CreateDataReader();
        Shown.Is(all, Table.From(reader));
        Assert.Equal(3, Table.From(data.Select("Age > 30")).Measure(80).Height);
    }

    [Fact]
    public void Ids_have_no_total() =>
        Shown.Is("""
               Id  Order id  Sum
            ────────────────────
                1         5    3
                2         6    4
            ────────────────────
            Total              7
            """, Table.From([new { Id = 1, OrderId = 5, Sum = 3 }, new { Id = 2, OrderId = 6, Sum = 4 }]).Totals());

    [Fact]
    public void A_line_before_the_footer_is_drawn_once() =>
        Shown.Is("""
            A
            ─
            1
            ─
            1
            """, new Table("A").Row(1).Line().Footer(1));

    [Fact]
    public void A_title_can_be_wider_than_the_table() =>
        Shown.Is("""
            A title that is wider
            ╭───╮
            │ A │
            ├───┤
            │ 1 │
            ╰───╯
            """, new Table("A").Row(1).Title("A title that is wider").Style(TableStyles.Rounded));

    [Fact]
    public void A_title_stands_where_you_want() =>
        Assert.Contains("── Total ──", new Table("Name", "Value of it").Row("first", "second").Title("Total").TitleAt(TextAlignment.Center)
            .Style(TableStyles.Rounded).ToText(), StringComparison.Ordinal);

    [Fact]
    public void A_table_in_markdown_keeps_its_cells() =>
        Shown.Is("""
            | A     |
            | ----- |
            | a\|b  |
            | x   y |
            """, new Table("A").Row("a|b").Row("x\ty").Style(TableStyles.Markdown));

    [Fact]
    public void A_long_cell_stays_in_one_row_in_a_pipe()
    {
        string text = string.Join(' ', Enumerable.Repeat("word", 30));
        Assert.Contains(text + "  1", UI.Capture(() => new Table("A", "B").Row(text, 1).Print(), width: 200), StringComparison.Ordinal);
    }

    [Fact]
    public void Errors_say_what_is_wrong()
    {
        Assert.StartsWith("The table has 1 row", Assert.Throws<ArgumentOutOfRangeException>(() => new Table("A").Row(1).Set(5, 0, 1)).Message, StringComparison.Ordinal);
        Assert.StartsWith("This is not JSON: line 1, column 2.", Assert.Throws<FormatException>(() => Table.FromJson("{nope")).Message, StringComparison.Ordinal);
        Assert.StartsWith("A month is a number from 1 to 12.", Assert.Throws<ArgumentOutOfRangeException>(() => new Calendar(2027, 13)).Message, StringComparison.Ordinal);
        Assert.StartsWith("A spinner needs at least one picture.", Assert.Throws<ArgumentException>(() => new SpinnerStyle { Frames = [] }).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void One_line_for_a_table_with_a_look()
    {
        Assert.StartsWith("╭", UI.Capture(() => UI.Table(new[] { 1, 2 }, TableStyles.Rounded)), StringComparison.Ordinal);
        Assert.StartsWith("| ", UI.Capture(() => UI.Table(["A"], [[1]], TableStyles.Markdown)), StringComparison.Ordinal);
        Assert.StartsWith("Twice", UI.Capture(() => UI.Table(Table.From([1, 2]).Column("Twice", x => x * 2))), StringComparison.Ordinal);
    }
}
