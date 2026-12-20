namespace Consolette.Tests;

/// <summary>The notes under a table, and how the free width is given to the columns.</summary>
public class TableNoteTests
{
    [Fact]
    public void A_caption_does_not_hide_that_rows_are_missing()
    {
        Shown.Is("""
            a
            ─
            1
             and 2 more rows
             Source: ps
            """, new Table("a").Row(1).Row(2).Row(3).MaxRows(1).Caption("Source: ps"));
        string items = Shown.Text(Table.From([1, 2, 3]).Column("a", x => x).MaxRows(1).Caption("Source: ps"));
        Assert.EndsWith("\n and 2 more rows\n Source: ps", items, StringComparison.Ordinal);
        string list = Shown.Text(new Table("Name", "City", "Street").Row("Ann", "London", "Fleet").Row(1, 2, 3).MaxRows(1).Caption("Source"), 14);
        Assert.EndsWith("\nand 1 more row\nSource", list, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_rows_no_row_is_missing() =>
        Assert.DoesNotContain("more", Shown.Text(Table.From([1, 2, 3]).MaxRows(1).Build().Clear().Row(1)));

    [Fact]
    public void A_column_does_not_get_wider_than_it_may()
    {
        Shown.Is("""
            ╭───────┬──────────────────────────────╮
            │ a     │ b                            │
            ├───────┼──────────────────────────────┤
            │ x     │ y                            │
            ╰───────┴──────────────────────────────╯
            """, new Table("a", "b").Row("x", "y").Column("a", c => c.MaxWidth(5)).Expand().Style(TableStyles.Rounded), 40);
        Shown.Is("""
            ╭───────┬──────────────────────────────╮
            │ a     │ b                            │
            ├───────┼──────────────────────────────┤
            │ x     │ y                            │
            ╰───────┴──────────────────────────────╯
            """, new Table("a", "b").Row("x", "y").Column("a", c => c.MaxWidth(5).Share(3)).Column("b", c => c.Share()).Style(TableStyles.Rounded), 40);
        Assert.Equal(16, Shown.Text(new Table("a", "b").Row("x", "y").Column("a", c => c.MaxWidth(5)).Column("b", c => c.MaxWidth(4)).Expand().Style(TableStyles.Rounded), 40).Split('\n')[0].Length);
    }

    [Fact]
    public void What_the_shares_cannot_take_goes_to_the_others() =>
        Assert.Equal(40, Shown.Text(new Table("a", "b").Row("x", "y").Column("a", c => c.MaxWidth(5).Share()).Expand().Style(TableStyles.Rounded), 40).Split('\n')[0].Length);

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.MaxValue)]
    public async Task A_share_that_is_no_real_number_does_no_harm(double share)
    {
        var table = new Table("a", "b", "c").Row("x", "y", "z").Column("a", c => c.Share(share)).Column("b", c => c.Share(share).MaxWidth(9)).Column("c", c => c.Share());
        string text = await Task.Run(() => Shown.Text(table, 40)).WaitAsync(TimeSpan.FromSeconds(10)); // it must end
        Assert.All(text.Split('\n'), row => Assert.True(row.Length <= 40, row));
    }

    [Fact]
    public void A_name_in_csv_can_have_a_break_and_other_marks()
    {
        Assert.Contains("two", Table.FromCsv("\"one\nline\";two\n1;2").ToText());
        Assert.DoesNotContain(";", Table.FromCsv("\"one\nline\";two\n1;2").ToText());
        Assert.DoesNotContain(";", Table.FromCsv("\"a,b,c\";two\n1;2").ToText());
    }
}
