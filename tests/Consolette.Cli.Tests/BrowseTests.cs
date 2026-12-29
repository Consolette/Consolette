namespace Consolette.Cli.Tests;

/// <summary><c>cui json --browse</c> and <c>cui tree --browse</c>: the user moves through the levels, and a pipe gets what it always got.</summary>
public class BrowseTests
{
    private const string Json = """{"id": 7, "customer": {"name": "Ann", "city": "London"}, "tags": ["new", "paid"]}""";

    [Fact]
    public void Json_opens_and_closes() => Cui.File(Json, file => Cui.Ask(keys => keys
        .See("\"city\": \"London\"").Down(2).Left().See("▸ \"customer\": { … 2 }").Look(w => Assert.DoesNotContain("London", w.Text))
        .Type("+").See("London").Type("q"), "json", file, "--browse"));

    [Fact]
    public void Levels_that_depth_leaves_out_are_there_after_a_key() => Cui.File(Json, file => Cui.Ask(keys => keys
        .See("▸ \"customer\": { … 2 }").Down(2).Right().See("London").Escape(), "json", file, "--depth", "1", "--browse"));

    [Fact]
    public void A_tree_opens_and_closes() => Assert.Equal((0, ""), Cui.Ask(keys => keys
        .See("▾ src").See("a.cs").Left().See("▸ src  … 2").Type("q"), "tree", "src/a.cs", "src/b.cs", "--title", "Files", "--browse"));

    [Fact]
    public void A_pipe_gets_the_same_with_and_without_it()
    {
        Assert.Equal(Cui.Run("tree", "src/a.cs", "src/b.cs"), Cui.Run("tree", "src/a.cs", "src/b.cs", "--browse"));
        Cui.File(Json, file =>
        {
            Assert.Equal(Cui.Run("json", file), Cui.Run("json", file, "--browse"));
            Assert.Equal(Cui.Run("json", file, "--style", "Tree", "--width", "30"), Cui.Run("json", file, "--style", "Tree", "--width", "30", "--browse"));
            return 0;
        });
    }
}
