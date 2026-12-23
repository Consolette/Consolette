using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>A number keeps its value: in a sentence, in a column and in a chart.</summary>
public class DecimalPlacesTests
{
    [Fact]
    public void Prices_add_up_to_their_total() => Shown.Is("""
        Item   Price
        ────────────
        Tea     2.25
        Milk    2.25
        Cake   12.99
        ────────────
        Total  17.49
        """,
        Table.From(new[] { new { Item = "Tea", Price = 2.25 }, new { Item = "Milk", Price = 2.25 }, new { Item = "Cake", Price = 12.99 } }).Totals());

    [Theory]
    [InlineData(12.99, "12.99")]
    [InlineData(0.125, "0.125")]
    [InlineData(1.459, "1.459")]
    [InlineData(99999.95, "99999.95")]
    [InlineData(1234567.89, "1234567.89")]
    [InlineData(1234567.25, "1234567.25")]
    [InlineData(41.5, "41.5")]
    [InlineData(41.0, "41.0")]
    [InlineData(0.1 + 0.2, "0.3")]
    [InlineData(100 / 3.0, "33.33")]
    [InlineData(0.1234567, "0.12")]
    [InlineData(0.00012345, "0.00012")]
    [InlineData(1e100, "1e100")]
    public void A_cell_has_as_many_decimals_as_it_needs(double value, string expected) => Shown.Is(expected, new Table().Row(value));

    [Fact]
    public void A_float_has_no_more_decimals_than_it_was_written_with()
    {
        Shown.Is(" 0.1\n12.7", new Table().Row(0.1f).Row(12.7f));
        Assert.Equal(new BarChart().Add("a", 0.1).Add("b", 0.2).ToText(30), new BarChart().Add("a", 0.1f).Add("b", 0.2f).ToText(30));
    }

    [Fact]
    public void An_exact_number_keeps_its_third_decimal()
    {
        Shown.Is("1.459\n2.000", new Table().Row(1.459m).Row(2.0m));
        Shown.Is("12.50", new Table().Row(12.5000m));
        Shown.Is("33.33", new Table().Row(100m / 3));
        Assert.Equal("1.459", UI.Text(1.459m));
        Assert.Equal("1.459", UI.Text(1.459));
    }

    [Fact]
    public void The_same_number_is_the_same_everywhere()
    {
        foreach (double value in (double[])[12.99, 0.125, 1.459, 2.25, 7.5, 1e100])
        {
            string text = UI.Text(value);
            Shown.Is(text, new Table().Row(value));
            Assert.EndsWith(" " + text, new BarChart().Add("a", value).ToText(60).TrimEnd(), StringComparison.Ordinal);
            Shown.Is("a ··· " + text, new KeyValueList().Add("a", value));
        }
    }

    [Fact]
    public void Money_that_is_almost_nothing_has_no_minus()
    {
        Assert.Equal("0.00 €", UI.Text(-0.001m, "money €"));
        Assert.Equal("$0.00", UI.Text(-0.004, "money $"));
        Assert.Equal("-0.01 €", UI.Text(-0.005m, "money €"));
    }

    [Fact]
    public void Many_rows_find_their_decimals_fast()
    {
        var rows = Enumerable.Range(0, 100_000).Select(i => new { Id = i, Price = i / 100.0, Part = i / 7.0 }).ToArray();
        string? text = null;
        Speed.AssertFast(3000, () => text = Table.From(rows).MaxRows(3).Totals().ToText(80));
        Assert.Contains("0.02", text, StringComparison.Ordinal);
        Assert.Contains(rows.Sum(row => row.Price).ToString("0.00", CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
    }

    [Fact]
    public void One_price_among_many_whole_numbers_keeps_its_cents()
    {
        double[] prices = [.. Enumerable.Range(0, 100_000).Select(i => i == 7 ? 12.99 : i % 50)];
        string text = string.Empty;
        Speed.AssertFast(500, () => text = new DataGrid<double>(prices).Column("Price", p => p).ToText(40));
        Assert.Contains("12.99", text, StringComparison.Ordinal);
        Assert.Contains("6.00", text, StringComparison.Ordinal);
    }
}
