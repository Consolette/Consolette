using System.Globalization;
using System.Text.Json;

namespace Consolette.Tests;

/// <summary>One command as a tool of an agent: what it takes, and what the command gets then.</summary>
public class McpToolTests
{
    private static UiCommandBase App(Action<string>? got = null) => UI.App("app", "Does things")
        .Option<string?>("profile|p", "Which one", null)
        .Command("do", "Does it", c => c
            .Argument<string>("text", "A text")
            .Argument("number", "A number", 7)
            .Argument("last", "The last one", "end")
            .Option<string?>("name|n", "A name", null)
            .Flag("force|f", "Without a question")
            .Pairs("set", "Some variables")
            .Group("More", g => g.Option("size", "A size", 1.5).Flag("color", "With colors", true).Count("loud|l", "Says more").Options<int>("port", "Some ports")
                .As((size, color, loud, ports) => (Size: size, Color: color, Loud: loud, Ports: ports)))
            .Do((text, number, last, name, force, set, more) => got?.Invoke(string.Create(CultureInfo.InvariantCulture, $"[{text}] {number} [{last}]")
                + (name is null ? "" : $" name=[{name}]") + (force ? " force" : "") + (set.Count == 0 ? "" : " set=" + string.Join(",", set.Select(pair => $"{pair.Key}:{pair.Value}")))
                + (more.Size == 1.5 ? "" : string.Create(CultureInfo.InvariantCulture, $" size={more.Size}")) + (more.Color ? "" : " plain") + (more.Loud == 0 ? "" : $" loud={more.Loud}")
                + (more.Ports.Length == 0 ? "" : " ports=" + string.Join(",", more.Ports)))))
        .Command("run", "Runs it", c => c
            .Argument<string>("where", "A place")
            .Flag("fast", "In a hurry")
            .Rest("words", "The program and its options")
            .Do((where, fast, words) => got?.Invoke($"[{where}]{(fast ? " fast" : "")} {string.Join('|', words)}")));

    private static Tool Find(UiCommandBase app, string name) => Assert.Single(Tool.Of(app.Definition, onlyReadOnly: false), tool => tool.Name == name);

    private static string[] Words(UiCommandBase app, string name, string arguments)
    {
        using JsonDocument json = JsonDocument.Parse(arguments);
        return Find(app, name).Call(json.RootElement).Words;
    }

    /// <summary>What a tool looks like for the agent.</summary>
    private static string Shown(UiCommandBase app, string name)
    {
        var data = new DataWriter();
        Find(app, name).Write(data);
        return data.ToString();
    }

    // ------------------------------------------------------------------ what the command gets

    [Theory]
    [InlineData("""{"text":"a"}""", "[a] 7 [end]")]
    [InlineData("""{"text":"a","number":8,"last":"z"}""", "[a] 8 [z]")]
    [InlineData("""{"text":"a","last":"z"}""", "[a] 7 [z]")] // the one in the middle keeps its value
    [InlineData("""{"text":"a","number":null,"name":null,"port":null}""", "[a] 7 [end]")]
    // Whatever a text says, it stays a text.
    [InlineData("""{"text":"--force"}""", "[--force] 7 [end]")]
    [InlineData("""{"text":"-n","name":"--force"}""", "[-n] 7 [end] name=[--force]")]
    [InlineData("""{"text":"--"}""", "[--] 7 [end]")]
    [InlineData("""{"text":"do","last":"help"}""", "[do] 7 [help]")]
    [InlineData("""{"text":"--help","last":"--version"}""", "[--help] 7 [--version]")]
    [InlineData("""{"text":"","name":""}""", "[] 7 [end] name=[]")]
    [InlineData("""{"text":"a  b \"c\" 'd' $HOME $(date) `id` ; rm -rf * | cat > x","name":"a=b c"}""", "[a  b \"c\" 'd' $HOME $(date) `id` ; rm -rf * | cat > x] 7 [end] name=[a=b c]")]
    [InlineData("""{"text":"one\ntwo\ttabs","name":"C:\\dir\\"}""", "[one\ntwo\ttabs] 7 [end] name=[C:\\dir\\]")]
    [InlineData("""{"text":"Zoë 東京 👩‍👩‍👧","name":"%PATH%"}""", "[Zoë 東京 👩‍👩‍👧] 7 [end] name=[%PATH%]")]
    // Numbers, also as an agent likes to write them.
    [InlineData("""{"text":"a","number":-5,"size":0.25}""", "[a] -5 [end] size=0.25")]
    [InlineData("""{"text":"a","number":3.0,"size":2.0}""", "[a] 3 [end] size=2")]
    [InlineData("""{"text":"a","number":"9","size":3e2}""", "[a] 9 [end] size=300")]
    [InlineData("""{"text":3.10,"name":true}""", "[3.10] 7 [end] name=[true]")] // a version is no number
    // Switches, lists and pairs.
    [InlineData("""{"text":"a","force":true,"color":false}""", "[a] 7 [end] force plain")]
    [InlineData("""{"text":"a","force":false,"color":true,"loud":0,"port":[]}""", "[a] 7 [end]")]
    [InlineData("""{"text":"a","force":"yes","loud":3}""", "[a] 7 [end] force loud=3")]
    [InlineData("""{"text":"a","port":[80,443]}""", "[a] 7 [end] ports=80,443")]
    [InlineData("""{"text":"a","port":80}""", "[a] 7 [end] ports=80")]
    [InlineData("""{"text":"a","set":{"a":"1","b":"x=y","c":2,"d e":""}}""", "[a] 7 [end] set=a:1,b:x=y,c:2,d e:")]
    [InlineData("""{"text":"a","profile":"-x"}""", "[a] 7 [end]")] // an option of the program
    public void A_value_gets_to_the_command_as_it_is(string arguments, string expected)
    {
        string got = "";
        UiCommandBase app = App(text => got = text);
        UiAppResult result = app.Test(Words(app, "do", arguments));
        Assert.Equal(("", 0), (result.Errors, result.ExitCode));
        Assert.Equal(expected, got);
    }

    [Theory]
    [InlineData("""{"where":"here","words":["ls","-la","--fast","--","do"]}""", "[here] ls|-la|--fast|--|do")]
    [InlineData("""{"where":"here","fast":true}""", "[here] fast ")]
    [InlineData("""{"where":"-","words":["--help"]}""", "[-] --help")]
    public void The_words_of_another_program_stay_together(string arguments, string expected)
    {
        string got = "";
        UiCommandBase app = App(text => got = text);
        Assert.Equal(0, app.Test(Words(app, "run", arguments)).ExitCode);
        Assert.Equal(expected, got);
    }

    [Theory]
    [InlineData("do", """{"number":3}""", "<text> is missing.")]
    [InlineData("do", """{"text":"a","nmae":"b"}""", "\"do\" takes no \"nmae\". Did you mean name?|Possible: text, number, last, name, force, set, size, color, loud, port, profile")]
    [InlineData("do", """{"text":["a"]}""", "<text> takes one value.")]
    [InlineData("do", """{"text":"a","name":{"b":1}}""", "--name takes one value.")]
    [InlineData("do", """{"text":"a","port":[[80]]}""", "--port takes one value.")]
    [InlineData("do", """{"text":"a","set":{"a=b":"c"}}""", "--set cannot be \"a=b\".")]
    [InlineData("do", """{"text":"a","loud":101}""", "--loud must be from 0 to 100, not \"101\".")]
    [InlineData("do", """{"text":"a","loud":-1}""", "--loud must be from 0 to 100, not \"-1\".")]
    [InlineData("do", """{"text":"a","loud":true}""", "--loud must be from 0 to 100, not \"true\".")]
    [InlineData("do", """{"text":"a\u0000b"}""", "<text> is not correct.")]
    [InlineData("run", """{"where":"--fast"}""", "<where> cannot be \"--fast\".")] // it would become an option there
    public void What_cannot_be_is_said_before_the_program_starts(string tool, string arguments, string message)
    {
        UsageError error = Assert.Throws<UsageError>(() => Words(App(), tool, arguments));
        Assert.Equal(message, error.More is null ? error.Message : $"{error.Message}|{error.More}");
    }

    [Fact]
    public void Everything_else_that_is_wrong_is_said_by_the_program()
    {
        UiCommandBase app = App();
        Assert.StartsWith("✗ <text> is missing.", app.Test(Words(app, "do", "{}")).Errors);
        Assert.StartsWith("✗ <number> needs a whole number, not \"many\".", app.Test(Words(app, "do", """{"text":"a","number":"many"}""")).Errors);
        Assert.StartsWith("✗ <number> needs a whole number, not \"3.5\".", app.Test(Words(app, "do", """{"text":"a","number":3.5}""")).Errors);
        Assert.StartsWith("✗ --force", app.Test(Words(app, "do", """{"text":"a","force":"maybe"}""")).Errors);
    }

    [Fact]
    public void The_program_itself_can_be_a_tool()
    {
        string got = "";
        UiCommandBase app = UI.App("hello", "Says hello").Shell().Argument("name", "Who", "you").Do(name => got = name);
        Assert.Equal(["--"], Words(app, "hello", "{}")); // without a word its own shell would begin
        app.Test(Words(app, "hello", """{"name":"--Ann"}"""));
        Assert.Equal("--Ann", got);
    }

    // ------------------------------------------------------------------ what the agent sees

    [Fact]
    public void Every_kind_of_value_is_described()
    {
        string[] shelves = ["left"];
        UiCommandBase app = UI.App("app", "A").Command("do", "Does it", c => c
            .Argument<FileInfo>("source", "What to read").File(exists: true)
            .Argument("level", "How bad", DayOfWeek.Sunday)
            .Option<string>("city", "Where").OneOf("London", "Leeds")
            .Option("shelf", "Which one", "left").OneOf(() => shelves)
            .Option<TimeSpan?>("wait", "How long", null)
            .Group("More", g => g.Options<int>("port", "Some ports").Pairs("set", "Some variables").Count("loud|l", "Says more").Flag("color", "With colors", true).As((a, b, d, e) => a))
            .Do((source, level, city, shelf, wait, more) => { }));
        Assert.Equal(string.Concat("""
            {"name":"do","title":"app do","description":"Does it","inputSchema":{"type":"object","properties":{
            "source":{"description":"What to read (file)","type":"string"},
            "level":{"description":"How bad","type":"string","enum":["sunday","monday","tuesday","wednesday","thursday","friday","saturday"],"default":"sunday"},
            "city":{"description":"Where","type":"string","enum":["London","Leeds"]},
            "shelf":{"description":"Which one","type":"string","examples":["left"],"default":"left"},
            "wait":{"description":"How long (a duration like 90s, 5m or 1h30m)","type":"string"},
            "port":{"description":"Some ports","type":"array","items":{"type":"integer"}},
            "set":{"description":"Some variables","type":"object","additionalProperties":{"type":"string"}},
            "loud":{"description":"Says more","type":"integer","minimum":0},
            "color":{"description":"With colors","type":"boolean","default":true}},
            "required":["source","city"],"additionalProperties":false}}
            """.Split('\n')), Shown(app, "do")); // the shelves can be other ones tomorrow, so the agent does not keep them as the only words
    }

    [Fact]
    public void Many_arguments_are_a_list()
    {
        string got = "";
        UiCommandBase app = UI.App("app", "A").Command("join", "J", c => c.Argument<string>("into", "I").Arguments<string>("file", "F", 2).Do((into, files) => got = into + "<" + string.Join('+', files)));
        Assert.Contains("""{"into":{"description":"I","type":"string"},"file":{"description":"F","type":"array","items":{"type":"string"},"minItems":2}},"required":["into","file"]""", Shown(app, "join"));
        Assert.Equal(0, app.Test(Words(app, "join", """{"into":"a","file":["-b","c d"]}""")).ExitCode);
        Assert.Equal("a<-b+c d", got);
        Assert.StartsWith("✗ <file> needs at least 2.", app.Test(Words(app, "join", """{"into":"a","file":["b"]}""")).Errors);
    }

    [Fact]
    public void A_secret_goes_through_its_variable()
    {
        const string Variable = "CONSOLETTE_TEST_TOKEN_OF_A_TOOL";
        UiCommandBase app = UI.App("app", "A").Command("do", "Does it", c => c
            .Option<string>("token", "The key").FromEnvironment(Variable).AskSecret()
            .Option<string>("user", "Who").FromEnvironment(Variable + "_USER")
            .Do((token, user) => { }));
        Assert.Contains("""{"token":{"description":"The key (or the variable NAME)","type":"string"},"user":{"description":"Who","type":"string"}},"required":["token","user"]""".Replace("NAME", Variable), Shown(app, "do"));
        using (JsonDocument json = JsonDocument.Parse("""{"token":"abc","user":"ann"}"""))
        {
            ToolCall call = Find(app, "do").Call(json.RootElement);
            Assert.Equal(["do", "--user=ann"], call.Words); // every program on the computer can read the words
            Assert.Equal((Variable, "abc"), Assert.Single(call.Secrets.Select(secret => (secret.Key, secret.Value))));
        }

        Environment.SetEnvironmentVariable(Variable, "abc");
        Environment.SetEnvironmentVariable(Variable + "_USER", "ann");
        try
        {
            Assert.EndsWith(""" "inputSchema":{"type":"object","properties":{"user":{"description":"Who","type":"string"}},"additionalProperties":false}}""".Trim(), Shown(app, "do")); // the agent does not have to know it
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, null);
            Environment.SetEnvironmentVariable(Variable + "_USER", null);
        }
    }

    [Fact]
    public void Names_work_with_every_agent()
    {
        string longest = new('a', 70);
        UiCommandBase app = UI.App("my.app", "A").Do(() => { })
            .Command("users", "U", u => u.Command("add", "First", a => a.Do(() => { })))
            .Command("users_add", "Second", c => c.Argument<string>("file:name", "One").Option<string?>("file-name", "Two", null).Option<string?>("file.name", "Three", null).Do((a, b, d) => { }))
            .Command("größe", "Third", c => c.Do(() => { }))
            .Command(longest + "1", "Fourth", c => c.Do(() => { }))
            .Command(longest + "2", "Fifth", c => c.Do(() => { }));
        List<Tool> tools = Tool.Of(app.Definition, onlyReadOnly: false);
        Assert.Equal(["my_app", "users_add", "users_add2", "gr__e", longest[..60], longest[..60] + "2"], tools.Select(tool => tool.Name));
        Assert.All(tools, tool => Assert.Matches("^[A-Za-z0-9_-]{1,64}$", tool.Name));
        Assert.Contains("""{"file_name":{"description":"One","type":"string"},"file-name":{"description":"Two","type":"string"},"file_name2":{"description":"Three","type":"string"}}""", Shown(app, "users_add2"));
        Assert.Equal(["users_add", "--file-name=b", "--file.name=c", "--", "a"], Words(app, "users_add2", """{"file_name":"a","file-name":"b","file_name2":"c"}"""));
    }

    [Fact]
    public void The_options_of_the_program_and_no_hidden_ones()
    {
        UiCommandBase app = UI.App("app", "A").Option<string?>("profile", "Of the program", null).Flag("quiet", "Of the program").Json().Mcp()
            .Command("do", "D", c => c.Flag("quiet", "Of the command").Option("old", "Nobody needs it", 1).Hidden().Do((quiet, old) => { }));
        Assert.Contains(""" "properties":{"quiet":{"description":"Of the command","type":"boolean"},"profile":{"description":"Of the program","type":"string"}}""".Trim(), Shown(app, "do"));
        Assert.Equal(["do", "--json", "--quiet=true", "--profile=a"], Words(app, "do", """{"profile":"a","quiet":true}"""));
    }

    [Fact]
    public void A_promise_counts_for_the_commands_below_too()
    {
        UiCommandBase app = UI.App("app", "A").Json().Mcp()
            .Command("show", "S", s => s.ReadOnly().Command("one", "O", c => c.Do(() => { })).Command("all", "A", c => c.Do(() => { })))
            .Command("add", "A", c => c.Do(() => { }));
        Assert.Equal(["show_one", "show_all"], Tool.Of(app.Definition, onlyReadOnly: true).Select(tool => tool.Name));
        Assert.EndsWith(""" ,"annotations":{"readOnlyHint":true}}""".Trim(), Shown(app, "show_all"));
        Assert.DoesNotContain("annotations", Shown(app, "add"));
        Assert.Contains("\"readOnly\":true", app.Test("show all --help --json").Output);
        Assert.DoesNotContain("readOnly", app.Test("add --help --json").Output);
    }

    // ------------------------------------------------------------------ the command mcp

    [Theory]
    [InlineData("mcp", "\"mcp\"", "\n  add   Adds an item")]
    [InlineData("mcp --read-only", "\"mcp\", \"--read-only\"", "")] // the agent needs the same words
    public void A_person_sees_what_to_do_with_it(string words, string expected, string more)
    {
        UiCommandBase app = UI.App("shop", "Manages a small shop").Mcp()
            .Command("list", "Shows all items", c => c.ReadOnly().Do(() => { }))
            .Command("add", "Adds an item", c => c.Do(() => { }));
        Assert.Equal("""
            An AI agent starts this command by itself. Its list of servers needs this:

              {
                "mcpServers": {
                  "shop": {
                    "command": "shop",
                    "args": [WORDS]
                  }
                }
              }

            Then it has these tools:

              list  Shows all items  changes nothing
            """.Replace("WORDS", expected) + more, app.Test(words).Output);
    }

    /// <summary>A sign that says "this row goes on" would stand in the middle of what somebody copies. The terminal breaks a long row without one.</summary>
    [Fact]
    public void What_a_person_copies_is_right_in_a_narrow_window()
    {
        UiCommandBase app = UI.App("the-shop-with-a-long-name", "S").Mcp();
        string text = UI.Capture(() => app.Run(["mcp", "--read-only"]), width: 20);
        Assert.Contains("\n        \"command\": \"the-shop-with-a-long-name\",\n        \"args\": [\"mcp\", \"--read-only\"]\n", text);
    }

    [Fact]
    public void A_person_hears_that_there_are_no_tools() =>
        Assert.EndsWith("\n\nThere are no commands that it can use.", UI.App("shop", "S").Mcp().Command("add", "A", c => c.Do(() => { })).Test("mcp --read-only").Output);

    /// <summary>The input of the program is the one of the agent. A test and a person at a remote terminal have another one.</summary>
    [Fact]
    public async Task Only_the_program_itself_serves()
    {
        UiCommandBase app = UI.App("shop", "S").Mcp().Command("list", "All", c => c.Do(() => { }));
        Assert.Contains("\"command\": \"shop\"", UI.Test(() => app.Run(["mcp"])).Text);
        using var person = new RemotePerson(80, 30);
        Task program = person.Runs(() => app.Run(["mcp"]));
        person.Sees("\"command\": \"shop\"");
        await program;
    }

    [Fact]
    public void It_stands_behind_all_other_commands()
    {
        UiCommandBase app = UI.App("shop", "S").Option<string>("token", "Needed by all").Mcp().Command("b", "B", c => c.Do(() => { })).Command("a", "A", c => c.Do(() => { }));
        Assert.Equal(["b", "a", "mcp"], app.Definition.Commands.Select(command => command.Name));
        Assert.Contains("  mcp  Offers the commands to AI agents as tools\n", app.Test("--help").Output);
        Assert.Matches("--read-only +Offers only the commands that change nothing\n", app.Test("mcp --help").Output);
        Assert.Equal(0, app.Test("mcp").ExitCode); // it needs no token, only the tools do
        Assert.StartsWith("✗ \"read-only\" is one word too many.", app.Test("mcp read-only").Errors); // that would offer more than somebody wanted
        Assert.Equal(2, app.Test("mcp read-only").ExitCode);
        Assert.Throws<ArgumentException>(() => app.Definition.Add(new CommandDefinition("mcp", "Another one", app.Definition)));
    }

    [Fact]
    public void Behind_one_command_it_offers_only_that_one()
    {
        UiCommandBase app = UI.App("shop", "S").Command("add", "A", c => c.Do(() => { }))
            .Command("db", "Works with the database", d => d.Mcp().Command("size", "S", c => c.Do(() => { })).Command("copy", "C", c => c.Do(() => { })));
        CommandDefinition db = app.Definition.Find("db")!;
        Assert.Equal(["size", "copy"], Tool.Of(db, onlyReadOnly: false).Select(tool => tool.Name));
        Assert.EndsWith("  size  S\n  copy  C", app.Test("db mcp").Output);
        Assert.Contains("\"args\": [\"db\", \"mcp\"]", app.Test("db mcp").Output);
        Assert.Equal(["db", "size"], Tool.Of(db, onlyReadOnly: false)[0].Call(default).Words);
    }
}
