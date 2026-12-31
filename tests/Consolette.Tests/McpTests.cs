using System.Text.Json;
using System.Threading.Channels;

namespace Consolette.Tests;

/// <summary>
/// <c>.Mcp()</c>: the commands of a program as tools for AI agents. The commands run in memory here. <c>tests/terminal/agent_check.py</c> does the
/// same with a real program.
/// </summary>
public class McpTests
{
    private const string New = "\"_meta\":{\"io.modelcontextprotocol/protocolVersion\":\"2026-07-28\",\"io.modelcontextprotocol/clientCapabilities\":{}}";
    private const string Server = "\"_meta\":{\"io.modelcontextprotocol/serverInfo\":{\"name\":\"shop\",\"version\":\"1.2.3\"}}";

    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    private static UiCommandBase Shop() => UI.App("shop", "Manages a small shop")
        .Version("1.2.3")
        .About($"Everything is kept in <b>one</> file.")
        .Json().Mcp()
        .Command("list", "Shows all items", c => c.ReadOnly()
            .Option("min", "Only so many or more", 0)
            .Do(min => UI.Table(["Name", "Count"], [["Apples", 3], ["Zoë \"東京\"", 12]])))
        .Command("add|new", "Adds an item", c => c
            .About("It says so when the item exists already.")
            .Argument<string>("name", "Name of the item")
            .Option("count|n", "How many", 1).Range(1, 100)
            .Flag("force|f", "Also when it exists")
            .ExitCode(3, "The shop is closed")
            .Do((name, count, force) =>
            {
                UI.Ok($"{count} x {name}{(force ? "!" : "")}");
                return name == "closed" ? 3 : 0;
            }))
        .Command("remote", "Works with other shops", r => r
            .Command("one", "Shows one of them", l => l.Do(() => UI.Json(new Dictionary<string, object> { ["name"] = "Leeds", ["up"] = true })))
            .Command("both", "Shows two lists", l => l.Do(() =>
            {
                UI.Say("Two lists:");
                UI.Json(new[] { 1, 2 });
                UI.Json(new[] { "a" });
            })))
        .Command("clean", "Says nothing", c => c.Do(() => { }))
        .Command("secret", "Nobody sees it", c => c.HideCommand().Do(() => { }));

    /// <summary>One line, as the protocol wants it. NEW is what every request has in the new way, and SERVER what every answer has there.</summary>
    private static string Line(string json) => string.Concat(json.Split('\n').Select(line => line.Trim())).Replace("NEW", New).Replace("SERVER", Server);

    /// <summary>An agent that talks to the server of a program.</summary>
    private sealed class Agent : TextReader
    {
        private readonly Channel<string?> _says = Channel.CreateUnbounded<string?>();
        private readonly Channel<string> _hears = Channel.CreateUnbounded<string>();
        private readonly CancellationTokenSource _stop = new();
        private readonly TaskCompletionSource _left = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _last;

        public Agent(UiCommandBase app, Func<Tool, ToolCall, Task, CancellationToken, Task<ToolOutput>>? run = null, bool onlyReadOnly = false)
        {
            var server = new ToolServer(app.Definition, Tool.Of(app.Definition, onlyReadOnly), run ?? InMemory, line => Assert.True(_hears.Writer.TryWrite(line)));
            Serves = server.ServeAsync(this, _stop.Token);

            Task<ToolOutput> InMemory(Tool tool, ToolCall call, Task over, CancellationToken cancellationToken)
            {
                UiAppResult result = app.Test(call.Words);
                return Task.FromResult(new ToolOutput(result.Output, [result.Errors, result.ExitCode == 0 ? "" : tool.Ended(result.ExitCode)], result.ExitCode != 0));
            }
        }

        /// <summary>Ends with the server.</summary>
        public Task Serves { get; }

        /// <summary>Ends when the server hears that the agent goes away.</summary>
        public Task Left => _left.Task;

        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            string? line = await _says.Reader.ReadAsync(cancellationToken);
            if (line is null) _left.SetResult();
            return line;
        }

        public void Say(string? line) => Assert.True(_says.Writer.TryWrite(line));

        public void Stop() => _stop.Cancel();

        public async Task<string> Hear() => await _hears.Reader.ReadAsync().AsTask().WaitAsync(Longest);

        /// <summary>The answer to one line.</summary>
        public async Task<string> Ask(string line)
        {
            Say(line);
            return await Hear();
        }

        /// <summary>Uses a tool. The result, without what stands around it.</summary>
        public async Task<string> Call(string tool, string arguments = "{}", bool isNew = false)
        {
            string id = $"{++_last}", before = $$"""{"jsonrpc":"2.0","id":{{id}},"result":""";
            string answer = await Ask($$"""{"jsonrpc":"2.0","id":{{id}},"method":"tools/call","params":{"name":"{{tool}}","arguments":{{arguments}}""" + (isNew ? "," + New : "") + "}}");
            Assert.StartsWith(before, answer);
            return answer[before.Length..^1];
        }

        /// <summary>Everything that it hears until the server is gone.</summary>
        public async Task<List<string>> Rest()
        {
            await Serves.WaitAsync(Longest);
            _hears.Writer.Complete();
            return await _hears.Reader.ReadAllAsync().ToListAsync();
        }
    }

    // ------------------------------------------------------------------ the protocol

    [Fact]
    public async Task The_older_way_begins_with_a_handshake()
    {
        var agent = new Agent(Shop());
        const string Hello = """{"jsonrpc":"2.0","id":0,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""";
        Assert.Equal(Line("""
            {"jsonrpc":"2.0","id":0,"result":{"protocolVersion":"2025-06-18","capabilities":{"tools":{}},
            "instructions":"Manages a small shop\\nEverything is kept in one file.","serverInfo":{"name":"shop","version":"1.2.3"}}}
            """).Replace(@"\\", @"\"), await agent.Ask(Hello));
        agent.Say("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
        Assert.Equal("""{"jsonrpc":"2.0","id":"a","result":{}}""", await agent.Ask("""{"jsonrpc":"2.0","id":"a","method":"ping"}"""));
        Assert.Contains("\"protocolVersion\":\"2024-11-05\"", await agent.Ask(Hello.Replace("2025-06-18", "2024-11-05")));
        Assert.Contains("\"protocolVersion\":\"2025-11-25\"", await agent.Ask(Hello.Replace("2025-06-18", "2031-01-01"))); // the newest one with a handshake
    }

    [Fact]
    public async Task In_the_new_way_every_request_stands_for_itself()
    {
        var agent = new Agent(Shop(), onlyReadOnly: true);
        Assert.Equal(Line("""
            {"jsonrpc":"2.0","id":1,"result":{"resultType":"complete","supportedVersions":["2026-07-28","2025-11-25","2025-06-18","2025-03-26","2024-11-05"],
            "capabilities":{"tools":{}},"instructions":"Manages a small shop\nEverything is kept in one file.","ttlMs":3600000,"cacheScope":"private",SERVER}}
            """), await agent.Ask(Line("""{"jsonrpc":"2.0","id":1,"method":"server/discover","params":{NEW}}""")));
        Assert.Equal(Line("""
            {"jsonrpc":"2.0","id":2,"result":{"resultType":"complete","tools":[{"name":"list","title":"shop list","description":"Shows all items",
            "inputSchema":{"type":"object","properties":{"min":{"description":"Only so many or more","type":"integer","default":0}},"additionalProperties":false},
            "annotations":{"readOnlyHint":true}}],"ttlMs":3600000,"cacheScope":"private",SERVER}}
            """), await agent.Ask(Line("""{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{NEW}}""")));
    }

    [Fact]
    public async Task The_tools_are_the_commands_that_the_help_shows()
    {
        var agent = new Agent(Shop());
        Assert.Equal(Line("""
            {"jsonrpc":"2.0","id":1,"result":{"tools":[
            {"name":"list","title":"shop list","description":"Shows all items",
             "inputSchema":{"type":"object","properties":{"min":{"description":"Only so many or more","type":"integer","default":0}},"additionalProperties":false},"annotations":{"readOnlyHint":true}},
            {"name":"add","title":"shop add","description":"Adds an item\nIt says so when the item exists already.",
             "inputSchema":{"type":"object","properties":{"name":{"description":"Name of the item","type":"string"},
             "count":{"description":"How many","type":"integer","minimum":1,"maximum":100,"default":1},
             "force":{"description":"Also when it exists","type":"boolean"}},"required":["name"],"additionalProperties":false}},
            {"name":"remote_one","title":"shop remote one","description":"Shows one of them","inputSchema":{"type":"object","additionalProperties":false}},
            {"name":"remote_both","title":"shop remote both","description":"Shows two lists","inputSchema":{"type":"object","additionalProperties":false}},
            {"name":"clean","title":"shop clean","description":"Says nothing","inputSchema":{"type":"object","additionalProperties":false}}]}}
            """), await agent.Ask("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}"""));
    }

    [Theory]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":""", """{"jsonrpc":"2.0","error":{"code":-32700,"message":"This line is no JSON."}}""")]
    [InlineData("5", """{"jsonrpc":"2.0","error":{"code":-32600,"message":"A message is an object."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32600,"message":"A request needs a method."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":null,"method":"ping"}""", """{"jsonrpc":"2.0","error":{"code":-32600,"message":"An id is a text or a number."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"prompts/list"}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32601,"message":"There is no method prompts/list."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32602,"message":"A call needs the name of a tool."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"secret"}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32602,"message":"Unknown tool: secret"}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"list","arguments":[1]}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32602,"message":"The arguments are an object."}}""")]
    // The new way.
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"ping","params":{NEW}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32601,"message":"There is no method ping."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{NEW}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32601,"message":"There is no method initialize."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28"}}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32602,"message":"The request needs _meta with io.modelcontextprotocol/protocolVersion and io.modelcontextprotocol/clientCapabilities."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"server/discover"}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32602,"message":"The request needs _meta with io.modelcontextprotocol/protocolVersion and io.modelcontextprotocol/clientCapabilities."}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2031-01-01","io.modelcontextprotocol/clientCapabilities":{}}}}""", """{"jsonrpc":"2.0","id":1,"error":{"code":-32022,"message":"This version of the protocol is not known here.","data":{"supported":["2026-07-28","2025-11-25","2025-06-18","2025-03-26","2024-11-05"],"requested":"2031-01-01"}}}""")]
    public async Task What_is_wrong_in_a_message_is_said(string line, string answer) => Assert.Equal(answer, await new Agent(Shop()).Ask(Line(line)));

    [Fact]
    public async Task Answers_notes_and_empty_lines_need_no_answer()
    {
        var agent = new Agent(Shop());
        foreach (string line in (string[])["", "  ", """{"jsonrpc":"2.0","id":7,"result":{}}""", """{"jsonrpc":"2.0","id":7,"error":{"code":1,"message":"No"}}""", """{"jsonrpc":"2.0","method":"notifications/progress"}""",
            """{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":99}}""", """{"jsonrpc":"2.0","method":"notifications/cancelled"}""", """{"jsonrpc":"2.0","method":"tools/list"}""", "[]"]) agent.Say(line);
        Assert.Equal("""{"jsonrpc":"2.0","id":1,"result":{}}""", await agent.Ask("""{"jsonrpc":"2.0","id":1,"method":"ping"}"""));
    }

    [Fact]
    public async Task Several_messages_can_stand_in_one_line()
    {
        var agent = new Agent(Shop());
        Assert.Equal("""{"jsonrpc":"2.0","id":1,"result":{}}""", await agent.Ask("""[{"jsonrpc":"2.0","id":1,"method":"ping"},{"jsonrpc":"2.0","method":"notifications/initialized"},{"jsonrpc":"2.0","id":2,"method":"ping"}]"""));
        Assert.Equal("""{"jsonrpc":"2.0","id":2,"result":{}}""", await agent.Hear());
    }

    // ------------------------------------------------------------------ results

    [Fact]
    public async Task A_result_is_what_the_command_writes()
    {
        var agent = new Agent(Shop());
        Assert.Equal("""{"content":[{"type":"text","text":"✓ 1 x --count=5"}]}""", await agent.Call("add", """{"name":"--count=5"}"""));
        Assert.Equal("""{"content":[{"type":"text","text":"Done. It wrote nothing."}]}""", await agent.Call("clean"));
        Assert.Equal("""{"content":[{"type":"text","text":"✓ 2 x closed!"},{"type":"text","text":"Exit code 3: The shop is closed"}],"isError":true}""", await agent.Call("add", """{"name":"closed","count":2.0,"force":true}"""));
        Assert.Equal("""{"content":[{"type":"text","text":"✗ --count must be from 1 to 100, not \"500\".\nHelp: shop add --help"},{"type":"text","text":"Exit code 2"}],"isError":true}""", await agent.Call("add", """{"name":"a","count":500}"""));
    }

    [Fact]
    public async Task Data_comes_as_data_too()
    {
        var agent = new Agent(Shop());
        const string Rows = """[{"name":"Apples","count":3},{"name":"Zoë \"東京\"","count":12}]""";
        string text = "\"" + Rows.Replace("},{", "},\n {").Replace(@"\", @"\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
        string Filled(string json) => Line(json).Replace("TEXT", text).Replace("ROWS", Rows);
        Assert.Equal(Filled("""{"resultType":"complete","content":[{"type":"text","text":TEXT}],"structuredContent":ROWS,SERVER}"""), await agent.Call("list", isNew: true));
        Assert.Equal(Filled("""{"content":[{"type":"text","text":TEXT}],"structuredContent":{"result":ROWS}}"""), await agent.Call("list")); // only an object was allowed there
        Assert.Equal("""{"content":[{"type":"text","text":"{\"name\":\"Leeds\",\"up\":true}"}],"structuredContent":{"name":"Leeds","up":true}}""", await agent.Call("remote_one"));
        Assert.EndsWith(""" "structuredContent":{"result":[[1,2],["a"]]}}""".Trim(), await agent.Call("remote_both"));
        Assert.Contains("""{"type":"text","text":"Two lists:"}""", await agent.Call("remote_both"));
    }

    [Theory]
    [InlineData("Hello\n[1]")] // the program wrote something else too
    [InlineData("[1")]
    [InlineData("")]
    public async Task What_is_no_JSON_stays_a_text(string output)
    {
        var agent = new Agent(Shop(), (_, _, _, _) => Task.FromResult(new ToolOutput(output, [])));
        Assert.DoesNotContain("structuredContent", await agent.Call("list"));
    }

    [Fact]
    public async Task A_command_without_the_option_gives_only_text()
    {
        var agent = new Agent(UI.App("a", "A").Mcp().Command("one", "O", c => c.Do(() => UI.Say("[1]"))));
        Assert.Equal("""{"content":[{"type":"text","text":"[1]"}]}""", await agent.Call("one"));
    }

    [Fact]
    public async Task A_call_that_cannot_begin_is_an_error_of_the_tool()
    {
        var agent = new Agent(Shop(), (_, _, _, _) => throw new InvalidOperationException("The disk is full"));
        Assert.Equal("""{"content":[{"type":"text","text":"The disk is full"}],"isError":true}""", await agent.Call("list"));
        Assert.Equal("""{"content":[{"type":"text","text":"The disk is full"}],"isError":true}""", await agent.Call("list")); // and the server goes on
    }

    // ------------------------------------------------------------------ several calls, and the end

    [Fact]
    public async Task A_cancelled_call_gets_no_answer()
    {
        var began = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var agent = new Agent(Shop(), async (tool, _, _, cancel) =>
        {
            if (tool.Name == "clean") return new ToolOutput("clean", []);
            began.SetResult();
            await Task.Delay(Timeout.Infinite, cancel);
            return new ToolOutput("never", []);
        });
        agent.Say("""{"jsonrpc":"2.0","id":"x","method":"tools/call","params":{"name":"list"}}""");
        await began.Task.WaitAsync(Longest);
        Assert.Equal("""{"content":[{"type":"text","text":"clean"}]}""", await agent.Call("clean")); // the others go on
        agent.Say("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"x","reason":"Not needed any more"}}""");
        Assert.Equal("""{"content":[{"type":"text","text":"clean"}]}""", await agent.Call("clean"));
        agent.Say(null);
        Assert.Empty(await agent.Rest());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_calls_with_the_same_id_can_both_be_ended(bool byAgent)
    {
        int running = 0;
        var began = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var agent = new Agent(Shop(), async (tool, _, _, cancel) =>
        {
            if (tool.Name == "clean") return new ToolOutput("clean", []);
            if (Interlocked.Increment(ref running) == 2) began.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, cancel);
            }
            finally
            {
                Interlocked.Decrement(ref running);
            }

            return new ToolOutput("never", []);
        });
        for (int i = 0; i < 2; i++) agent.Say("""{"jsonrpc":"2.0","id":"x","method":"tools/call","params":{"name":"list"}}""");
        await began.Task.WaitAsync(Longest);
        if (byAgent)
        {
            agent.Say("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"x"}}""");
            for (long start = Environment.TickCount64; Volatile.Read(ref running) > 0 && Environment.TickCount64 - start < Longest.TotalMilliseconds;) await Task.Delay(5);
            Assert.Equal(0, Volatile.Read(ref running));
        }

        agent.Say(null); // the server ends, so nobody is left
        Assert.Empty(await agent.Rest());
        Assert.Equal(0, Volatile.Read(ref running));
    }

    [Fact]
    public async Task Only_so_many_commands_run_at_the_same_time()
    {
        int running = 0, most = 0, places = Math.Max(4, Environment.ProcessorCount), all = places + 20;
        var gate = new Lock();
        using var go = new SemaphoreSlim(0);
        var full = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var agent = new Agent(Shop(), async (_, _, _, _) =>
        {
            lock (gate)
            {
                most = Math.Max(most, ++running);
                if (running == places) full.TrySetResult();
            }

            await go.WaitAsync(CancellationToken.None);
            lock (gate) running--;
            return new ToolOutput("ok", []);
        });
        for (int i = 0; i < all; i++) agent.Say("""{"jsonrpc":"2.0","id":0,"method":"tools/call","params":{"name":"list"}}""".Replace("0,", $"{i},"));
        await full.Task.WaitAsync(Longest);
        go.Release(all);
        var ids = new HashSet<string>();
        for (int i = 0; i < all; i++) ids.Add((await agent.Hear()).Split(',')[1]);
        Assert.Equal(all, ids.Count);
        Assert.Equal(places, most);
    }

    [Fact]
    public async Task What_is_nearly_done_may_end_when_the_agent_goes_away()
    {
        Agent? agent = null;
        agent = new Agent(Shop(), async (_, _, _, _) =>
        {
            await agent!.Left;
            return new ToolOutput("ok", []);
        });
        agent.Say("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"list"}}""");
        agent.Say(null);
        Assert.Equal("""{"jsonrpc":"2.0","id":1,"result":{"content":[{"type":"text","text":"ok"}]}}""", Assert.Single(await agent.Rest()));
    }

    [Theory]
    [InlineData(false)] // the agent goes away, and later it stops the server
    [InlineData(true)] // Ctrl+C, or a stop from the system
    public async Task A_command_that_does_not_end_is_ended_with_the_server(bool byForce)
    {
        var steps = new List<string>();
        TaskCompletionSource began = new(TaskCreationOptions.RunContinuationsAsynchronously), asked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var agent = new Agent(Shop(), async (_, _, over, cancel) =>
        {
            began.SetResult();
            await Task.WhenAny(Task.Delay(Timeout.Infinite, cancel));
            steps.Add("asked to end");
            asked.SetResult();
            await over; // it does not listen
            steps.Add("ended");
            throw new OperationCanceledException(cancel);
        });
        agent.Say("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"list"}}""");
        await began.Task.WaitAsync(Longest);
        if (!byForce)
        {
            agent.Say(null);
            await asked.Task.WaitAsync(Longest);
        }

        agent.Stop();
        Assert.Empty(await agent.Rest());
        Assert.Equal(["asked to end", "ended"], steps);
    }

    /// <summary>A command that takes something back needs its time, also on a busy computer. The server waits for it as long as the agent does.</summary>
    [Fact]
    public async Task A_command_may_clean_up_when_the_agent_goes_away()
    {
        var steps = new List<string>();
        var began = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var agent = new Agent(Shop(), async (_, _, over, cancel) =>
        {
            began.SetResult();
            await Task.WhenAny(Task.Delay(Timeout.Infinite, cancel));
            steps.Add(await Task.WhenAny(over, Task.Delay(1000, CancellationToken.None)) == over ? "ended" : "cleaned up");
            throw new OperationCanceledException(cancel);
        });
        agent.Say("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"list"}}""");
        await began.Task.WaitAsync(Longest);
        agent.Say(null);
        Assert.Empty(await agent.Rest());
        Assert.Equal(["cleaned up"], steps);
    }
}
