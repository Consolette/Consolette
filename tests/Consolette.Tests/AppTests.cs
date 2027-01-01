using Consolette;

namespace Consolette.Tests;

/// <summary>Programs with commands, arguments and options.</summary>
public class AppTests
{
    private enum Color
    {
        Red,
        DarkBlue,
    }

    private static UiCommand Shop(List<string> log) => UI.App("shop", "Manages a small shop")
        .Version("1.2.3")
        .Command("add|new", "Adds an item", c => c
            .Argument<string>("name", "Name of the item")
            .Option("count|n", "How many", 1).Range(1, 100)
            .Option("color", "The color", Color.Red)
            .Flag("force|f", "Also when it exists")
            .Do((name, count, color, force) => log.Add($"{name} {count} {color} {force}")))
        .Command("remote", "Works with other shops", c => c
            .Command("list", "Shows them", l => l.Do(() => UI.Say("london")))
            .Command("remove|rm", "Removes some", r => r.Arguments<string>("names", "Their names", 1).Do(names => names.Length)));

    /// <summary>The number of printed rows was the exit code, so <c>shop list && echo well</c> never came to the second part.</summary>
    [Fact]
    public void A_command_that_ends_with_printing_ends_well()
    {
        UiCommand app = UI.App("shop", "Manages a small shop")
            .Command("list", "Shows all items", c => c.Do(() => UI.Table(["Item", "Count"], [["Apple", 3], ["Pear", 12]])))
            .Command("tree", "Shows the files", c => c.Do(() => new Tree("src").Leaf("a.cs", "b.cs").Print()))
            .Command("names", "Shows the names", c => c.Do(() => UI.List("Ann", "Evan")));
        Assert.Equal([0, 0, 0], new[] { "list", "tree", "names" }.Select(name => app.Test(name).ExitCode));
        Assert.Equal("• Ann\n• Evan", app.Test("names").Output);
    }

    /// <summary>A number is the exit code of a command, so only a function whose answer is a number can give back one.</summary>
    [Fact]
    public void Nothing_that_prints_gives_back_a_number()
    {
        Assert.Equal([nameof(UI.Rate)], typeof(UI).GetMethods().Where(method => method.IsStatic && method.ReturnType == typeof(int)).Select(method => method.Name).Distinct());
        Assert.All(typeof(UI).Assembly.GetExportedTypes().SelectMany(type => type.GetMethods()).Where(method => method.Name == nameof(UiComponent.Print)),
            method => Assert.Equal(typeof(void), method.ReturnType));
    }

    private static string Added(string line)
    {
        var log = new List<string>();
        UiAppResult result = Shop(log).Test(line);
        return result.ExitCode == 0 ? string.Join(";", log) : $"{result.ExitCode}: {result.Errors.Split('\n')[0]}";
    }

    [Theory]
    [InlineData("add apple", "apple 1 Red False")]
    [InlineData("add apple --count 3", "apple 3 Red False")]
    [InlineData("add --count=3 apple -f", "apple 3 Red True")]
    [InlineData("add -n3 apple --color dark-blue", "apple 3 DarkBlue False")]
    [InlineData("add -fn 3 apple --color DarkBlue", "apple 3 DarkBlue True")]
    [InlineData("new 'red apple' --no-force", "red apple 1 Red False")]
    [InlineData("ADD -- --strange-name", "--strange-name 1 Red False")]
    [InlineData("add -5", "-5 1 Red False")]
    public void Values_come_typed(string line, string expected) => Assert.Equal(expected, Added(line));

    [Theory]
    [InlineData("add", "<name> is missing.")]
    [InlineData("add apple --count x", "--count needs a whole number, not \"x\".")]
    [InlineData("add apple --count 0", "--count must be from 1 to 100, not \"0\".")]
    [InlineData("add apple --count", "--count needs a value: --count <number>")]
    [InlineData("add apple --count --force", "--count needs a value: --count <number>")]
    [InlineData("add apple --cuont 3", "\"shop add\" has no option --cuont. Did you mean --count?")]
    [InlineData("add apple --color rde", "--color cannot be \"rde\". Did you mean red?")]
    [InlineData("add red apple", "\"apple\" is one word too many. A text with spaces needs quotes.")]
    [InlineData("ad apple", "\"shop\" has no command \"ad\". Did you mean shop add?")]
    [InlineData("remote", "\"shop remote\" needs a command.")]
    [InlineData("remote rm", "<names> is missing.")]
    public void Mistakes_are_explained_and_end_with_2(string line, string message)
    {
        UiAppResult result = Shop([]).Test(line);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Equal("✗ " + message, result.Errors.Split('\n')[0]);
        Assert.Contains("--help", result.Errors);
    }

    [Fact]
    public void Commands_in_commands()
    {
        Assert.Equal(new UiAppResult(0, "london", ""), Shop([]).Test("remote list"));
        Assert.Equal(2, Shop([]).Test("remote rm a b").ExitCode);
        Assert.Equal("1.2.3", Shop([]).Test("--version").Output);
    }

    [Fact]
    public void Help_shows_everything()
    {
        Assert.Equal("""
            shop  Manages a small shop

            Usage
              shop <command>

            Commands
              add, new  Adds an item
              remote    Works with other shops

            More about a command: shop add --help
            Tab completion: shop --completion zsh (bash, fish, powershell)
            """.ReplaceLineEndings("\n"), Shop([]).Test("").Output);
        string add = """
            shop add  Adds an item

            Usage
              shop add <name> [options]

            Arguments
              <name>  Name of the item

            Options
              -n, --count <number>         How many  (from 1 to 100)  (without it: 1)
                  --color <red|dark-blue>  The color  (without it: red)
              -f, --force                  Also when it exists
            """.ReplaceLineEndings("\n");
        Assert.Equal(add, Shop([]).Test("add --help").Output);
        Assert.Equal(add, Shop([]).Test("help add").Output);
        Assert.Equal(add, Shop([]).Test("add -h").Output);
    }

    /// <summary>Nobody has to try a value to learn from the error what it can be, and an AI agent has only this page.</summary>
    [Fact]
    public void The_help_says_what_a_value_can_be()
    {
        string help = UI.App("shop", "Manages a small shop")
            .Argument<DateOnly>("day", "When it comes")
            .Option<Color>("color|c", "Its color")
            .Option<int>("count", "How many").Range(1, 100)
            .Option<TimeSpan?>("wait", "How long", null).Range(TimeSpan.FromMinutes(1), TimeSpan.FromHours(5))
            .Option<DateOnly?>("until", "The last day", null)
            .Option<TimeOnly>("at", "The hour").Called("08:30") // the author shows it, so another example is too much
            .Option<TimeOnly>("closes", "The hour", new TimeOnly(18, 0)) // and here the default does it
            .Option<Uri?>("site", "Its page", null)
            .Do((_, _, _, _, _, _, _, _) => { }).Test("--help").Output;
        Assert.Equal("""
            shop  Manages a small shop

            Usage
              shop <day> --color <red|dark-blue> --count <number> --at <08:30> [options]

            Arguments
              <day>  When it comes  (a date like 2027-03-31)

            Options
              -c, --color <red|dark-blue>  Its color  (needed)
                  --count <number>         How many  (from 1 to 100)  (needed)
                  --wait <duration>        How long  (from 1m to 5h)
                  --until <date>           The last day  (a date like 2027-03-31)
                  --at <08:30>             The hour  (needed)
                  --closes <time>          The hour  (without it: 18:00)
                  --site <address>         Its page  (an address like https://example.com)

            Tab completion: shop --completion zsh (bash, fish, powershell)
            """.ReplaceLineEndings("\n"), help);
    }

    /// <summary>A wrong call ends with 2, also in a command that names only its own codes.</summary>
    [Fact]
    public void The_exit_codes_of_a_command_are_complete()
    {
        static string Codes(Func<UiCommand, UiCommand> add) =>
            UI.App("a", "A").Command("b", "B", c => add(c).Do(() => { })).Test("b --help").Output.Split("Exit codes\n") is [_, { } codes] ? codes : "";
        Assert.Equal("""
              0    All is well
              1    Nothing was found
              2    The command is wrong or incomplete
              130  Cancelled
            """.ReplaceLineEndings("\n"), Codes(c => c.ExitCode(0, "All is well").ExitCode(1, "Nothing was found").ExitCode(130, "Cancelled")));
        Assert.Equal("  1  Nothing was found\n  2  The command is wrong or incomplete", Codes(c => c.ExitCode(1, "Nothing was found")));
        Assert.Equal("  2  My own words\n  3  Closed", Codes(c => c.ExitCode(2, "My own words").ExitCode(3, "Closed")));
        Assert.Equal("", Codes(c => c)); // who names none has nothing to explain
    }

    [Fact]
    public void Every_program_says_how_Tab_completion_is_switched_on()
    {
        string line = "Tab completion: a --completion zsh (bash, fish, powershell)";
        Assert.EndsWith($"\n\n{line}", UI.App("a", "A").Do(() => { }).Test("--help").Output);
        UiCommand app = UI.App("a", "A").Command("x", "X", c => c.Do(() => { }));
        Assert.EndsWith($"\n\nMore about a command: a x --help\n{line}", app.Test("--help").Output);
        Assert.DoesNotContain(line, app.Test("x --help").Output);
        Assert.EndsWith($"\n{line}\nMany commands in a row: a", app.Shell("> ").Test("--help").Output);
    }

    [Fact]
    public void An_option_whose_type_can_be_null_may_be_left_out()
    {
        (DateOnly?, int?, DayOfWeek?)? got = null;
        UiCommandBase app = UI.App("t", "Test").Option<DateOnly?>("due|d", "The last day").Option<int?>("count", "How many").Range(1, 5).Option<DayOfWeek?>("day", "Day").Do((due, count, day) => got = (due, count, day));
        Assert.Equal(0, app.Test("").ExitCode);
        Assert.Equal((null, null, null), got);
        Assert.Equal(0, app.Test("--due 2027-03-31 --count 3 --day friday").ExitCode);
        Assert.Equal((new DateOnly(2027, 3, 31), 3, DayOfWeek.Friday), got);
        Assert.DoesNotContain("needed", app.Test("--help").Output);
        Assert.Contains("  t [options]\n", app.Test("--help").Output);
        Assert.Equal("✗ --count must be from 1 to 5, not \"9\".", app.Test("--count 9").Errors.Split('\n')[0]);
        Assert.Equal("✗ --count <number> is missing.\nHelp: t --help", UI.App("t", "Test").Option<int>("count", "How many").Do(_ => { }).Test("").Errors); // int must be given
    }

    [Theory]
    [InlineData("--color", "✗ --color needs a value: --color <red|dark-blue>\nHelp: t --help")]
    [InlineData("--color red --day", "✗ --day needs a value: --day <text>\nPossible: sunday, monday, tuesday, wednesday, thursday, friday, saturday\nHelp: t --help")]
    [InlineData("--color red --name", "✗ --name needs a value: --name <text>\nHelp: t --help")]
    [InlineData("", "✗ --color <red|dark-blue> is missing.\nHelp: t --help")]
    public void A_missing_value_shows_the_words_that_are_possible(string line, string errors) =>
        Assert.Equal(errors, UI.App("t", "Test").Option<Color>("color", "The color").Option("day", "The day", DayOfWeek.Monday).Option("name", "The name", "").Do((_, _, _) => { }).Test(line).Errors);

    [Theory]
    [InlineData("Ann\n40\n", "✗ The answer \"40\" to \"Effort\" is not possible. Please type a number from 1 to 10")]
    [InlineData("Ann\n", "✗ \"Effort\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.")]
    public void An_answer_of_a_pipe_that_is_wrong_or_missing_is_one_line_and_the_code_2(string input, string errors)
    {
        UiAppResult result = null!;
        UiCommand app = UI.App("t", "Test").Do(() => new Form("New").Text("name", "Name").Number("effort", "Effort", x => x.Range(1, 10)).Ask());
        PipeTests.With(input, () => result = app.Test(""));
        Assert.Equal((2, errors), (result.ExitCode, result.Errors));
        // The program can still decide about it, and an error of its own code keeps the place in the code.
        PipeTests.With(input, () => result = app.OnError(e => e is InvalidOperationException ? 7 : null).Test(""));
        Assert.Equal(7, result.ExitCode);
        result = UI.App("t", "Test").Do(() => { throw new InvalidOperationException("My own"); }).Test("");
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("InvalidOperationException", result.Errors);
    }

    /// <summary>A script and an AI agent cannot type an answer, but they can write it into their next call.</summary>
    [Theory]
    [InlineData("remove apple", "✗ \"Really?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.\nPerhaps this answers it: --force, --no-careful, --quiet")]
    [InlineData("remove apple --force=no --quiet", "✗ \"Really?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.\nPerhaps this answers it: --no-careful")]
    [InlineData("remove apple --force=no --no-careful", "✗ \"Really?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.\nPerhaps this answers it: --quiet")]
    [InlineData("add", "✗ \"Its name?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.\nPerhaps this answers it: <name>, --color <red|dark-blue>, --quiet")]
    [InlineData("add --color red --quiet", "✗ \"Its name?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.\nPerhaps this answers it: <name>")]
    public void A_question_that_nobody_can_answer_names_the_options_that_can(string line, string errors)
    {
        UiAppResult result = null!;
        UiCommandBase app = UI.App("shop", "Manages a small shop").Json()
            .Flag("quiet|q", "Says less").Count("verbose|v", "Says more").Flag("secret", "Nobody sees it").Hidden()
            .Command("remove", "Takes an item away", c => c.Argument<string>("name", "Its name").Option("reason", "Why", "").Flag("force|f", "Does not ask").Flag("careful", "Asks twice", true)
                .Do((_, _, force, _) => force || UI.Confirm("Really?") ? 0 : 1))
            .Command("add", "Adds an item", c => c.Argument("name", "Its name", "").Option<Color?>("color", "Its color", null).Do((name, _) => UI.Say(name.Length > 0 ? name : UI.Ask("Its name?"))));
        PipeTests.With("", () => result = app.Test(line));
        Assert.Equal((2, "", errors), (result.ExitCode, result.Output, result.Errors));
    }

    /// <summary>Advice that is no help is not given: for a wrong answer, and when nothing is left that could answer.</summary>
    [Fact]
    public void Nothing_is_advised_when_nothing_can_answer()
    {
        UiAppResult result = null!;
        UiCommandBase app = UI.App("t", "Test").Option("count", "How many", 1).Do(_ => UI.Confirm("Really?") ? 0 : 1);
        PipeTests.With("", () => result = app.Test(""));
        Assert.Equal("✗ \"Really?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.", result.Errors);
        PipeTests.With("perhaps\n", () => result = UI.App("t", "Test").Flag("yes", "Does not ask").Do(_ => UI.Confirm("Really?") ? 0 : 1).Test(""));
        Assert.StartsWith("✗ The answer \"perhaps\" to \"Really?\" is not possible.", result.Errors);
        Assert.DoesNotContain("--yes", result.Errors);
    }

    /// <summary>A program does not ask for what it has: a default that says something, or a value of the environment.</summary>
    [Theory]
    [InlineData(null, "\nPerhaps this answers it: --port <number>, --colors <text>, --tag <text>, --token <text>, --town <text>")]
    [InlineData("", "\nPerhaps this answers it: --port <number>, --colors <text>, --tag <text>, --token <text>, --town <text>")]
    [InlineData("abc", "\nPerhaps this answers it: --port <number>, --colors <text>, --tag <text>, --town <text>")]
    public void A_value_that_is_there_already_is_no_advice(string? token, string advice)
    {
        const string Variable = "UI_TEST_TOKEN";
        UiAppResult result = null!;
        UiCommandBase app = UI.App("t", "Test").Argument("page", "The page", "https://example.com").Option("host", "Where", "localhost").Option("port", "0 is any", 0).Option("colors", "How many", "none")
            .Options<string>("tag", "Tags").Option<string?>("token", "The token", null).FromEnvironment(Variable).Option("town", "The town", "").Do((_, _, _, _, _, _, _) => UI.Ask("Where to?"));
        Environment.SetEnvironmentVariable(Variable, token);
        try
        {
            PipeTests.With("", () => result = app.Test(""));
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, null);
        }

        Assert.Equal("✗ \"Where to?\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question." + advice, result.Errors);
    }

    [Fact]
    public void Shared_options_work_before_and_behind_the_command()
    {
        var log = new List<string>();
        UiCommandBase app = UI.App("t", "Test")
            .Count("verbose|v", "Says more")
            .Option<string?>("theme", "Colors", null).FromEnvironment("UI_TEST_THEME_NOT_SET")
            .Before((level, theme) => log.Add($"{level} {theme ?? "none"}"))
            .Command("run", "Runs", c => c.Argument("what", "What", "all").Do(what => log.Add(what)));
        app.Test("-vv run");
        app.Test("run fast -v --theme Nord");
        Assert.Equal(["2 none", "all", "1 Nord", "fast"], log);
        Assert.Contains("Options of every command", app.Test("run --help").Output);
    }

    [Fact]
    public void All_kinds_of_values()
    {
        string got = "";
        UiCommandBase app = UI.App("t", "Test")
            .Options<int>("port|p", "Ports")
            .Pairs("set|s", "Settings")
            .Option<TimeSpan?>("wait", "How long", null)
            .Option("day", "When", new DateOnly(2026, 12, 28))
            .Option<int?>("web", "Port of the website", null).Alone(8080)
            .Flag("color", "Colors", true)
            .Rest("command", "Another program")
            .Do((ports, set, wait, day, web, color, rest) =>
                got = $"{string.Join(",", ports)} | {string.Join(",", set)} | {wait} | {day:yyyy-MM-dd} | {web} | {color} | {string.Join(",", rest)}");
        Assert.Equal("", app.Test("-p 1 -p 2 -s a=1 --set b=x=y --wait 1h30m --day 2027-01-02 --web --no-color -- ls -la --color").Errors);
        Assert.Equal("1,2 | [a, 1],[b, x=y] | 01:30:00 | 2027-01-02 | 8080 | False | ls,-la,--color", got);
        app.Test("--web=81");
        Assert.Equal(" |  |  | 2026-12-28 | 81 | True | ", got);
        Assert.Equal("✗ --set needs a name and a value: name=value, not \"a\".", app.Test("-s a").Errors.Split('\n')[0]);
        string help = app.Test("--help").Output;
        Assert.Contains("--no-color", help);
        Assert.Contains("--web[=<number>]", help);
        Assert.Contains("(without it: 2026-12-28)", help);
        Assert.Contains("t [options] -- <command>...", help);
    }

    [Fact]
    public void Several_words_can_have_a_least_number() =>
        Assert.StartsWith("✗ <files> needs at least 2.", UI.App("t", "Test").Arguments<string>("files", "", 2).Do(_ => { }).Test("a").Errors);

    private sealed record Server(string Host, int Port);

    [Fact]
    public void Options_that_belong_together_become_one_value()
    {
        Server? got = null;
        static UiOptions<Server> Options(UiCommand c) => c.Option("host", "Where", "localhost").Option("port", "Which port", 80).As((host, port) => new Server(host, port));
        UiCommandBase app = UI.App("t", "Test").Group("Server", Options).Check(s => s.Port != 13, "Port 13 brings bad luck.").Flag("dry", "Only look").Do((server, dry) => got = server);
        app.Test("--port 443");
        Assert.Equal(new Server("localhost", 443), got);
        Assert.Contains("Server\n      --host <text>", app.Test("--help").Output);
        Assert.StartsWith("✗ Port 13 brings bad luck.", app.Test("--port 13").Errors);
    }

    [Fact]
    public void Names_with_values_of_any_type()
    {
        TableStyle? got = null;
        var looks = new Dictionary<string, TableStyle?> { ["Rounded"] = TableStyles.Rounded, ["Heavy"] = TableStyles.Heavy };
        UiCommandBase app = UI.App("t", "Test").Option<TableStyle?>("style", "Look", null).OneOf(looks).Do(style => got = style);
        app.Test("--style rounded");
        Assert.Same(TableStyles.Rounded, got);
        Assert.Contains("Did you mean Heavy?", app.Test("--style Haevy").Errors);
        Assert.Throws<InvalidOperationException>(() => UI.App("t", "Test").Option<TableStyle?>("style", "Look", null).Do(_ => { }).Test(""));
    }

    [Fact]
    public async Task A_command_that_was_stopped_is_quiet_and_a_server_that_does_not_answer_is_an_error()
    {
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        Assert.Equal(130, await UI.App("t", "Test").Do(async (CancellationToken stopped) => await Task.Delay(1000, stopped)).RunAsync([], stop.Token));
        Assert.Equal((130, ""), Ended(() => throw new OperationCanceledException()));

        (int code, string errors) = Ended(() => throw new TaskCanceledException("The server did not answer.", new TimeoutException()));
        Assert.Equal(1, code);
        Assert.Contains("The server did not answer.", errors, StringComparison.Ordinal);
        (code, errors) = Ended(() => stop.Token.ThrowIfCancellationRequested()); // a time of the program itself
        Assert.Equal(1, code);
        Assert.NotEqual("", errors);

        static (int, string) Ended(Action work) => UI.App("t", "Test").Do(work).Test("") is var result ? (result.ExitCode, result.Errors) : default;
    }

    [Fact]
    public async Task Async_commands_can_be_cancelled()
    {
        using var stop = new CancellationTokenSource(50);
        UiCommandBase app = UI.App("t", "Test").Argument("seconds", "How long", 20).Do(async (seconds, token) => await Task.Delay(TimeSpan.FromSeconds(seconds), token));
        Assert.Equal(130, await app.RunAsync([], stop.Token));
    }

    private static void Fail(Exception error) => throw error;

    [Fact]
    public void Errors_have_a_message_and_an_exit_code()
    {
        static UiCommand App() => UI.App("t", "Test")
            .Command("known", "", c => c.Do(() => Fail(new UiAppException("The server does not answer.", 3))))
            .Command("unknown", "", c => c.Do(() => Fail(new InvalidOperationException("Oh no"))));
        Assert.Equal(new UiAppResult(3, "", "✗ The server does not answer."), App().Test("known"));
        UiAppResult result = App().Test("unknown");
        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith("✗ Oh no\n  InvalidOperationException\n", result.Errors);
        Assert.Contains("AppTests.Fail", result.Errors); // where it happened, but not how UI.App came there
        Assert.DoesNotContain("CommandRunner", result.Errors);
        Assert.DoesNotContain("UiCommand", result.Errors);
        Assert.Equal(new UiAppResult(9, "", ""), App().OnError(e => e is InvalidOperationException ? 9 : null).Test("unknown"));
        Assert.Equal(13, App().After(code => code + 10).Test("known").ExitCode);
    }

    [Fact]
    public void Colors_are_values_too()
    {
        UiColor[] got = [];
        UiCommandBase app = UI.App("t", "Test").Options<UiColor>("color|c", "Colors").Do(colors => got = colors);
        Assert.Equal("", app.Test("-c orange -c #ff8800").Errors);
        Assert.Equal([UiColor.Orange, UiColor.Rgb(255, 136, 0)], got);
        Assert.Contains("needs a color like orange or #ff8800", app.Test("-c blurple").Errors);
        Assert.Contains("--color <color>", app.Test("--help").Output);
    }

    [Fact]
    public void One_letter_is_no_mistake_of_another_letter()
    {
        UiCommandBase app = UI.App("t", "").Command("a", "", c => c.Do(() => { })).Command("list", "", c => c.Do(() => { }));
        Assert.DoesNotContain("Did you mean", app.Test("b").Errors);
        Assert.Contains("Did you mean t list?", app.Test("lst").Errors);
    }

    [Fact]
    public void Wrong_definitions_are_found_early()
    {
        Assert.Contains("For several use .Options<String>(…).", Assert.Throws<InvalidOperationException>(() => UI.App("t", "").Option<string[]>("tag", "").Do(_ => { }).Test("")).Message);
        Assert.Contains("already has \"a\"", Assert.Throws<ArgumentException>(() => UI.App("t", "").Flag("a1|a", "").Flag("b1|a", "")).Message.Replace("-a", "a"));
        Assert.Contains("can never get one", Assert.Throws<ArgumentException>(() => UI.App("t", "").Arguments<string>("all", "").Argument<string>("one", "")).Message);
        Assert.Contains("must have a fallback", Assert.Throws<ArgumentException>(() => UI.App("t", "").Argument("a", "", 1).Argument<int>("b", "")).Message);
        Assert.Contains("already has a command", Assert.Throws<ArgumentException>(() => UI.App("t", "").Command("a", "", _ => { }).Command("b|a", "", _ => { })).Message);
    }

    // Asks like fish does: one line for every possible word, with a tab and its help.
    private static string Tab(params string[] words)
    {
        UiAppResult result = Shop([]).Command("open", "Opens", c => c.Argument<string>("file", "Which").File().Do(_ => { })).Test(["[complete]", "fish", .. words]);
        return string.Join(" ", result.Output.Split('\n').Select(l => l.Split('\t')[0]));
    }

    [Theory]
    [InlineData("shop ", "add remote open")]
    [InlineData("shop re", "remote")]
    [InlineData("shop remote ", "list remove")]
    [InlineData("shop add --co", "--count --color")]
    [InlineData("shop add apple --color ", "red dark-blue")]
    [InlineData("shop add apple --color=d", "--color=dark-blue")]
    [InlineData("shop add -f --f", "")]
    [InlineData("shop add apple ", "--count --color --force --help")]
    [InlineData("shop open ", ":files")]
    [InlineData("shop --completion ", "zsh bash fish powershell")]
    [InlineData("shop wrong --x ", "add remote open")]
    public void Tab_knows_what_can_come(string line, string expected) => Assert.Equal(expected, Tab(line.Split(' ')));

    [Fact]
    public void Bash_gets_only_the_part_behind_the_last_break()
    {
        string Answer(string breaks)
        {
            Environment.SetEnvironmentVariable("UI_COMPLETE", "shop add 'two words' --color=d");
            Environment.SetEnvironmentVariable("UI_BREAKS", breaks);
            return Shop([]).Test(["[complete]", "bash"]).Output;
        }

        Assert.Equal("dark-blue", Answer(" \t\n\"'><=;|&(:"));
        Assert.Equal("--color=dark-blue", Answer(" \t\n"));
    }

    [Theory]
    [InlineData("a 'b c' \"d \\\" e\" f\\ g", "a|b c|d \" e|f g")]
    [InlineData("  a   '' b ", "a||b")]
    [InlineData("C:\\\\x \"C:\\x\"", "C:\\x|C:\\x")]
    public void Lines_are_split_like_in_a_shell(string line, string words)
    {
        string got = "";
        UI.App("t", "Test").Arguments<string>("words", "").Do(all => got = string.Join("|", all)).Test(line);
        Assert.Equal(words, got);
    }

    private enum Names
    {
        HTMLPage,
        Utf8,
        one_two,
    }

    [Fact]
    public void Names_of_enums_are_written_with_lines() =>
        Assert.Contains("(html-page, utf8, one-two)", UI.App("t", "Test").Argument<Names>("kind", "Which").Do(_ => { }).Test("--help").Output);
}
