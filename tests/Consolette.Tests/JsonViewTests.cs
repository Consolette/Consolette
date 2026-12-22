using System.Text.Json;
using System.Text.Json.Serialization;

namespace Consolette.Tests;

public partial class JsonViewTests
{
    private const string Json = """{"id":7,"name":"Ann","tags":["a","b"],"address":{"city":"London","zip":null},"none":[]}""";

    internal sealed record Point(int X, int Y);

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
