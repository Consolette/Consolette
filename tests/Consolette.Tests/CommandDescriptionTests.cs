using System.Text.Json;

namespace Consolette.Tests;

/// <summary><c>--help --json</c>: what a program can do, for other programs and for agents.</summary>
public class CommandDescriptionTests
{
    private static UiCommandBase Shop() => UI.App("shop", "Manages a small shop")
        .Version("1.2.3")
        .About($"Everything is kept in <b>one</> file.")
        .Json()
        .Command("add|new", "Adds an item", c => c
            .Argument<string>("name", "Name of the item")
            .Option("count|n", "How many", 1).Range(1, 100)
            .Flag("force|f", "Also when it exists")
            .Example("shop add \"Red apples\"", "A name with spaces needs quotes")
            .ExitCode(3, "The shop is closed")
            .Do((name, count, force) => UI.Ok(name)))
        .Command("remote", "Works with other shops", r => r
            .Command("list", "Shows them", l => l.Do(() => UI.Say("london"))))
        .Command("secret", "Nobody sees it", c => c.HideCommand().Do(() => { }));

    private static void Is(string json, UiCommandBase app, string line)
    {
        UiAppResult result = app.Test(line);
        Assert.Equal(json.ReplaceLineEndings("\n"), result.Output);
        Assert.Equal(("", 0), (result.Errors, result.ExitCode));
        using (JsonDocument.Parse(json)) { }
    }

    [Fact]
    public void The_whole_program_with_a_line_for_every_command()
    {
        const string Json = """
            {"name":"shop","description":"Manages a small shop","about":"Everything is kept in one file.","version":"1.2.3","usage":"shop <command> [options]","options":[{"name":"--json","description":"Write the data as JSON","type":"boolean"}],"commands":[
             {"name":"add","aliases":["new"],"description":"Adds an item","usage":"shop add <name> [options]","arguments":[{"name":"name","description":"Name of the item","type":"string","required":true}],"options":[{"name":"--count","aliases":["-n"],"description":"How many","type":"integer","minimum":1,"maximum":100,"default":1},{"name":"--force","aliases":["-f"],"description":"Also when it exists","type":"boolean"}],"examples":[{"command":"shop add \"Red apples\"","description":"A name with spaces needs quotes"}],"exitCodes":[{"code":2,"description":"The command is wrong or incomplete"},{"code":3,"description":"The shop is closed"}]},
             {"name":"remote","description":"Works with other shops","usage":"shop remote <command> [options]","commands":[
             {"name":"list","description":"Shows them","usage":"shop remote list [options]"}]}]}
            """;
        Is(Json, Shop(), "--help --json");
        Is(Json, Shop(), "help --json");
        Is(Json, Shop(), "--json -h");
    }

    [Fact]
    public void One_command_has_the_options_of_all_commands_too() => Is(
        """{"name":"list","description":"Shows them","usage":"shop remote list [options]","sharedOptions":[{"name":"--json","description":"Write the data as JSON","type":"boolean"}]}""",
        Shop(), "remote list --help --json");

    [Fact]
    public void A_program_without_commands() => Is(
        """{"name":"hello","description":"Says hello","version":"2.0","usage":"hello <name> [options]","arguments":[{"name":"name","description":"Who","type":"string","required":true}],"options":[{"name":"--json","description":"Write the data as JSON","type":"boolean"}]}""",
        UI.App("hello", "Says hello").Version("2.0").Json().Argument<string>("name", "Who").Do(name => UI.Say(name)), "--help --json");

    [Fact]
    public void Options_of_a_group_stand_with_the_others()
    {
        string json = UI.App("a", "A").Json()
            .Command("ping", "Asks", c => c.Group("Server", g => g.Option("host", "Its name", "localhost").Option("port", "Its port", 443).As((host, port) => (host, port))).Flag("fast", "F").Do((server, fast) => { }))
            .Test("ping --help --json").Output;
        using JsonDocument all = JsonDocument.Parse(json);
        Assert.Equal(["--host", "--port", "--fast"], all.RootElement.GetProperty("options").EnumerateArray().Select(option => option.GetProperty("name").GetString()));
    }

    [Fact]
    public void Without_the_option_the_page_is_for_people()
    {
        string page = Shop().Test("--help").Output;
        Assert.StartsWith("shop  Manages a small shop\n", page);
        Assert.Equal(Shop().Help().ToText().TrimEnd(), page);
        Assert.Contains("Adds an item", Shop().Test("add --help").Output);
    }

    [Fact]
    public void The_help_of_a_program_can_be_printed_as_data_too()
    {
        UiCommandBase shop = Shop();
        UiAppResult result = UI.App("other", "Other").Json().Do(() => shop.Help().Print()).Test("--json");
        Assert.StartsWith("{\"name\":\"shop\",", result.Output);
    }

    /// <summary>The object of the only option or argument.</summary>
    private static string Of(Func<UiCommand, UiCommandBase> add)
    {
        UiCommandBase? built = null;
        UI.App("a", "A").Json().Command("b", "B", c => built = add(c));
        string json = UI.App("a", "A").Json().Command("b", "B", c => add(c)).Test("b --help --json").Output;
        using JsonDocument all = JsonDocument.Parse(json);
        JsonElement list = all.RootElement.TryGetProperty("options", out JsonElement options) ? options : all.RootElement.GetProperty("arguments");
        Assert.NotNull(built);
        return Assert.Single(list.EnumerateArray().ToList()).GetRawText();
    }

    private enum Size
    {
        Small,
        ExtraLarge,
    }

    [Fact]
    public void Every_kind_of_value()
    {
        Assert.Equal("""{"name":"-x","description":"X","type":"string","required":true}""", Of(c => c.Option<string>("x", "X")));
        Assert.Equal("""{"name":"--name","aliases":["--called","-n"],"description":"N","type":"string","default":"Ann"}""", Of(c => c.Option("name|called|n", "N", "Ann")));
        Assert.Equal("""{"name":"--size","description":"S","type":"number","default":1.5}""", Of(c => c.Option("size", "S", 1.5)));
        Assert.Equal("""{"name":"--size","description":"S","type":"number","minimum":0.5,"maximum":2,"required":true}""", Of(c => c.Option<decimal>("size", "S").Range(0.5m, 2)));
        Assert.Equal("""{"name":"--on","description":"O","type":"boolean","default":false}""", Of(c => c.Option("on", "O", false)));
        Assert.Equal("""{"name":"--size","description":"S","type":"string","enum":["small","extra-large"],"default":"extra-large"}""", Of(c => c.Option("size", "S", Size.ExtraLarge)));
        Assert.Equal("""{"name":"--size","description":"S","type":"string","enum":["small","extra-large"]}""", Of(c => c.Option<Size?>("size", "S", null)));
        Assert.Equal("""{"name":"--day","description":"D","type":"string","format":"date","value":"a date like 2027-03-31","required":true}""", Of(c => c.Option<DateOnly>("day", "D")));
        Assert.Equal("""{"name":"--at","description":"A","type":"string","format":"date-time","value":"a date like 2027-03-31","required":true}""", Of(c => c.Option<DateTime>("at", "A")));
        Assert.Equal("""{"name":"--at","description":"A","type":"string","default":"18:30","value":"a time like 18:30"}""", Of(c => c.Option("at", "A", new TimeOnly(18, 30))));
        Assert.Equal("""{"name":"--wait","description":"W","type":"string","default":"1h30m","value":"a duration like 90s, 5m or 1h30m, from 1m to 5h"}""",
            Of(c => c.Option("wait", "W", TimeSpan.FromMinutes(90)).Range(TimeSpan.FromMinutes(1), TimeSpan.FromHours(5))));
        Assert.Equal("""{"name":"--site","description":"S","type":"string","format":"uri","value":"an address like https://example.com","required":true}""", Of(c => c.Option<Uri>("site", "S")));
        Assert.Equal("""{"name":"--color","description":"C","type":"string","value":"a color like orange or #ff8800","required":true}""", Of(c => c.Option<UiColor>("color", "C")));
        Assert.Equal("""{"name":"file","description":"F","type":"string","value":"file","required":true}""", Of(c => c.Argument<FileInfo>("file", "F")));
        Assert.Equal("""{"name":"path","description":"P","type":"string","value":"folder","required":true}""", Of(c => c.Argument<string>("path", "P").Folder()));
        Assert.Equal("""{"name":"--width","description":"W","type":"integer","value":"columns","required":true}""", Of(c => c.Option<int>("width", "W").Called("columns")));
        Assert.Equal("""{"name":"--letter","description":"L","type":"string","value":"one letter, from a to f","required":true}""", Of(c => c.Option<char>("letter", "L").Range('a', 'f')));
    }

    [Fact]
    public void Words_that_are_allowed_and_words_that_are_only_offered()
    {
        Assert.Equal("""{"name":"--port","description":"P","type":"integer","enum":[80,443],"default":80}""", Of(c => c.Option("port", "P", 80).OneOf("80", "443")));
        Assert.Equal("""{"name":"--size","description":"S","type":"string","enum":["small","large"],"default":"1"}""",
            Of(c => c.Option("size", "S", 1).OneOf(new Dictionary<string, int> { ["small"] = 1, ["large"] = 5 })));
        Assert.Equal("""{"name":"--town","description":"T","type":"string","examples":["London","Leeds"],"required":true}""", Of(c => c.Option<string>("town", "T").Suggest(() => ["London", "Leeds"])));
        Assert.Equal("""{"name":"--town","description":"T","type":"string","required":true}""", Of(c => c.Option<string>("town", "T").OneOf(() => throw new InvalidOperationException("no network"))));
    }

    [Fact]
    public void Several_values()
    {
        Assert.Equal("""{"name":"names","description":"N","type":"array","items":{"type":"string"},"minItems":2,"required":true}""", Of(c => c.Arguments<string>("names", "N", 2)));
        Assert.Equal("""{"name":"--port","description":"P","type":"array","items":{"type":"integer","minimum":1,"maximum":9},"repeated":true}""", Of(c => c.Options<int>("port", "P").Range([1], [9])));
        Assert.Equal("""{"name":"--set","description":"S","type":"object","additionalProperties":{"type":"string"},"value":"name=value","repeated":true}""", Of(c => c.Pairs("set", "S")));
        Assert.Equal("""{"name":"command","description":"C","type":"array","items":{"type":"string"},"after":"--"}""", Of(c => c.Rest("command", "C")));
    }

    [Fact]
    public void Switches()
    {
        Assert.Equal("""{"name":"--force","aliases":["-f"],"description":"F","type":"boolean"}""", Of(c => c.Flag("force|f", "F")));
        Assert.Equal("""{"name":"-v","description":"More","type":"boolean","repeated":true}""", Of(c => c.Count("v", "More"))); // -vvv takes no number
        Assert.Equal("""{"name":"--color","description":"No colors","type":"boolean","default":true,"off":"--no-color"}""", Of(c => c.Flag("color", "No colors", true)));
        Assert.Equal("""{"name":"--port","description":"P","type":"integer","required":true,"valueOptional":true}""", Of(c => c.Option<int>("port", "P").Alone(80)));
    }

    private sealed record Weight(double Kilos);

    [Fact]
    public void Own_kinds_of_values()
    {
        // Only the program knows how such a word is written, so it is a text, and the program says what it takes.
        Assert.Equal("""{"name":"--weight","description":"W","type":"string","value":"kilos","required":true}""",
            Of(c => c.Option<Weight>("weight", "W").ParseWith(text => new Weight(double.Parse(text, System.Globalization.CultureInfo.InvariantCulture))).Called("kilos")));
        Assert.Equal("""{"name":"--count","description":"C","type":"string","default":"12"}""", Of(c => c.Option("count", "C", 12).ParseWith(text => text == "dozen" ? 12 : int.Parse(text, System.Globalization.CultureInfo.InvariantCulture))));
        try
        {
            UI.Values.For<Weight>().Show(w => $"{w.Kilos} kg").Read(text => new Weight(text.Length)).Wanted("a weight like 5 kg");
            Assert.Equal("""{"name":"--weight","description":"W","type":"string","default":"5 kg","value":"a weight like 5 kg"}""", Of(c => c.Option("weight", "W", new Weight(5))));
        }
        finally
        {
            UI.Values.Forget<Weight>();
        }
    }

    [Fact]
    public void A_secret_says_only_that_it_is_one()
    {
        string json = Of(c => c.Option("token", "The key", "abc123").FromEnvironment("SHOP_TOKEN").AskSecret());
        Assert.Equal("""{"name":"--token","description":"The key","type":"string","environmentVariable":"SHOP_TOKEN","secret":true}""", json);
        Assert.Contains("\"required\":true", Of(c => c.Option<string>("name", "Name").Ask()));
    }

    [Fact]
    public void What_is_hidden_is_not_there()
    {
        string json = UI.App("a", "A").Json().Command("b", "B", c => c.Option("x", "X", 1).Hidden().Argument<int>("y", "Y").Do((x, y) => { })).Test("--help --json").Output;
        Assert.DoesNotContain("--x", json);
        Assert.Contains("\"y\"", json);
    }
}
