namespace Consolette.Tests;

/// <summary>What bash gets for the Tab key. It puts the answer on the line as it is, so every special sign needs its quotes.</summary>
public class BashCompletionTests
{
    private const string Breaks = " \t\n\"'><=;|&(:";

    private static UiCommandBase Shop(params string[] names) => UI.App("shop", "Test")
        .Command("name", "A name", c => c.Argument<string>("name", "Which").Suggest(() => names).Do(_ => { }))
        .Command("open", "A folder", c => c.Argument<string>("folder", "Which").Folder().Do(_ => { }))
        .Command("style", "A look", c => c.Option<string>("look", "Which").Suggest(() => names).Do(_ => { }));

    private static string Tab(UiCommandBase app, string line) =>
        CommandCompletion.Answer(app.Definition, ["[complete]", "bash"], name => name == "UI_COMPLETE" ? line : name == "UI_BREAKS" ? Breaks : null).TrimEnd('\n').Replace('\n', '|');

    [Theory]
    [InlineData("shop name Blu", @"Blue\ cheese")]
    [InlineData("shop name \"Blu", "Blue cheese")] // bash keeps the quote and closes it
    [InlineData("shop name 'Blu", "Blue cheese")]
    [InlineData("shop name \"Blue ch", "Blue cheese")]
    [InlineData(@"shop name Blue\ ch", @"Blue\ cheese")]
    [InlineData("shop style --look=Blu", @"Blue\ cheese")]
    [InlineData("shop style --look=\"Blu", "Blue cheese")]
    [InlineData("shop style \"--look=Blu", "--look=Blue cheese")]
    [InlineData("shop name It", """It\'s\ \$5\ \"now\"\!""")]
    [InlineData("shop name \"It", """It's \$5 \"now\"!""")]
    [InlineData("shop name 'It", """It'\''s $5 "now"!""")]
    [InlineData("shop name db:o", "one")]
    [InlineData("shop name \"db:o", "db:one")] // inside of quotes ":" ends no word
    [InlineData("shop name 語", @"語\ x")]
    public void The_answer_has_the_quotes_that_the_line_needs(string line, string expected) =>
        Assert.Equal(expected, Tab(Shop("Blue cheese", "Brie", "It's $5 \"now\"!", "db:one", "語 x"), line));

    [Fact]
    public void Folders_are_found_also_below_the_home_folder_and_with_spaces()
    {
        if (OperatingSystem.IsWindows()) return; // bash on Windows writes folders in its own way, "C:" and "\" have a meaning of their own there
        string folder = Directory.CreateTempSubdirectory("consolette-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "my pictures"));
            File.WriteAllText(Path.Combine(folder, "my notes"), "");
            Assert.Equal($@"{folder}/my\ pictures/", Tab(Shop(), $"shop open {folder}/m"));
            Assert.Equal($"{folder}/my pictures/", Tab(Shop(), $"shop open \"{folder}/m"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? first = Directory.EnumerateDirectories(home).Select(path => Path.GetFileName(path)!).FirstOrDefault(name => name.All(char.IsAsciiLetter));
        if (first is not null) Assert.Contains($"~/{first}/", Tab(Shop(), $"shop open ~/{first}").Split('|'));
    }
}
