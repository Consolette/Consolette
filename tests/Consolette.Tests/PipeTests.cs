using Xunit;

namespace Consolette.Tests;

/// <summary>Questions without a terminal: every question takes one line of the input.</summary>
public sealed class PipeTests
{
    /// <summary>Runs code with these lines as the input of the program and returns what was written.</summary>
    internal static string With(string input, Action run)
    {
        TextReader before = Console.In;
        UiOutput output = UI.Output;
        UiRecorder log = UiOutput.Record();
        UI.Prompts.Input = PromptInput.Lines; // the same with and without a terminal behind the test
        Console.SetIn(new StringReader(input));
        UI.Output = log;
        try
        {
            run();
        }
        finally
        {
            Console.SetIn(before);
            UI.Output = output;
            UI.Prompts.Input = PromptInput.Auto;
        }

        return log.Text;
    }

    /// <summary>Also when somebody starts them in a terminal, see <see cref="EmptyInput"/>.</summary>
    [Fact]
    public void The_tests_have_an_empty_input()
    {
        Assert.True(Console.IsInputRedirected);
        Assert.Null(Console.In.ReadLine());
    }

    private static InvalidOperationException Fails(string input, Action run)
    {
        InvalidOperationException? error = null;
        With(input, () => error = Assert.Throws<InvalidOperationException>(run));
        return error!;
    }

    [Fact]
    public void Every_question_takes_one_line_and_leaves_one_line()
    {
        string log = With("Ann\n34\ny\nred\ngreen, blue\n2026-12-28\n", () =>
        {
            Assert.Equal("Ann", UI.Ask("Name"));
            Assert.Equal(34, UI.Ask<int>("Age"));
            Assert.True(UI.Confirm("Sure?"));
            Assert.Equal("Red", UI.Select("Color", ["Red", "Green", "Blue"]));
            Assert.Equal(["Green", "Blue"], UI.SelectMany("Colors", ["Red", "Green", "Blue"]));
            Assert.Equal(new DateOnly(2026, 12, 28), UI.Ask<DateOnly>("Day"));
        });
        Assert.Equal("✓ Name  Ann\n✓ Age  34\n✓ Sure?  Yes\n✓ Color  Red\n✓ Colors  Green, Blue\n✓ Day  2026-12-28\n", log);
    }

    [Fact]
    public void An_empty_line_and_the_end_of_the_input_take_the_default()
    {
        string log = With("\n", () =>
        {
            Assert.Equal(8080, UI.Ask("Port", 8080));
            Assert.Equal("app", UI.Ask("Name", "app"));
            Assert.True(UI.Confirm("Go on?", defaultToYes: true));
            Assert.Equal("b", new Select<string>("Letter").Items("a", "b").Default("b").Ask());
            Assert.Equal(["b"], new MultiSelect<string>("Letters").Items("a", "b").Default(["b"]).Ask());
            Assert.Equal(7, new NumberBox("Number").Default(7).Ask());
        });
        Assert.Contains("✓ Port  8080\n✓ Name  app\n✓ Go on?  Yes\n✓ Letter  b\n✓ Letters  b\n✓ Number  7\n", log);
    }

    [Fact]
    public void Without_a_line_and_without_a_default_the_error_names_the_question()
    {
        foreach (Action ask in new Action[]
        {
            () => UI.Ask("Name"), () => UI.Ask<int>("Name"), () => UI.Confirm("Name"), () => UI.Select("Name", ["a"]),
            () => UI.SelectMany("Name", ["a"]), () => UI.Search("Name", ["a"]), () => UI.AskPassword("Name"), () => new NumberBox("Name").Ask(),
            () => new Form("Data").Text("name", "Name").Ask(),
        })
        {
            Assert.Equal("\"Name\" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.", Fails("", ask).Message);
        }
    }

    [Fact]
    public void A_default_that_the_program_does_not_want_is_no_answer()
    {
        static string? Uses80(long port) => port == 80 ? "Another program uses 80" : null;
        const string no = "The default of \"Port\" is not possible. Another program uses 80";
        Assert.Equal(no, Fails("", () => new NumberBox("Port").Default(80).Validate(Uses80).Ask()).Message);
        Assert.Equal(no, Fails("Ann\n", () => new Form("Data").Text("name", "Name").Number("port", "Port", x => x.Default(80).Validate(Uses80)).Ask()).Message);
        With("8080\n", () => Assert.Equal(8080, new NumberBox("Port").Default(80).Validate(Uses80).Ask()));
        Assert.StartsWith("\"Name\" needs an answer, but there is no terminal.", Fails("", () => new TextBox("Name").Default("").Required().Ask()).Message);
    }

    [Fact]
    public void A_wrong_line_is_an_error_at_once_because_the_next_line_belongs_to_the_next_question()
    {
        Assert.Contains("\"abc\" to \"Age\" is not possible. Please type a whole number", Fails("abc\n34\n", () => UI.Ask<int>("Age")).Message);
        Assert.Contains("Please answer yes or no", Fails("maybe\n", () => UI.Confirm("Sure?")).Message);
        Assert.Contains("a, b", Fails("c\n", () => UI.Select("Letter", ["a", "b"])).Message);
        Assert.Contains("at least 2", Fails("a\n", () => new MultiSelect<string>("Letters").Items("a", "b").Min(2).Ask()).Message);
        Assert.Contains("At most 1", Fails("a,b\n", () => new MultiSelect<string>("Letters").Items("a", "b").Max(1).Ask()).Message);
        Assert.Contains("too short", Fails("x\n", () => UI.Ask("Name", validate: x => x.Length < 2 ? "too short" : null)).Message);
        Assert.Contains("sold out", Fails("b\n", () => new Select<string>("Letter").Items("a", "b").Disable(x => x == "b" ? "sold out" : null).Ask()).Message);
        Assert.Contains("taken", Fails("ann\n", () => new TextBox("Name").ValidateAsync(_ => Task.FromResult<string?>("taken")).Ask()).Message);
    }

    [Theory]
    [InlineData("web-1", "web-1")]
    [InlineData("WEB-2", "web-2")] // case does not matter
    [InlineData("db", "db-1")] // the start is enough when only one fits
    [InlineData("3", "db-1")] // the number in the list
    public void A_line_finds_an_item(string line, string expected) =>
        With(line + "\n", () => Assert.Equal(expected, UI.Select("Server", ["web-1", "web-2", "db-1"])));

    [Fact]
    public void A_password_is_not_written()
    {
        string log = With("geheim\n", () => Assert.Equal("geheim", UI.AskPassword()));
        Assert.DoesNotContain("geheim", log);
        Assert.Equal("✓ Password  ••••••••\n", log);
    }

    [Fact]
    public void A_form_takes_one_line_for_every_field()
    {
        string log = With("Ann\n34\nDesigner\nyes\n", () =>
        {
            FormAnswers user = new Form("New user").Text("name", "Name").Number("age", "Age")
                .Select("role", "Role", ["Developer", "Designer"]).Confirm("news", "Send news?").Ask();
            Assert.Equal("Ann", user.Text("name"));
            Assert.Equal(34, user.Get<int>("age"));
            Assert.Equal("Designer", user["role"]);
            Assert.True(user.Yes("news"));
        });
        Assert.Equal("✓ New user  Ann, 34, Designer, Yes\n", log);
    }

    [Fact]
    public async Task The_async_versions_give_the_same_answers()
    {
        TextReader before = Console.In;
        UiOutput output = UI.Output;
        try
        {
            Console.SetIn(new StringReader("Ann\n5\n\ny\nb\na,b\na\n"));
            UI.Output = UiOutput.Record();
            UI.Prompts.Input = PromptInput.Lines;
            Assert.Equal("Ann", await UI.AskAsync("Name"));
            Assert.Equal(5, await UI.AskAsync<int>("Number"));
            Assert.Equal(9, await UI.AskAsync("Number", 9));
            Assert.True(await UI.ConfirmAsync("Sure?"));
            Assert.Equal("b", await UI.SelectAsync("Letter", ["a", "b"]));
            Assert.Equal(["a", "b"], await UI.SelectManyAsync("Letters", ["a", "b"]));
            Assert.Equal("a", await UI.SearchAsync("Letter", ["a", "b"]));
        }
        finally
        {
            Console.SetIn(before);
            UI.Output = output;
            UI.Prompts.Input = PromptInput.Auto;
        }
    }
}
