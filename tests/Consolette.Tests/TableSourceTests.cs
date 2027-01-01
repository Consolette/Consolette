using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Dynamic;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Xunit;

namespace Consolette.Tests;

/// <summary>Where the rows, the columns, the names and the sums of a table come from.</summary>
public class TableSourceTests
{
    private interface INamed
    {
        string Name { get; }
    }

    private interface IProduct : INamed
    {
        double Price { get; }
    }

    private sealed record Product(string Name, double Price, bool IsSecret = true) : IProduct;

    // ------------------------------------------------------------------ rows

    [Fact]
    public void Every_condition_counts() => Shown.Is("""
        Value
        ─────
            6
            8
        """, Table.From(Enumerable.Range(1, 8)).Where(x => x > 5).Where(x => x % 2 == 0));

    [Fact]
    public void Rows_that_can_be_read_only_once_are_there_in_every_container()
    {
        static UiComponent Rows()
        {
            var rows = new BlockingCollection<int> { 1, 2 };
            rows.CompleteAdding();
            return Table.From(rows.GetConsumingEnumerable()).ShowHeader(false);
        }

        Assert.Equal("1\n2", Rows().ToText(40).TrimEnd());
        Assert.Equal("1  x\n2", new Columns(Rows(), "x").ToText(40).TrimEnd());
        Assert.Contains("2", new Grid().Row("a", Rows()).ToText(40), StringComparison.Ordinal);
        Assert.Contains("2", new Pane(new Columns(new Stack(Rows()), "x")).ToText(40), StringComparison.Ordinal);
        Assert.Contains("2", new Split("a", "b").Show("a", Rows()).Height(6).ToText(40), StringComparison.Ordinal);
    }

    [Fact]
    public void Data_is_read_once_for_a_picture_and_again_for_the_next_one()
    {
        int read = 0;
        IEnumerable<int> Read()
        {
            read++;
            yield return read;
        }

        var page = new Columns(Table.From(Read()).ShowHeader(false), "x");
        Assert.Equal("1  x", page.ToText(40).TrimEnd());
        Assert.Equal("2  x", page.ToText(40).TrimEnd());
        Assert.False(Table.From(Read()).Expand().IsWide);
        Assert.Equal(2, read);
    }

    // ------------------------------------------------------------------ columns

    [Fact]
    public void Dynamic_rows_say_themselves_what_they_are()
    {
        dynamic row = new ExpandoObject();
        row.Name = "Ann";
        row.Age = 31;
        const string expected = """
            Name  Age
            ─────────
            Ann    31
            """;
        Shown.Is(expected, Table.From(new List<dynamic> { row }));
        Shown.Is(expected, Table.From(new List<object?> { null, new { Name = "Ann", Age = 31 } }).Where(x => x is not null));
        Shown.Is("""
            A  B
            ────
            1  –
            –  2
            """, Table.From(new object[] { new { A = 1 }, new { B = 2 } }));
        Shown.Is("""
            Value
            ─────
            a
            2
            """, Table.From(new object[] { "a", 2 }));
        Shown.Is("a  1\nb  2", Table.From(new object[] { ("a", 1), ("b", 2) }));
    }

    [Fact]
    public void Every_kind_of_dictionary_has_a_column_for_every_key()
    {
        const string expected = """
            Ann  Marty
            ──────────
              1      –
              –      2
            """;
        var one = new Dictionary<string, int> { ["Ann"] = 1 };
        var two = new Dictionary<string, int> { ["Marty"] = 2 };
        Shown.Is(expected, Table.From(new List<IReadOnlyDictionary<string, int>> { one, two }));
        Shown.Is(expected, Table.From(new List<IDictionary<string, int>> { one, two }));
        Shown.Is(expected, Table.From(new List<object> { one, two }));
        Shown.Is(expected, Table.From(new List<IEnumerable<KeyValuePair<string, int>>> { one.Select(x => x), two.Select(x => x) }));
        Shown.Is(expected, Table.From(new List<JsonObject> { new() { ["Ann"] = 1 }, new() { ["Marty"] = 2 } }));
    }

    [Fact]
    public void A_list_has_a_column_for_every_element()
    {
        Shown.Is("1  2\n3  –", Table.From(new List<int[]> { new[] { 1, 2 }, new[] { 3 } }));
        Shown.Is("1  2\n3  –", Table.From(new List<List<int>> { new() { 1, 2 }, new() { 3 } }));
        Shown.Is("a  2", Table.From(new List<JsonArray> { new("a", 2) }));
    }

    [Fact]
    public void An_interface_has_the_properties_of_its_interfaces() => Shown.Is("""
        Name  Price
        ───────────
        Tea     2.0
        """, Table.From(new List<IProduct> { new Product("Tea", 2) }));

    [Fact]
    public void A_group_has_a_key() =>
        Assert.Equal("Key\n───\n  0\n  1", Table.From(new[] { 2, 1 }.GroupBy(x => x % 2)).ToText(20).TrimEnd());

    [Fact]
    public void A_list_of_names_takes_objects_without_a_type()
    {
        dynamic row = new ExpandoObject();
        row.Name = "Ann";
        Shown.Is("Name ··· Ann", KeyValueList.From((ExpandoObject)row));
        Shown.Is("Name ··· Ann", KeyValueList.From((object)new { Name = "Ann" }));
        Shown.Is("Name ··· Ann", KeyValueList.From((IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["Name"] = "Ann" }));
    }

    // ------------------------------------------------------------------ names

    private sealed class Settings
    {
        public string UserName { get; set; } = "ann";

        [Display(Name = "Size of the font")]
        public int FontSize { get; set; } = 12;
    }

    private sealed record Letter([Display(Name = "From")] string Sender, int OrderId);

    [Fact]
    public void A_property_has_the_same_name_in_a_table_a_list_a_grid_and_a_form()
    {
        Settings[] all = [new()];
        Shown.Is("User name ·········· ann\nSize of the font ··· 12", KeyValueList.From(all[0]));
        Assert.StartsWith("User name  Size of the font\n", Table.From(all).ToText(60), StringComparison.Ordinal);
        Assert.StartsWith("From  Order id\n", Table.From(new[] { new Letter("Ann", 7) }).ToText(60), StringComparison.Ordinal);
        string form = new Form<Settings>("Settings", all[0]).ToText(60), grid = new DataGrid<Settings>(all).SortBy("FontSize").ToText(60);
        Assert.All(new[] { "User name", "Size of the font" }, name =>
        {
            Assert.Contains(name, form, StringComparison.Ordinal);
            Assert.Contains(name, grid, StringComparison.Ordinal);
        });
        Assert.DoesNotContain("Total  7", Table.From(new[] { new Letter("Ann", 7) }).Totals().ToText(60), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sales.csv")]
    [InlineData(" data/Sales 2026.TSV\n")]
    public void The_name_of_a_file_is_no_table(string name)
    {
        string message = Assert.Throws<FormatException>(() => Table.FromCsv(name.TrimEnd())).Message;
        Assert.Contains("is the name of a file. Use Table.FromCsv(File.ReadAllText(path)).", message, StringComparison.Ordinal);
        Assert.Contains("Table.FromJson(File.ReadAllText(path))", Assert.Throws<FormatException>(() => Table.FromJson("sales.json")).Message, StringComparison.Ordinal);
        Assert.Equal(1, Table.FromCsv("file\nsales.csv").Count);
        Assert.Equal(0, Table.FromCsv("id;sales.csv").Count);
    }

    // ------------------------------------------------------------------ groups and widths

    [Fact]
    public void A_heading_is_wider_than_narrow_columns()
    {
        var items = new[] { new { Id = 1, Qty = 5, Kind = "Electronics" }, new { Id = 2, Qty = 7, Kind = "Office supplies" } };
        DataTable<T> Of<T>(T[] all, Func<T, int> id, Func<T, int> quantity, Func<T, string> kind) => Table.From(all).Column("Id", x => id(x)).Column("Qty", x => quantity(x)).GroupBy(kind);
        Shown.Is("""
            Id  Qty
            ───────
            Electronics
             1    5

            Office supplies
             2    7
            """, Of(items, x => x.Id, x => x.Qty, x => x.Kind));
        string framed = Of(items, x => x.Id, x => x.Qty, x => x.Kind).Style(TableStyles.Rounded).ToText(80);
        Assert.Contains("│ Office supplies │", framed, StringComparison.Ordinal);
        foreach (TableStyle style in TableStyles.All)
        {
            foreach (int width in (int[])[80, 20, 12, 8, 3, 1])
                Assert.All(Of(items, x => x.Id, x => x.Qty, x => x.Kind).Style(style).ToText(width).Split('\n'), row => Assert.True(CharacterWidth.Width(row.TrimEnd()) <= Math.Max(width, style.Markdown ? 99 : 0), row));
        }
    }

    [Fact]
    public void A_wide_cell_fits_after_another_look()
    {
        Table Made() => new Table("A", "B").Row(new TableCell("A name over two columns").Span(2)).Row(1, 2);
        Table drawn = Made();
        _ = drawn.Style(TableStyles.Rounded).ToText(80);
        Assert.Equal(Made().Style(TableStyles.Borderless).ToText(80), drawn.Style(TableStyles.Borderless).ToText(80));
        drawn = Made();
        _ = drawn.Style(TableStyles.Rounded with { ColumnLines = false }).ToText(80);
        Assert.Equal(Made().Style(TableStyles.Compact).ToText(80), drawn.Style(TableStyles.Compact).ToText(80));
    }

    // ------------------------------------------------------------------ sums

    [Fact]
    public void Every_kind_of_number_stands_on_the_right_and_has_a_sum() => Shown.Is("""
        Big  Wide  Half
        ───────────────
          1    20   0.5
          2     5   1.5
        ───────────────
          3    25   2.0
        """, Table.From(new[] { (Big: new BigInteger(1), Wide: (Int128)20, Half: (Half)0.5), (Big: new BigInteger(2), Wide: (Int128)5, Half: (Half)1.5) })
            .Column("Big", x => x.Big).Column("Wide", x => x.Wide).Column("Half", x => x.Half).Totals());

    [Fact]
    public void Very_large_whole_numbers_keep_every_digit_of_their_sum()
    {
        Int128 wide = Int128.Parse("100000000000000000000000000000", CultureInfo.InvariantCulture); // a decimal ends before it
        BigInteger big = BigInteger.Pow(10, 40); // and an Int128 before this one
        Shown.Is("""
                                    Amount
            ──────────────────────────────
            100000000000000000000000000000
                                         7
                                         –
            100000000000000000000000000001
            ──────────────────────────────
            200000000000000000000000000008
            """, Sum(wide, 7, null, (UInt128)wide + 1), 60);
        Shown.Is("""
                                               Amount
            ─────────────────────────────────────────
            10000000000000000000000000000000000000000
                       100000000000000000000000000000
                       100000000000000000000000000001
                                                   -8
            ─────────────────────────────────────────
            10000000000199999999999999999999999999993
            """, Sum(big, wide, (UInt128)wide + 1, -8), 60);
        Shown.Is("""
                                    Amount
            ──────────────────────────────
                                         7
                                         2
            100000000000000000000000000000
            ──────────────────────────────
            100000000000000000000000000009
            """, Sum((nint)7, (nuint)2, wide), 60);
        Assert.Contains("10000000000000000000000000000000000000009", Sum((nint)7, (nuint)2, big).ToText(60), StringComparison.Ordinal);
        static UiComponent Sum(params object?[] numbers) => Table.From(numbers).Column("Amount", x => x).Totals();
    }

    [Fact]
    public void A_sum_that_is_too_large_is_no_error()
    {
        Assert.Contains("\n                                 3.4e38", Table.From(new[] { Int128.MaxValue, Int128.MaxValue }).Column("Sum", x => x).Totals().ToText(60), StringComparison.Ordinal);
        Assert.Contains("\n                                 3.4e38", Table.From(new[] { UInt128.MaxValue }).Column("Sum", x => x).Totals().ToText(60), StringComparison.Ordinal);
        Assert.Contains(" 1e29", Table.From(new object[] { (Int128)1e29, 0.5 }).Column("Sum", x => x).Totals().ToText(60), StringComparison.Ordinal);
        Assert.Contains(" 1e40", Table.From(new object[] { BigInteger.Pow(10, 40), 0.5 }).Column("Sum", x => x).Totals().ToText(60), StringComparison.Ordinal);
        Assert.Contains("1.58e29", Table.From(new[] { decimal.MaxValue, decimal.MaxValue }).Column("Sum", x => x).Totals().ToText(60), StringComparison.Ordinal);
        Assert.Contains("too long", Table.From(new[] { TimeSpan.MaxValue, TimeSpan.MaxValue }).Column("Time", x => x).Totals().ToText(60), StringComparison.Ordinal);
    }
}
