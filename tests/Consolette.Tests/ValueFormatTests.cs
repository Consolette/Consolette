using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>How numbers, dates, sizes and times are written, everywhere at once.</summary>
public class ValueFormatTests
{
    [Theory]
    [InlineData(0.0, "0")]
    [InlineData(0.001, "0.001")]
    [InlineData(0.0042, "0.0042")]
    [InlineData(-0.5, "-0.5")]
    [InlineData(41.5, "41.5")]
    [InlineData(12480.0, "12,480")]
    [InlineData(3.14159, "3.14")]
    [InlineData(1.23e-9, "1.23e-9")]
    public void A_number_never_loses_its_value(double value, string expected) => Assert.Equal(expected, UI.Text(value));

    [Fact]
    public void An_exact_number_keeps_the_decimals_that_were_written()
    {
        Assert.Equal("12.50", UI.Text(12.50m));
        Assert.Equal("4", UI.Text(4m));
        Assert.Equal("0.0042", UI.Text(0.0042m));
    }

    [Fact]
    public void Dates_and_times_are_the_same_on_every_computer()
    {
        Assert.Equal("2027-03-31", UI.Text(new DateOnly(2027, 3, 31)));
        Assert.Equal("2027-03-31", UI.Text(new DateTime(2027, 3, 31)));
        Assert.Equal("2027-03-31 18:30", UI.Text(new DateTime(2027, 3, 31, 18, 30, 0)));
    }

    [Theory]
    [InlineData(0, "0 s")]
    [InlineData(0.034, "34 ms")]
    [InlineData(4.2, "4.2 s")]
    [InlineData(83.4567, "1 min 23 s")]
    [InlineData(7500, "2 h 5 min")]
    [InlineData(86400, "1 day")]
    [InlineData(273600, "3 days 4 h")]
    [InlineData(-83, "-1 min 23 s")]
    public void A_duration_is_written_for_reading(double seconds, string expected) => Assert.Equal(expected, UI.Text(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Formats_of_the_library_work_in_a_sentence()
    {
        Assert.Equal("1.2 MB in 1 min 23 s", UI.Markup($"{1234567:bytes} in {83:duration}").PlainText);
        Assert.Equal("12.4k hits for 1,234.50 €", UI.Markup($"{12400:short} hits for {1234.5m:money €}").PlainText);
        Assert.Equal("$1,234.50", UI.Text(1234.5, "money $"));
        Assert.Equal("0.3333", UI.Text(1 / 3.0, "0.0000"));
    }

    [Fact]
    public void One_culture_for_everything_that_is_shown()
    {
        CultureInfo before = UI.Culture;
        try
        {
            UI.Culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            UI.Culture.NumberFormat.NumberDecimalSeparator = ",";
            UI.Culture.NumberFormat.NumberGroupSeparator = ".";
            Assert.Equal("1.234,5", UI.Markup($"{1234.5}").PlainText);
            Shown.Is("""
                    A
                ─────
                 12,5
                100,0
                """, new Table("A").Row(12.5).Row(100.0));
            Assert.EndsWith("█ 1.234,5", new BarChart().Add("a", 1234.5).ToText(30), StringComparison.Ordinal);
        }
        finally
        {
            UI.Culture = before;
        }
    }

    [Fact]
    public void All_numbers_of_a_column_have_the_same_decimals()
    {
        Shown.Is("""
                 x
            ──────
            1.0835
            0.0042
            """, new Table("x").Row(1.08345).Row(0.0042));
        // Nobody knows the last digits of 1234.0000.
        Shown.Is("""
                  x
            ───────
             0.0012
            1234.00
            """, new Table("x").Row(0.0012).Row(1234.0));
    }

    [Fact]
    public void Numbers_beside_words_keep_their_own_decimals() => Shown.Is("""
        Key   Value
        cpu   41.5
        free  0.0042
        ok    ✓
        """, Table.From(new Dictionary<string, object?> { ["cpu"] = 41.5, ["free"] = 0.0042, ["ok"] = true }).Style(TableStyles.Borderless));

    [Fact]
    public void A_format_of_a_plain_table_is_used() =>
        Assert.EndsWith("2.346", new Table("C").Column("C", c => c.Format("0.000")).Row(2.34567).ToText(), StringComparison.Ordinal);

    [Fact]
    public void Columns_for_sizes_times_and_money_have_a_total()
    {
        var files = new[] { (Name: "a.zip", Size: 1234567L, Took: TimeSpan.FromSeconds(83), Price: 1234.5m), (Name: "b.zip", Size: 512L, Took: TimeSpan.FromMilliseconds(34), Price: 3m) };
        DataTable<(string Name, long Size, TimeSpan Took, decimal Price)> table = Table.From(files)
            .Column("Name", f => f.Name)
            .Column("Size", f => f.Size, c => c.Bytes())
            .Column("Took", f => f.Took, c => c.Duration())
            .Column("Price", f => f.Price, c => c.Money("€"))
            .Totals();
        Shown.Is("""
            Name     Size        Took       Price
            ─────────────────────────────────────
            a.zip  1.2 MB  1 min 23 s  1,234.50 €
            b.zip   512 B       34 ms      3.00 €
            ─────────────────────────────────────
            Total  1.2 MB  1 min 23 s  1,237.50 €
            """, table);

        // A number stays together with its unit, a long name gives its room.
        files[0].Name = "release-notes-2026.pdf";
        Assert.Contains("1.2 MB  1 min 23 s  1,234.50 €", table.ToText(42), StringComparison.Ordinal);
    }

    [Fact]
    public void Small_shares_are_not_zero()
    {
        string text = new ShareChart().Add("a", 99999).Add("b", 1).ToText(60);
        Assert.Contains("b", text, StringComparison.Ordinal);
        Assert.Contains("<0.1%", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Small_values_of_a_chart_are_readable() =>
        Shown.Is("""
            a ██▊ 0.001
            b ███████████ 0.004
            """, new BarChart().Add("a", 0.001).Add("b", 0.004), 19);
}
