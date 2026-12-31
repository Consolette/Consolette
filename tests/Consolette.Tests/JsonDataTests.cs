using System.Collections;
using System.Data;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette.Tests;

/// <summary>What every component gives to other programs with <c>--json</c>.</summary>
public class JsonDataTests
{
    private sealed record Server(string Name, string Town, double Cpu, long FreeSpace, bool Ok);

    private static readonly Server[] Servers =
    [
        new("api-1", "London", 41.5, 3_200_000_000, true),
        new("api-2", "Leeds", 93.25, 0, false),
        new("web-1", "London", 7, 512, true),
    ];

    private static UiAppResult Run(Action work) => UI.App("shop", "Manages a small shop").Json().Command("show", "Shows it", c => c.Do(work)).Test("show --json");

    /// <summary>Compares the whole result, and looks that nothing goes to the error stream.</summary>
    private static void Is(string json, Action work)
    {
        UiAppResult result = Run(work);
        Assert.Equal((json.ReplaceLineEndings("\n"), "", 0), (result.Output, result.Errors, result.ExitCode));
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json), new JsonReaderOptions { AllowMultipleValues = true });
        while (reader.Read()) { } // the test itself must not ask for broken JSON
    }

    private static void Is(string json, UiComponent component) => Is(json, component.Print);

    /// <summary>One value in a cell.</summary>
    private static string Cell(object? value)
    {
        string row = Run(new Table("a").Row(value).Print).Output;
        Assert.StartsWith("[{\"a\":", row);
        Assert.EndsWith("}]", row);
        using (JsonDocument.Parse(row)) { }
        return row[6..^2];
    }

    // ------------------------------------------------------------------ values

    [Fact]
    public void A_value_keeps_its_kind()
    {
        Assert.Equal("null", Cell(null));
        Assert.Equal("null", Cell(DBNull.Value));
        Assert.Equal("true", Cell(true));
        Assert.Equal("7", Cell(7));
        Assert.Equal("-7", Cell((sbyte)-7));
        Assert.Equal("18446744073709551615", Cell(ulong.MaxValue));
        Assert.Equal("41.5", Cell(41.5));
        Assert.Equal("0.1", Cell(0.1f));
        Assert.Equal("1E+22", Cell(1e22));
        Assert.Equal("1.50", Cell(1.50m));
        Assert.Equal("0.5", Cell((Half)0.5));
        Assert.Equal("123456789012345678901234567890", Cell(BigInteger.Parse("123456789012345678901234567890", CultureInfo.InvariantCulture)));
        Assert.Equal("\"x\"", Cell('x'));
        Assert.Equal("\"Friday\"", Cell(DayOfWeek.Friday));
        Assert.Equal("\"0f8fad5b-d9cb-469f-a165-70867728950e\"", Cell(new Guid("0f8fad5b-d9cb-469f-a165-70867728950e")));
        Assert.Equal("\"https://example.com/a?b=c&d=e\"", Cell(new Uri("https://example.com/a?b=c&d=e")));
        Assert.Equal("\"AQID\"", Cell(new byte[] { 1, 2, 3 }));
        Assert.Equal("\"1.2.3\"", Cell(new Version(1, 2, 3)));
    }

    [Fact]
    public void Infinity_is_a_text_because_JSON_has_no_number_for_it()
    {
        Assert.Equal("\"NaN\"", Cell(double.NaN));
        Assert.Equal("\"Infinity\"", Cell(double.PositiveInfinity));
        Assert.Equal("\"-Infinity\"", Cell(float.NegativeInfinity));
    }

    [Fact]
    public void Dates_and_times_are_written_so_that_every_program_reads_them()
    {
        Assert.Equal("\"2026-12-01T08:30:00\"", Cell(new DateTime(2026, 12, 1, 8, 30, 0)));
        Assert.Equal("\"2026-12-01T08:30:00Z\"", Cell(new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc)));
        Assert.Equal("\"2026-12-01T08:30:00.125\"", Cell(new DateTime(2026, 12, 1, 8, 30, 0, 125)));
        Assert.Equal("\"2026-12-01T08:30:00+01:00\"", Cell(new DateTimeOffset(2026, 12, 1, 8, 30, 0, TimeSpan.FromHours(1))));
        Assert.Equal("\"2026-12-01\"", Cell(new DateOnly(2026, 12, 1)));
        Assert.Equal("\"08:30:00\"", Cell(new TimeOnly(8, 30)));
        Assert.Equal("\"1.02:03:04\"", Cell(new TimeSpan(1, 2, 3, 4)));
    }

    [Theory]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData(@"C:\new", "\"C:\\\\new\"")]
    [InlineData("one\ntwo\r\n\tthree", "\"one\\ntwo\\r\\n\\tthree\"")]
    [InlineData("\u0001\u007f\u009b", "\"\\u0001\\u007f\\u009b\"")]
    [InlineData("<b>bold</b> & 'more'", "\"<b>bold</b> & 'more'\"")]
    [InlineData("Zoë 東京 👩‍🚀", "\"Zoë 東京 👩‍🚀\"")]
    [InlineData("", "\"\"")]
    public void A_text_is_the_same_on_the_other_side(string text, string json)
    {
        Assert.Equal(json, Cell(text));
        Assert.Equal(text, JsonSerializer.Deserialize<string>(json));
    }

    [Fact]
    public void Half_of_an_emoji_does_not_break_the_document()
    {
        Assert.Equal("\"a\ufffdb\"", Cell("a\ud83db"));
        Assert.Equal("\"\ufffd\"", Cell("\udc69"));
        Assert.Equal("\"\ufffd👩\"", Cell("\ud83d👩"));
    }

    [Fact]
    public void Lists_and_objects_stay_what_they_are()
    {
        Assert.Equal("[1,2,null]", Cell(new int?[] { 1, 2, null }));
        Assert.Equal("[\"a\",[true,2.5]]", Cell(new ArrayList { "a", new object[] { true, 2.5 } }));
        Assert.Equal("{\"Free space\":5,\"on\":false}", Cell(new Dictionary<string, object> { ["Free space"] = 5, ["on"] = false }));
        Assert.Equal("{\"1\":\"one\"}", Cell(new SortedDictionary<int, string> { [1] = "one" }));
        Assert.Equal("[\"a\",5]", Cell(("a", 5)));
        Assert.Equal("{\"a\":[1,{\"b\":null}],\"n\":1.50}", Cell(JsonNode.Parse("""{ "a": [1, { "b": null }], "n": 1.50 }""")));
        Assert.Equal("{\"a\":1}", Cell(JsonDocument.Parse("""{ "a": 1 }""").RootElement));
    }

    [Fact]
    public void A_text_with_colors_gives_its_words()
    {
        Assert.Equal("\"2 of 3 passed\"", Cell(UI.Markup("<ok>2</> of <b>3</> passed")));
        Assert.Equal("[{\"a\":\"5 GB\"}]", Run(() => new Table("a").Row($"<b>{5_000_000_000:bytes}</>").Print()).Output);
        Assert.Equal("\"red\"", Cell(new AnsiText("\e[31mred\e[0m")));
    }

    [Fact]
    public void A_small_picture_in_a_cell_gives_its_value()
    {
        Assert.Equal("42", Cell(new ProgressBar("Disk", 42)));
        Assert.Equal("null", Cell(new ProgressBar().NoEnd()));
        Assert.Equal("[1,2.5,3]", Cell(new Sparkline(1, 2.5, 3)));
        Assert.Equal("\"ok\"", Cell(new Badge("ok", Tone.Success)));
        Assert.Equal("[\"build: passed\",\"new\"]", Cell(new Badge("build", "passed").Add("new")));
        Assert.Equal("[\"web\",\"db\"]", Cell(new Chips("web", "db")));
        Assert.Equal("\"src/util/text.cs:42\"", Cell(new TextPath("src/util/text.cs").Line(42)));
        Assert.Equal("\"Running\"", Cell(new StatusIndicator("Running", StatusLevel.Success)));
        Assert.Equal("\"https://example.com\"", Cell(new QrCode("https://example.com")));
        Assert.Equal("\"select 1\\nfrom x\"", Cell(new CodeBlock("select 1\nfrom x", "sql")));
        Assert.Equal("[\"a\",\"b\"]", Cell(new BulletList("a", "b")));
        Assert.Equal("[{\"x\":1}]", Cell(new Pane(new Table("x").Row(1)).Title("Inside")));
        Assert.Equal("7", Cell(new Place(new ProgressBar(value: 7)).Center()));
    }

    // ------------------------------------------------------------------ the names

    [Theory]
    [InlineData("Name", "name")]
    [InlineData("Free space", "freeSpace")]
    [InlineData("FreeSpace", "freeSpace")]
    [InlineData("CPU", "cpu")]
    [InlineData("CPU load", "cpuLoad")]
    [InlineData("IPAddress", "ipAddress")]
    [InlineData("Order ID", "orderID")]
    [InlineData("user_id", "user_id")]
    [InlineData("userId", "userId")]
    [InlineData("% used", "used")]
    [InlineData("Load (1 min)", "load1Min")]
    [InlineData("Who's there?", "whosThere")]
    [InlineData("2027", "2027")]
    [InlineData("Größe", "größe")]
    [InlineData("名前", "名前")]
    [InlineData("  ", "column1")]
    [InlineData("→", "column1")]
    public void A_header_makes_the_name(string header, string name) => Is($"[{{\"{name}\":1}}]", new Table(header).Row(1));

    [Fact]
    public void Every_column_has_a_name_of_its_own()
    {
        Is("[{\"name\":1,\"name2\":2,\"column3\":3,\"column4\":4}]", new Table("Name", "name", "").Row(1, 2, 3, 4));
        Is("[{\"item\":\"Apple\",\"n\":3}]", new Table("Item").Column("How many", c => c.Name("n")).Row("Apple", 3));
        Is("[{\"id\":\"api-1\",\"cpu\":41.5}]", Table.From(Servers[..1]).Column("Name", s => s.Name, c => c.Name("id")).Column("CPU", s => s.Cpu));
    }

    // ------------------------------------------------------------------ tables

    [Fact]
    public void A_list_of_objects_has_all_its_properties() => Is("""
        [{"name":"api-1","town":"London","cpu":41.5,"freeSpace":3200000000,"ok":true},
         {"name":"api-2","town":"Leeds","cpu":93.25,"freeSpace":0,"ok":false},
         {"name":"web-1","town":"London","cpu":7,"freeSpace":512,"ok":true}]
        """, () => UI.Table(Servers));

    [Fact]
    public void What_is_only_for_the_eye_is_not_there() => Is("""
        [{"server":"api-2","free":0,"load":0.9325},
         {"server":"api-1","free":3200000000,"load":0.415}]
        """, Table.From(Servers).Where(s => s.Cpu > 10).SortByDescending(s => s.Cpu)
        .Column("Server", s => s.Name, c => c.Show(s => $"<b>{s.Name}</>")).Column("Free", s => s.FreeSpace, c => c.Bytes().ToneWhen(s => s.FreeSpace == 0, Tone.Error))
        .Column("Load", s => s.Cpu / 100, c => c.Format("P0"))
        .Title("Servers").Caption("now").Numbered().Totals().MaxRows(1).Style(TableStyles.Rounded));

    [Fact]
    public void A_group_stands_in_every_row() => Is("""
        [{"group":"London","name":"api-1","ok":true},
         {"group":"London","name":"web-1","ok":true},
         {"group":"Leeds","name":"api-2","ok":false}]
        """, Table.From(Servers).GroupBy(s => s.Town).Column("Name", s => s.Name).Column("Ok", s => s.Ok));

    [Fact]
    public void A_section_is_a_group_too() => Is("""
        [{"group2":null,"item":"Tea","group":1},
         {"group2":"Fruit","item":"Apple","group":2},
         {"group2":"Fruit","item":"Pear","group":3}]
        """, new Table("Item", "Group").Row("Tea", 1).Section("Fruit").Row("Apple", 2).Line().Row("Pear", 3).Footer("Total", 6));

    [Fact]
    public void Cells_that_are_not_there_are_null() => Is("""
        [{"a":1,"b":null,"c":null},
         {"a":"wide","b":null,"c":3}]
        """, new Table("A", "B", "C").Row(1).Row(new TableCell("wide").Span(2), 3));

    [Fact]
    public void A_table_without_rows_is_an_empty_list()
    {
        Is("[]", new Table("A", "B"));
        Is("[]", new Table());
        Is("[]", () => UI.Table(Array.Empty<Server>()));
    }

    [Fact]
    public void Simple_values_and_tuples_are_rows_as_well()
    {
        Is("[{\"value\":3},\n {\"value\":5}]", () => UI.Table(new[] { 3, 5 }));
        Is("[{\"column1\":\"a\",\"column2\":1}]", () => UI.Table(new[] { ("a", 1) }));
        Is("[{\"Free space\":5,\"on\":true},\n {\"Free space\":null,\"on\":false}]",
            () => UI.Table(new Dictionary<string, object>[] { new() { ["Free space"] = 5, ["on"] = true }, new() { ["on"] = false } }));
    }

    [Fact]
    public void A_table_of_JSON_gives_the_same_JSON()
    {
        const string Json = """[{"id":7,"Full name":"Ann","tags":["a","b"],"price":1.50,"at":{"x":1e3}}]""";
        Is(Json, Table.FromJson(Json));
        Is("[{\"value\":1},\n {\"value\":\"two\"}]", Table.FromJson("[1, \"two\"]"));
    }

    [Fact]
    public void A_column_of_a_CSV_file_has_numbers_when_all_of_it_are_numbers() => Is("""
        [{"Item":"Apple","Price":1.50,"Code":"007","Left":null},
         {"Item":"Pear","Price":2,"Code":"8","Left":3}]
        """, Table.FromCsv("Item,Price,Code,Left\nApple,1.50,007,\nPear,2,8,3"));

    [Fact]
    public void A_cell_over_several_columns_leaves_the_numbers_beside_it() => Is("""
        [{"Item":"Apple","Price":1.50,"Left":"3"},
         {"Item":"All","Price":null,"Left":"many"}]
        """, Table.FromCsv("Item,Price,Left\nApple,1.50,3").Row(new TableCell("All").Span(2), "many"));

    [Fact]
    public void A_table_of_a_database_keeps_the_names_of_its_columns()
    {
        using var data = new System.Data.DataTable();
        data.Columns.Add("user_id", typeof(int)).Caption = "Number of the user";
        data.Columns.Add("Full name", typeof(string));
        data.Rows.Add(7, "Ann");
        data.Rows.Add(8, DBNull.Value);
        const string Json = "[{\"user_id\":7,\"Full name\":\"Ann\"},\n {\"user_id\":8,\"Full name\":null}]";
        Is(Json, () => UI.Table(data));
        Is(Json, () => UI.Table(data.CreateDataReader()));
    }

    // ------------------------------------------------------------------ lists, trees and objects

    [Fact]
    public void Facts_are_one_object()
    {
        Is("{\"name\":\"api-1\",\"freeSpace\":512,\"upSince\":\"2026-12-01\",\"value\":null,\"name2\":\"x\"}",
            new KeyValueList().Add("Name", "api-1").Add("Free space", 512).Add("Up since", new DateOnly(2026, 12, 1)).Add("", (object?)null).Add("Name", "x"));
        Is("{\"name\":\"api-1\",\"town\":\"London\",\"cpu\":41.5,\"freeSpace\":3200000000,\"ok\":true}", KeyValueList.From(Servers[0]));
        Is("{\"Free space\":5}", KeyValueList.From(new Dictionary<string, int> { ["Free space"] = 5 }));
        Is("{}", new KeyValueList());
    }

    [Fact]
    public void A_list_has_values_or_objects()
    {
        Is("[\"Milk\",\n \"Bread\"]", () => UI.List("Milk", "Bread"));
        Is("[3,\n 5]", () => UI.List([3, 5]));
        Is("[{\"name\":\"api-1\",\"done\":true},\n {\"name\":\"api-2\",\"done\":false}]", BulletList.From(Servers[..2], s => s.Name, done: s => s.Ok));
        Is("[{\"name\":\"Fruit\",\"children\":[{\"name\":\"Apple\",\"children\":[]}]},\n {\"name\":\"Tea\",\"children\":[]}]", new BulletList().Add("Fruit", f => f.Add("Apple")).Add("Tea"));
        Is("[{\"name\":\"a\",\"done\":null,\"children\":[{\"name\":\"b\",\"done\":true,\"children\":[]}]}]", new BulletList().Add("a", inside => inside.Add("b", done: true)));
        Is("[]", new BulletList());
        Is("[]", BulletList.From(Array.Empty<Server>(), s => s.Name, done: s => s.Ok));
    }

    [Fact]
    public void Names_beside_each_other_are_a_list()
    {
        Is("[\"a.cs\",\n \"b.cs\"]", new Grid().Cells(["a.cs", "b.cs"]));
        Is("[1,\n 2]", new Grid().Cells([1, 2]));
    }

    [Fact]
    public void A_tree_has_names_and_children()
    {
        Is("{\"name\":\"src\",\"children\":[{\"name\":\"util\",\"children\":[{\"name\":\"a.cs\",\"children\":[]}]}]}", new Tree("src").Add("util", u => u.Leaf("a.cs")));
        Is("[{\"name\":\"a\",\"children\":[]},\n {\"name\":\"b\",\"children\":[]}]", new Tree().Leaf("a", "b"));
        Is("{\"name\":\"3\",\"children\":[{\"name\":\"2\",\"children\":[{\"name\":\"1\",\"children\":[]}]}]}", Tree.From(3, n => $"{n}", n => n > 1 ? [n - 1] : []));
        Is("[{\"name\":\"1\",\"children\":[]}]", Tree.From([1], n => $"{n}", _ => []));
        Is("[]", new Tree());

        var folded = new Tree("src");
        folded.Add("util").Leaf("a.cs").Fold();
        Is("{\"name\":\"src\",\"children\":[{\"name\":\"util\",\"children\":[{\"name\":\"a.cs\",\"children\":[]}]}]}", folded);
    }

    [Fact]
    public void JSON_stays_as_it_is_without_the_blanks()
    {
        Is("{\"id\":7,\"items\":[{\"name\":\"tea\",\"price\":1.50}]}", () => UI.Json("""{ "id": 7, "items": [ { "name": "tea", "price": 1.50 } ] }"""));
        Is("[1,\n [2,3]]", () => UI.Json("[1, [2, 3]]"));
        Is("{\"id\":7,\"token\":\"••••••\"}", JsonView.From("""{ "id": 7, "token": "abc" }""").Hide("token").Depth(1).MaxItems(1));
        Is("null", JsonView.From(""));
    }

    [Fact]
    public void Broken_JSON_is_a_message()
    {
        UiAppResult result = Run(() => UI.Json("{ \"id\": }"));
        Assert.Equal("", result.Output);
        Assert.Contains("\"id\"", result.Errors);
    }

    private sealed class Node
    {
        public string Name { get; init; } = "";

        public Node? Next { get; set; }

        public string Password => "secret";

        public int Broken => throw new InvalidOperationException("No connection");

        public Dictionary<string, object?> More { get; } = new() { ["a \"b\""] = 1, ["When"] = new DateOnly(2026, 12, 1) };

        public Lazy<int> Later { get; } = new(() => 5);
    }

    [Fact]
    public void An_object_is_whole_whatever_its_picture_leaves_out()
    {
        Is("{\"name\":\"api-1\",\"town\":\"London\",\"cpu\":41.5,\"freeSpace\":3200000000,\"ok\":true}", new ObjectView(Servers[0]).Depth(1));
        Is("[" + string.Join(",\n ", Enumerable.Range(0, 200)) + "]", () => UI.Dump(Enumerable.Range(0, 200)));
        var node = new Node { Name = "x" };
        node.Next = node;
        Is("{\"name\":\"x\",\"next\":null,\"password\":\"••••••\",\"broken\":\"✗ No connection\",\"more\":{\"a \\\"b\\\"\":1,\"When\":\"2026-12-01\"},\"later\":null}",
            new ObjectView(node).Hide("Password"));
        Is("{\"json\":{\"Id\":[1,\"a\\\"\"]},\"text\":\"5\"}", () => UI.Dump(new { Json = JsonNode.Parse("""{ "Id": [1, "a\""] }"""), Text = "5" }));
        Is("null", () => UI.Dump((object?)null));
    }

    // ------------------------------------------------------------------ parts that hold others

    private sealed class ServerPart : UiPart
    {
        protected override UiComponent Build() => new Pane(UI.Line("Servers"), new Table("Name").Row("api-1")).Title("Own");
    }

    [Fact]
    public void Data_is_found_wherever_it_stands()
    {
        const string One = "[{\"a\":1}]", Two = "[{\"b\":2}]";
        Table a = new Table("A").Row(1), b = new Table("B").Row(2);
        Is($"{One}\n{Two}", new Columns(a, new Pane(b).Title("Second")));
        Is($"{One}\n{Two}", new Stack(new Place(a).Center(), new Callout[] { Callout.Info().Add(b) }[0]));
        Is($"{One}\n{Two}", new TabBar().Add("One", a).Add("Two", b));
        Is($"{One}\n{Two}", new Accordion().Add("One", a, open: true).Add("Two", b));
        Is($"{One}\n{Two}", new Split("left", "right").Show("left", a).Show("right", b));
        Is($"{One}\n{Two}", new Grid().Row(a, b));
        Is($"{One}\n{Two}", new Overlay(a).Show(b));
        Is(One, new Quote(a, "Ann"));
        Is("[{\"name\":\"api-1\"}]", () => Assert.NotNull(new ServerPart()), new ServerPart());
    }

    private static void Is(string json, Action check, UiComponent part)
    {
        check();
        UiAppResult result = Run(part.Print);
        Assert.Equal((json, "Servers"), (result.Output, result.Errors));
    }
}
