namespace Consolette.Tests;

/// <summary>Options with several values and own parsers, values from the environment, and rules of commands above others.</summary>
public class AppValueTests
{
    private static string Got(Func<UiCommand, List<string>, UiCommandBase> build, string line)
    {
        var got = new List<string>();
        UiAppResult result = build(UI.App("t", "Test"), got).Test(line);
        return result.ExitCode == 0 ? string.Join(" ", got) : $"{result.ExitCode}: {result.Errors.Split('\n')[0]}";
    }

    [Theory]
    [InlineData("--add 1.2 --add 3.4", "1.2 3.4")]
    [InlineData("", "")]
    [InlineData("--add x", "2: ✗ --add cannot be \"x\": Version string portion was too short or too long.")]
    public void Every_word_of_a_list_goes_through_the_own_parser(string line, string expected) => Assert.Equal(expected, Got((app, got) =>
        app.Options<Version>("add", "Versions").ParseWith(word => [Version.Parse(word)]).Do(all => got.AddRange(all.Select(v => v.ToString()))), line));

    [Fact]
    public void One_word_can_give_several_values_of_a_list()
    {
        Assert.Equal("a b c", Got((app, got) => app.Options<string>("tag", "Tags").ParseWith(word => word.Split(',')).Do(got.AddRange), "--tag a,b --tag c"));
        Assert.Equal("26 255", Got((app, got) => app.Arguments<int>("numbers", "Numbers").ParseWith(word => [Convert.ToInt32(word, 16)]).Do(all => got.AddRange(all.Select(n => $"{n}"))), "1a ff"));
    }

    [Fact]
    public void Names_stand_for_the_values_of_a_list()
    {
        static UiCommandBase App(UiCommand app, List<string> got) => app.Options<Version>("use", "Versions")
            .OneOf([KeyValuePair.Create("old", new[] { new Version(1, 0) }), KeyValuePair.Create("new", new[] { new Version(2, 0), new Version(2, 1) })])
            .Do(all => got.AddRange(all.Select(v => v.ToString())));

        Assert.Equal("2.0 2.1 1.0", Got(App, "--use new --use old"));
        Assert.StartsWith("2: ✗ --use cannot be \"nwe\". Did you mean new?", Got(App, "--use nwe"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--size 3 --size 5", "3 5")]
    [InlineData("--size 3 --size 9", "2: ✗ --size must be from 1 to 5, not \"3, 9\".")]
    [InlineData("", "")]
    public void Between_looks_at_every_value_of_a_list(string line, string expected) => Assert.Equal(expected, Got((app, got) =>
        app.Options<int>("size", "Sizes").Range([1], [5]).Do(all => got.AddRange(all.Select(n => $"{n}"))), line));

    [Fact]
    public void Pairs_can_have_an_own_parser() => Assert.Equal("a=1 b=2", Got((app, got) =>
        app.Pairs("set", "Settings").ParseWith(word => new Dictionary<string, string> { [word[..1]] = word[1..] }).Do(all => got.AddRange(all.Select(p => $"{p.Key}={p.Value}"))), "--set a1 --set b2"));

    [Theory]
    [InlineData("0", "0")]
    [InlineData("false", "0")]
    [InlineData("no", "0")]
    [InlineData("3", "3")]
    [InlineData("yes", "1")]
    [InlineData("true", "1")]
    [InlineData("", "0")]
    [InlineData("-1", "2: ✗ --verbose needs a whole number, not \"-1\". It comes from the variable")]
    [InlineData("loud", "2: ✗ --verbose needs a whole number, not \"loud\". It comes from the variable")]
    public void A_count_from_the_environment_is_its_number(string value, string expected)
    {
        const string Variable = "UI_TEST_VERBOSE";
        Environment.SetEnvironmentVariable(Variable, value);
        try
        {
            static UiCommandBase App(UiCommand app, List<string> got) => app.Count("verbose|v", "More").FromEnvironment(Variable).Do(n => got.Add($"{n}"));
            Assert.Equal(expected, Got(App, ""));
            Assert.Equal("2", Got(App, "-vv")); // the command line wins
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, null);
        }
    }

    [Fact]
    public void A_rule_for_an_argument_does_not_count_for_the_commands_below()
    {
        static UiCommandBase App(UiCommand app, List<string> got) => app
            .Option("host", "Where", "localhost").Need(host => host.Length < 12, "The name of the host is too long.")
            .Argument<string>("file", "Which").Need((_, file) => file.EndsWith(".txt", StringComparison.Ordinal), "The file must be a text.")
            .Do((_, file) => got.Add(file))
            .Command("list", "Shows them", c => c.Do(() => got.Add("all")));

        Assert.Equal("all", Got(App, "list"));
        Assert.Equal("a.txt", Got(App, "a.txt"));
        Assert.Equal("2: ✗ The file must be a text.", Got(App, "a.png"));
        Assert.Equal("2: ✗ The name of the host is too long.", Got(App, "list --host a-very-long-name")); // options work everywhere
    }

    [Theory]
    [InlineData("shop open a:", "", "")] // the word is there: nothing is left to add
    [InlineData("shop open a:", "b:c", "")]
    [InlineData("shop open :", ":smile:", ":smile:")]
    public void Bash_can_complete_words_with_colons(string line, string more, string expected)
    {
        Environment.SetEnvironmentVariable("UI_COMPLETE", line);
        Environment.SetEnvironmentVariable("UI_BREAKS", line.EndsWith(" :", StringComparison.Ordinal) ? " \t\n" : " \t\n=:");
        try
        {
            UiAppResult result = UI.App("shop", "Test").Command("open", "Opens", c => c.Argument<string>("name", "Which").Suggest(() => ["a:", more]).Do(_ => { }))
                .Test(["[complete]", "bash"]);
            Assert.Equal("", result.Errors);
            Assert.Equal(expected, result.Output.TrimEnd('\t'));
        }
        finally
        {
            Environment.SetEnvironmentVariable("UI_COMPLETE", null);
            Environment.SetEnvironmentVariable("UI_BREAKS", null);
        }
    }
}
