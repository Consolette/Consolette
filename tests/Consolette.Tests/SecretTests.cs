namespace Consolette.Tests;

/// <summary>A value of <c>.AskSecret()</c> is never written: no error, no help, no Tab, no history and no question shows it.</summary>
public class SecretTests
{
    private const string Secret = "hunter2";

    private enum Level
    {
        Low,
        High,
    }

    /// <summary>A text without the breaks of long lines.</summary>
    private static string Flat(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static UiCommand Program(string name = "login") => UI.App(name, "Signs in");

    private static UiCommandBase Checked() => Program().Option<string>("token|t", "Access token").FromEnvironment("UI_SECRET_TEST").Check(t => t.Length >= 20, "must have 20 letters").AskSecret().Do(_ => { });

    /// <summary>Every rule that a secret can break, and the word that breaks it.</summary>
    public static TheoryData<string, UiCommandBase, string> Broken => new()
    {
        { "--token must have 20 letters.", Checked(), $"--token {Secret}" },
        { "--token must have 20 letters.", Checked(), $"-t{Secret}" },
        { "--pin needs a whole number.", Program().Option<int>("pin", "Pin").AskSecret().Do(_ => { }), $"--pin {Secret}" },
        { "--pin must be from 1 to 9.", Program().Option<int>("pin", "Pin").Range(1, 9).AskSecret().Do(_ => { }), "--pin 4711" },
        { "--key is not correct.", Program().Option<string>("key", "Key").OneOf("first-key", "second-key").AskSecret().Do(_ => { }), $"--key {Secret}" },
        { "--level is not correct.", Program().Option<Level>("level", "Level").AskSecret().Do(_ => { }), $"--level {Secret}" },
        { "--key is not correct.", Program().Option<Version>("key", "Key").ParseWith(word => throw new FormatException($"{word} is bad")).AskSecret().Do(_ => { }), $"--key {Secret}" },
        { "--key is not correct.", Program().Option<Version>("key", "Key").ParseWith(word => throw new IOException($"{word} is bad")).AskSecret().Do(_ => { }), $"--key {Secret}" },
        { "--key must be large.", Program().Option<string>("key", "Key").Check(word => int.Parse(word) > 5, "must be large").AskSecret().Do(_ => { }), $"--key {Secret}" },
        { "The key is wrong.", Program().Option<string>("key", "Key").AskSecret().Need(word => int.Parse(word) > 5, "The key is wrong.").Do(_ => { }), $"--key {Secret}" },
        { "--file: there is no file.", Program().Option<string>("file", "Key file").File(exists: true).AskSecret().Do(_ => { }), $"--file {Secret}" },
        { "--keys needs a name and a value: name=value.", Program().Pairs("keys", "Keys").AskSecret().Do(_ => { }), $"--keys {Secret}" },
        { "<token> must have 20 letters.", Program().Argument<string>("token", "Token").Check(t => t.Length >= 20, "must have 20 letters").AskSecret().Do(_ => { }), Secret },
        { "There is one word too many.", Checked(), $"--token abc {Secret}" },
        { "There is one word too many.", Program().Argument<string>("token", "Token").AskSecret().Do(_ => { }), $"my {Secret}" },
        { "--token needs a value: --token <text>", Checked(), $"--token{Secret}" },
        { "\"login\" has no option --tokn. Did you mean --token?", Checked(), $"--tokn={Secret}" },
        { "\"login\" has no option --tokn. Did you mean --token?", Checked(), $"--tokn {Secret}" },
        { "\"login\" has no option -x.", Checked(), $"-x{Secret}" },
    };

    [Fact]
    public void A_short_secret_behind_the_name_is_not_shown()
    {
        UiAppResult result = Checked().Test("--token42");
        Assert.DoesNotContain("42", result.Errors);
        Assert.Contains("\"login\" has no option --token…. Did you mean --token?", Flat(result.Errors));
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void An_error_says_what_is_wrong_without_the_secret(string message, UiCommandBase app, string line)
    {
        UiAppResult result = app.Test(line);
        string text = Flat(result.Errors);
        Assert.Equal(2, result.ExitCode);
        Assert.Contains(message, text);
        Assert.DoesNotContain(Secret, text);
        Assert.DoesNotContain("4711", text);
        Assert.DoesNotContain("first-key", text);
        Assert.DoesNotContain("Possible", text);
    }

    [Fact]
    public void A_secret_of_the_environment_is_not_shown_but_its_variable_is()
    {
        Environment.SetEnvironmentVariable("UI_SECRET_TEST", Secret);
        try
        {
            string text = Flat(Checked().Test("").Errors);
            Assert.Contains("--token must have 20 letters. It comes from the variable UI_SECRET_TEST.", text);
            Assert.DoesNotContain(Secret, text);
        }
        finally
        {
            Environment.SetEnvironmentVariable("UI_SECRET_TEST", null);
        }
    }

    [Fact]
    public void The_error_of_another_value_names_its_variable_too()
    {
        Environment.SetEnvironmentVariable("UI_PORT_TEST", "many");
        try
        {
            UiCommandBase app = Program().Option("port", "The port", 80).FromEnvironment("UI_PORT_TEST").Do(_ => { });
            Assert.Contains("--port needs a whole number, not \"many\". It comes from the variable UI_PORT_TEST.", Flat(app.Test("").Errors));
            Assert.DoesNotContain("variable", app.Test("--port x").Errors);
        }
        finally
        {
            Environment.SetEnvironmentVariable("UI_PORT_TEST", null);
        }
    }

    [Fact]
    public void The_help_and_Tab_do_not_show_a_secret()
    {
        UiCommandBase app = Program().Option("token", "Access token", Secret).AskSecret()
            .Option<string>("key", "Key").OneOf(Secret, "other").AskSecret()
            .Argument<string>("word", "Word").Suggest(() => [Secret]).AskSecret()
            .Do((_, _, _) => { });
        string help = app.Test("--help").Output;
        Assert.Contains("--token <text>", help);
        Assert.Contains("--key <text>", help);
        Assert.DoesNotContain(Secret, help);
        Assert.DoesNotContain("without it", help);
        Assert.DoesNotContain(Secret, app.Test(["[complete]", "zsh", "login", "--key", ""]).Output);
        Assert.DoesNotContain(Secret, app.Test(["[complete]", "zsh", "login", ""]).Output);
    }

    [Fact]
    public void A_question_never_shows_it_also_when_it_breaks_a_rule()
    {
        string? got = null;
        UiCommandBase app = Program()
            .Option<string>("token", "Access token").Check(t => t.Length >= 8, "must have 8 letters").AskSecret()
            .Option<string>("key", "Which key").OneOf(Secret, "other").AskSecret()
            .Option("pin", "Pin", 4711).AskSecret()
            .Do((token, key, pin) => got = $"{token} {key} {pin}");
        Recording screen = UI.Test(() => app.Run([]), keys => keys
            .See("Access token").Type(Secret).Enter().See("Must have 8 letters").Look(window => Assert.False(window.Contains(Secret))).Type("2").Enter()
            .See("Which key").Look(window => Assert.False(window.Contains(Secret))).Type("no").Enter().See("Is not correct").Backspace(2).Type(Secret).Enter()
            .See("Pin").Look(window => Assert.False(window.Contains("4711"))).Enter());
        Assert.Equal($"{Secret}2 {Secret} 4711", got);
        Assert.DoesNotContain(Secret, screen.Text);
        Assert.DoesNotContain("4711", screen.Text);
    }

    private static UiCommandBase Shop() => UI.App("shop", "Manages a small shop")
        .Command("login", "Signs in", c => c.Option<string>("token|t", "Token").AskSecret().Flag("fast|f", "Fast").Do((_, _) => { }))
        .Command("unlock", "Opens the box", c => c.Argument<string>("code", "Code").AskSecret().Do(_ => { }))
        .Command("add", "Adds an item", c => c.Argument<string>("name", "Its name").Option("times|t", "How often", 1).Do((_, _) => { }))
        .Shell("shop> ");

    [Theory]
    [InlineData("login --token hunter2", true)]
    [InlineData("login -t hunter2", true)]
    [InlineData("login -thunter2", true)]
    [InlineData("login -ft hunter2", true)]
    [InlineData("login --fsat --token hunter2", true)]
    [InlineData("login --fsat -t hunter2", true)]
    [InlineData("login -x -thunter2", true)]
    [InlineData("login -xthunter2", true)]
    [InlineData("login --tokn hunter2", true)]
    [InlineData("login --tokenhunter2", true)]
    [InlineData("login hunter2", true)]
    [InlineData("logn -t hunter2", true)]
    [InlineData("add --tken hunter2 pear", false)] // "add" has no secret, and nothing here looks like one
    [InlineData("add pear -x -t hunter2", true)]
    [InlineData("add pear --token hunter2", true)]
    [InlineData("unlock hunter2", true)]
    [InlineData("unlok hunter2", true)]
    [InlineData("# login -t hunter2", true)]
    [InlineData("add pear", false)]
    [InlineData("add pear -t 5", false)]
    [InlineData("add pear --colr red", false)]
    [InlineData("add one two", false)]
    [InlineData("lst", false)]
    [InlineData("login --fast", false)]
    public void A_line_with_a_secret_is_not_in_the_history(string line, bool secret) =>
        Assert.Equal(secret, new CommandSuggestions(Shop().Definition).HasSecret(line));

    [Theory]
    [InlineData("ad pear", false)] // "add" was meant, and it has no secret
    [InlineData("xyz pear", false)]
    [InlineData("logn hunter2", true)]
    [InlineData("xyz -t hunter2", true)]
    [InlineData("xyz --token=hunter2", true)]
    public void A_wrong_name_of_a_command_stays_when_no_secret_can_be_behind_it(string line, bool secret)
    {
        UiCommandBase app = UI.App("shop", "Manages a small shop")
            .Command("login", "Signs in", c => c.Option<string>("token|t", "Token").AskSecret().Do(_ => { }))
            .Command("add", "Adds an item", c => c.Argument<string>("name", "Its name").Do(_ => { }))
            .Shell("shop> ");
        Assert.Equal(secret, new CommandSuggestions(app.Definition).HasSecret(line));
    }
}
