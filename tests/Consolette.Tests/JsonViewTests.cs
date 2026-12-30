using System.Text.Json;
using System.Text.Json.Serialization;

namespace Consolette.Tests;

public partial class JsonViewTests
{
    private const string Json = """{"id":7,"name":"Ann","tags":["a","b"],"address":{"city":"London","zip":null},"none":[]}""";

    internal sealed record Point(int X, int Y);

    private enum PayState { Open, PaidLater }

    private sealed record Payment(int Id, PayState State, (double From, double To) Range, DateOnly Day, string[] Tags, Dictionary<string, int> Parts, string? Note);

    private sealed class Folder(string name)
    {
        public string Name => name;

        public Folder? Inside { get; set; }
    }

    [JsonSerializable(typeof(Point))]
    internal sealed partial class PointJson : JsonSerializerContext;

    [Fact]
    public void Shows_json_with_one_value_in_a_row() => Shown.Is("""
        {
          "id": 7,
          "name": "Ann",
          "tags": ["a", "b"],
          "address": {
            "city": "London",
            "zip": null
          },
          "none": []
        }
        """, JsonView.From(Json));

    [Theory, InlineData(false), InlineData(true)]
    public void In_a_pipe_no_text_is_broken_so_it_stays_json(bool plain)
    {
        string text = string.Join(" ", Enumerable.Repeat("word …", 30)), numbers = string.Join(",", Enumerable.Range(0, 60));
        string json = $$"""{"text":"{{text}}","list":["{{text}}",1],"numbers":[{{numbers}}]}""";
        UI.Plain = plain;
        try
        {
            string piped = UI.Capture(() => UI.Json(json));
            Assert.Equal(["{", $"  \"text\": \"{text}\",", "  \"list\": [", $"    \"{text}\",", "    1", "  ],", "  \"numbers\": [", "    0,"], piped.Split('\n')[..8]);
            Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(json).RootElement, JsonDocument.Parse(piped).RootElement));
            Assert.Contains("customer.text = ", UI.Capture(() => UI.Print(JsonView.From($$"""{"customer":{{json}}}""").Style(JsonStyles.Paths))).Split('\n')[0]);
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Fact]
    public void In_a_window_and_with_a_width_of_its_own_a_long_text_goes_on_in_the_next_row()
    {
        JsonView json = JsonView.From($$"""{"text":"{{string.Join(" ", Enumerable.Repeat("word", 30))}}"}""");
        Assert.Contains("↪ word", Shown.Text(json, 80));
        Assert.Contains("↪ word", UI.Record(() => UI.Print(json)).ToText());
        Assert.Contains("↪ word", UI.Capture(() => UI.Print(json.Width(60))));
    }

    [Fact]
    public void Depth_folds_what_is_deeper() => Shown.Is("""
        {
          "id": 7,
          "name": "Ann",
          "tags": [ … 2 ],
          "address": { … 2 },
          "none": []
        }
        """, JsonView.From(Json).Depth(1));

    [Fact]
    public void Tree_aligns_the_values() => Shown.Is("""
        ╭─ id       7
        ├─ name     "Ann"
        ├─ tags     ["a", "b"]
        ├─ address
        │  ├─ city  "London"
        │  ╰─ zip   null
        ╰─ none     []
        """, JsonView.From(Json).Style(JsonStyles.Tree));

    [Fact]
    public void Items_counts_the_rest() => Shown.Is("[1, 2, … 3 more]", JsonView.From("[1,2,3,4,5]").MaxItems(2));

    [Fact]
    public void Hide_covers_a_value_on_every_level() => Shown.Is("""
        {
          "token": ••••••,
          "inner": {
            "Token": ••••••
          }
        }
        """, JsonView.From("""{"token":"abc","inner":{"Token":[1,2]}}""").Hide("token"));

    [Fact]
    public void A_mistake_is_marked_and_never_thrown()
    {
        string shown = Shown.Text(JsonView.From("{\n  \"a\": 1\n  \"b\": 2\n}"), 80);
        string[] rows = shown.Split('\n');
        Assert.Equal("  1 │ {", rows[0]);
        Assert.Equal("▌ 3 │   \"b\": 2", rows[2]);
        Assert.StartsWith("    │   ▲ ", rows[3]);
        Assert.DoesNotContain("LineNumber", shown);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void No_text_is_no_data(string json) => Shown.Is("(no data)", JsonView.From(json));

    [Fact]
    public void One_value_is_json_too() => Shown.Is("true", JsonView.From("true"));

    [Fact]
    public void Reads_elements_and_objects_with_type_information()
    {
        const string expected = """
            {
              "X": 1,
              "Y": 2
            }
            """;
        Shown.Is(expected, JsonView.From(new Point(1, 2), PointJson.Default.Point));
        using JsonDocument document = JsonDocument.Parse("""{"X":1,"Y":2}""");
        Shown.Is(expected, JsonView.From(document.RootElement));
    }

    [Fact]
    public void Any_object_becomes_json() => Shown.Is("""
        {
          "id": 7,
          "state": "PaidLater",
          "range": {
            "item1": 0.5,
            "item2": "NaN"
          },
          "day": "2026-03-14",
          "tags": ["new", "日本 <b>"],
          "parts": {
            "Desk lamp": 2
          },
          "note": null
        }
        """, JsonView.From(new Payment(7, PayState.PaidLater, (0.5, double.NaN), new DateOnly(2026, 3, 14), ["new", "日本 <b>"], new() { ["Desk lamp"] = 2 }, null)));

    [Fact]
    public void A_list_from_a_query_and_an_object_without_a_name_become_json()
    {
        Shown.Is("""[2, 4]""", JsonView.From(new[] { 1, 2 }.Select(n => n * 2)));
        Shown.Is("""
            {
              "name": "Ann",
              "age": 34
            }
            """, JsonView.From((object)new { Name = "Ann", Age = 34 }));
        Shown.Is("null", JsonView.From((Point?)null));
    }

    [Fact]
    public void An_object_in_itself_ends_with_null()
    {
        var folder = new Folder("src");
        folder.Inside = folder;
        Shown.Is("""
            {
              "name": "src",
              "inside": null
            }
            """, JsonView.From(folder));
    }

    [Fact]
    public void Own_options_decide_how_an_object_is_written()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper };
        Assert.Equal("{\n  \"DAY_OF_WEEK\": 6\n}\n", UI.Capture(() => UI.Json(new { DayOfWeek = DayOfWeek.Saturday }, options)));
        Assert.Equal("{\n  \"X\": 1,\n  \"Y\": 2\n}\n", UI.Capture(() => UI.Json(new Point(1, 2), PointJson.Default.Point)));
    }

    [Fact]
    public void Another_program_can_read_an_object_from_a_pipe()
    {
        var payment = new Payment(7, PayState.Open, (1, 2), new DateOnly(2026, 3, 14), [string.Join(" ", Enumerable.Repeat("a long text", 40))], [], "\"\\\n");
        string piped = UI.Capture(() => UI.Json(payment));
        using JsonDocument read = JsonDocument.Parse(piped);
        Assert.Equal((payment.Tags[0], payment.Note), (read.RootElement.GetProperty("tags")[0].GetString(), read.RootElement.GetProperty("note").GetString()));
    }

    [Fact]
    public void A_text_is_read_as_json_and_not_written_as_a_value() =>
        Assert.Equal("[1]\n", UI.Capture(() => UI.Json("[1]")));

    [Fact]
    public void An_object_that_json_does_not_know_says_so_and_nothing_is_written()
    {
        string? why = null;
        Assert.Equal("", UI.Capture(() => why = Assert.Throws<NotSupportedException>(() => UI.Json(new { Kind = typeof(int) })).Message));
        Assert.Contains("$.Kind", why, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Very_deep_json_stays_inside_of_the_window()
    {
        string deep = string.Concat(Enumerable.Repeat("{\"a\":", 150)) + "1" + new string('}', 150);
        JsonView view = JsonView.From(deep);
        Assert.True(view.Measure(40).Width <= 40);
        Assert.Contains("1", Shown.Text(view, 40));
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<JsonStyle>(typeof(JsonStyles), style => JsonView.From(Json).Style(style));
}
