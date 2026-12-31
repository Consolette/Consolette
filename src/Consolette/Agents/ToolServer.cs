using System.Text;
using System.Text.Json;

namespace Consolette;

/// <summary>What a command has written, and what went wrong with it.</summary>
/// <param name="Text">Its output.</param>
/// <param name="Notes">Its messages, and what the server has to say about it.</param>
/// <param name="IsError">True when it did not do what it was asked for.</param>
internal sealed record ToolOutput(string Text, string[] Notes, bool IsError = false);

/// <summary>
/// Offers the commands of a program to an AI agent as tools. It speaks the Model Context Protocol over a pipe, one message on each line: the version of
/// July 2026, where every request stands for itself, and the older ones that begin with a handshake.
/// </summary>
internal sealed class ToolServer(CommandDefinition program, IReadOnlyList<Tool> tools, Func<Tool, ToolCall, Task, CancellationToken, Task<ToolOutput>> run, Action<string> send) : IDisposable
{
    private const string Newest = "2026-07-28", Meta = "io.modelcontextprotocol/";
    private const int BrokenJson = -32700, BadRequest = -32600, NoSuchMethod = -32601, BadParams = -32602, NoSuchVersion = -32022;

    /// <summary>So long an agent may keep the list of the tools. They stay the same until the program is started again.</summary>
    private const int Kept = 3_600_000;

    private static readonly string[] Older = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];

    /// <summary>When the agent goes away, the commands get a moment to end by themselves, and then Ctrl+C.</summary>
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(500);

    /// <summary>So long a command may clean up after Ctrl+C. An agent that does not want to wait for it stops the server, most do after two seconds.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>The same when the server was stopped. Whoever did it ends it by force two seconds later, and then nobody could end the commands.</summary>
    private static readonly TimeSpan LastMoment = TimeSpan.FromSeconds(1.5);

    private readonly List<(string Id, CancellationTokenSource Cancel)> _calls = []; // an agent can use an id twice, and both calls have to end
    private readonly HashSet<Task> _running = [];
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _places = new(Math.Max(4, Environment.ProcessorCount)); // so many commands run at the same time
    private readonly TaskCompletionSource _over = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Dispose() => _places.Dispose();

    /// <summary>Answers until the input ends or somebody stops it.</summary>
    public async Task ServeAsync(TextReader input, CancellationToken stop)
    {
        try
        {
            // A read from a pipe cannot be taken back. It is left alone when the program ends.
            while (await input.ReadLineAsync(CancellationToken.None).AsTask().WaitAsync(stop).ConfigureAwait(false) is { } line) Take(line);
            await Task.WhenAny(Running(), Task.Delay(Moment, stop)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Ctrl+C or a stop from the system.
        }

        bool isStopped = stop.IsCancellationRequested;
        CancellationTokenSource[] left;
        lock (_gate) left = [.. _calls.Select(call => call.Cancel)];
        foreach (CancellationTokenSource one in left) one.Cancel();
        await Task.WhenAny(Running(), isStopped ? Task.Delay(LastMoment, CancellationToken.None) : Task.Delay(Patience, stop)).ConfigureAwait(false);
        _over.TrySetResult();
        await Running().ConfigureAwait(false);
    }

    private Task Running()
    {
        lock (_gate) return Task.WhenAll(_running);
    }

    // ------------------------------------------------------------------ messages

    private void Take(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        JsonDocument json;
        try
        {
            json = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            Fail(null, BrokenJson, "This line is no JSON.");
            return;
        }

        using (json)
        {
            if (json.RootElement.ValueKind != JsonValueKind.Array) Take(json.RootElement);
            else foreach (JsonElement one in json.RootElement.EnumerateArray()) Take(one); // several messages at once, as in the version of March 2025
        }
    }

    private void Take(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object)
        {
            Fail(null, BadRequest, "A message is an object.");
            return;
        }

        JsonElement id = Part(message, "id"), parameters = Part(message, "params");
        string? known = id.ValueKind is JsonValueKind.String or JsonValueKind.Number ? id.GetRawText() : null;
        if (Text(message, "method") is not { } method)
        {
            // An answer needs no answer.
            if (Part(message, "result").ValueKind == JsonValueKind.Undefined && Part(message, "error").ValueKind == JsonValueKind.Undefined) Fail(known, BadRequest, "A request needs a method.");
        }
        else if (known is not null) Take(known, method, parameters);
        else if (id.ValueKind != JsonValueKind.Undefined) Fail(null, BadRequest, "An id is a text or a number.");
        else if (method == "notifications/cancelled") Cancel(Part(parameters, "requestId"));
    }

    private void Take(string id, string method, JsonElement parameters)
    {
        JsonElement about = Part(parameters, "_meta");
        string? version = Text(about, Meta + "protocolVersion");
        bool isNew = version is not null && !Older.Contains(version);
        if (isNew && version != Newest)
        {
            Fail(id, NoSuchVersion, "This version of the protocol is not known here.", data =>
            {
                WriteVersions(data, "supported");
                data.Pair("requested", version);
            });
        }
        else if ((isNew || method == "server/discover") && Part(about, Meta + (isNew ? "clientCapabilities" : "protocolVersion")).ValueKind == JsonValueKind.Undefined)
            Fail(id, BadParams, $"The request needs _meta with {Meta}protocolVersion and {Meta}clientCapabilities.");
        else if (method == "tools/call") Call(id, isNew, parameters);
        else if (method == "tools/list") Answer(id, isNew, data =>
        {
            data.Name("tools");
            data.List(tools, tool => tool.Write(data));
            if (isNew) WriteKept(data);
        });
        else if (method == "server/discover") Answer(id, isNew, data =>
        {
            WriteVersions(data, "supportedVersions");
            WriteAbout(data);
            WriteKept(data);
        });
        else if (method == "initialize" && !isNew) Answer(id, isNew, data =>
        {
            data.Pair("protocolVersion", Text(parameters, "protocolVersion") is { } wanted && Older.Contains(wanted) ? wanted : Older[0]);
            WriteAbout(data);
            data.Name("serverInfo");
            WriteName(data);
        });
        else if (method == "ping" && !isNew) Answer(id, isNew, _ => { });
        else Fail(id, NoSuchMethod, $"There is no method {method}.");
    }

    // ------------------------------------------------------------------ calls

    private void Call(string id, bool isNew, JsonElement parameters)
    {
        string? name = Text(parameters, "name");
        JsonElement arguments = Part(parameters, "arguments");
        if (tools.FirstOrDefault(tool => tool.Name == name) is not { } tool)
        {
            Fail(id, BadParams, name is null ? "A call needs the name of a tool." : $"Unknown tool: {name}");
            return;
        }

        if (arguments.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined or JsonValueKind.Null))
        {
            Fail(id, BadParams, "The arguments are an object.");
            return;
        }

        ToolCall call;
        try
        {
            call = tool.Call(arguments);
        }
        catch (UsageError error)
        {
            // An agent reads this and tries again with better values. An error of the protocol it would perhaps never see.
            Answer(id, isNew, data => Write(data, tool, new ToolOutput(string.Empty, [error.Message, error.More ?? string.Empty], IsError: true), isNew));
            return;
        }

        var cancel = new CancellationTokenSource();
        lock (_gate) _calls.Add((id, cancel));
        Task work = Task.Run(() => RunAsync(id, isNew, tool, call, cancel));
        lock (_gate) _running.Add(work);
        _ = work.ContinueWith(
            done =>
            {
                lock (_gate) _running.Remove(done);
            },
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private async Task RunAsync(string id, bool isNew, Tool tool, ToolCall call, CancellationTokenSource cancel)
    {
        ToolOutput? output = null;
        try
        {
            await _places.WaitAsync(cancel.Token).ConfigureAwait(false);
            try
            {
                output = await run(tool, call, _over.Task, cancel.Token).ConfigureAwait(false);
            }
            finally
            {
                _places.Release();
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // Nobody waits for the answer any more, and the protocol wants none.
        }
        catch (Exception error)
        {
            output = new ToolOutput(string.Empty, [error.Message], IsError: true);
        }

        lock (_gate) _calls.Remove((id, cancel));

        if (output is not null && !cancel.IsCancellationRequested) Answer(id, isNew, data => Write(data, tool, output, isNew));
    }

    private void Cancel(JsonElement id)
    {
        if (id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)) return;
        string wanted = id.GetRawText();
        CancellationTokenSource[] calls;
        lock (_gate) calls = [.. _calls.Where(call => call.Id == wanted).Select(call => call.Cancel)];
        foreach (CancellationTokenSource call in calls) call.Cancel();
    }

    /// <summary>What the command has written, as text and, when it is JSON, as data too.</summary>
    private static void Write(DataWriter data, Tool tool, ToolOutput output, bool isNew)
    {
        List<string> texts = [output.Text, .. output.Notes];
        texts.RemoveAll(text => text.Length == 0);
        if (texts.Count == 0) texts.Add(Said("Done. It wrote nothing."));
        data.Name("content");
        data.List(texts, text => data.Object(() =>
        {
            data.Type("text");
            data.Pair("text", text);
        }));
        if (tool.HasData && Documents(output.Text) is { Count: > 0 } all)
        {
            data.Name("structuredContent");
            // The older versions take only an object here.
            if (isNew || all is [{ ValueKind: JsonValueKind.Object }]) WriteAll();
            else data.Object(() =>
            {
                data.Name("result");
                WriteAll();
            });

            void WriteAll()
            {
                if (all.Count == 1) data.Json(all[0]);
                else data.List(all, one => data.Json(one));
            }
        }

        if (output.IsError) data.Pair("isError", true);
    }

    /// <summary>The documents in a text, one after the other. Null when there is something else in it, for example from another program.</summary>
    private static List<JsonElement>? Documents(string text)
    {
        var all = new List<JsonElement>();
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), new JsonReaderOptions { AllowMultipleValues = true, MaxDepth = 256 });
        try
        {
            while (reader.Read()) all.Add(JsonElement.ParseValue(ref reader));
        }
        catch (JsonException)
        {
            return null;
        }

        return all;
    }

    // ------------------------------------------------------------------ answers

    private void Answer(string id, bool isNew, Action<DataWriter> write) => Send(id, "result", data =>
    {
        if (isNew) data.Pair("resultType", "complete");
        write(data);
        if (!isNew) return;
        data.Name("_meta");
        data.Object(() =>
        {
            data.Name(Meta + "serverInfo");
            WriteName(data);
        });
    });

    private void Fail(string? id, int code, string message, Action<DataWriter>? more = null) => Send(id, "error", data =>
    {
        data.Pair("code", code);
        data.Pair("message", message);
        if (more is null) return;
        data.Name("data");
        data.Object(() => more(data));
    });

    private void Send(string? id, string part, Action<DataWriter> write)
    {
        var data = new DataWriter();
        data.Object(() =>
        {
            data.Pair("jsonrpc", "2.0");
            if (id is not null)
            {
                data.Name("id");
                data.Raw(id);
            }

            data.Name(part);
            data.Object(() => write(data));
        });
        send(data.ToString());
    }

    private static void WriteVersions(DataWriter data, string name)
    {
        data.Name(name);
        data.List([Newest, .. Older], data.Text);
    }

    private void WriteAbout(DataWriter data)
    {
        data.Name("capabilities");
        data.Object(() =>
        {
            data.Name("tools");
            data.Object(() => { });
        });
        data.Pair("instructions", program.About is { } about ? $"{program.Help}\n{about.PlainText}" : program.Help);
    }

    private void WriteName(DataWriter data) => data.Object(() =>
    {
        data.Pair("name", program.Root.Name);
        data.Pair("version", program.Root.VersionText);
    });

    private static void WriteKept(DataWriter data)
    {
        data.Pair("ttlMs", Kept);
        data.Pair("cacheScope", "private");
    }

    // ------------------------------------------------------------------ parts of a message

    private static JsonElement Part(JsonElement json, string name) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out JsonElement part) ? part : default;

    private static string? Text(JsonElement json, string name) => Part(json, name) is { ValueKind: JsonValueKind.String } text ? JsonView.Text(text) : null;
}
