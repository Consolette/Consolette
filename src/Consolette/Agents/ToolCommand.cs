using System.Diagnostics;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>The command <c>mcp</c> that a program gets with <c>.Mcp()</c>. An agent starts it and talks to it over its input and output.</summary>
internal static class ToolCommand
{
    private const int LongestOutput = 1_000_000; // signs: more than any agent reads, and a command that never stops writing does not fill the memory

    /// <summary>So long a command has after Ctrl+C.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>Gives a command and those below it the server. The runner knows nothing of it, so a program without it carries nothing of it.</summary>
    public static void Offer(CommandDefinition top)
    {
        var readOnly = new Parameter<bool>(ParameterKind.Flag, "read-only", string.Empty) { HasFallback = true, Says = () => Said("Offers only the commands that change nothing") };
        var command = new CommandDefinition("mcp", string.Empty, top) { Says = () => Said("Offers the commands to AI agents as tools"), IsServer = true, Handler = static (_, _) => new(0) };
        command.Add(readOnly);
        // In front of everything else of the program: what it prints before a command would stand between the messages.
        command.Around = (line, _, work) =>
        {
            if (line.WantsHelp) return work();
            // A forgotten "--" would offer more than somebody wanted.
            if (line.Words.Count > 0) throw new UsageError(Said($"\"{line.Words[0]}\" is one word too many."));
            bool safe = line.IsOn(readOnly);
            List<Tool> tools = Tool.Of(top, safe);
            bool isHere = UI.Output.IsConsole; // a test and a person at a remote terminal have another input than this program
            if (isHere && Console.IsInputRedirected) return RunAsync(top, tools);
            string[] words = [.. command.Chain.Skip(1).Select(c => c.Name), .. safe ? [readOnly.Label] : Array.Empty<string>()];
            Explain(top.Root.Name, words, tools, isHere); // a person wants to know what this is
            return Task.FromResult(0);
        };
        top.Add(command);
    }

    private static async Task<int> RunAsync(CommandDefinition top, List<Tool> tools)
    {
        TerminalDevice.Leave();
        using var stop = new CancellationTokenSource();
        using var signals = new CommandRunner.Signals(stop);
        using Stream output = Console.OpenStandardOutput();
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        var gate = new Lock();
        using var server = new ToolServer(top, tools, CallAsync, Send);
        await server.ServeAsync(input, stop.Token).ConfigureAwait(false);
        return stop.IsCancellationRequested ? CommandRunner.Cancelled : 0;

        void Send(string message)
        {
            byte[] line = Encoding.UTF8.GetBytes(message + "\n");
            lock (gate)
            {
                try
                {
                    output.Write(line);
                    output.Flush();
                }
                catch (IOException)
                {
                    stop.Cancel(); // the agent is gone
                }
            }
        }
    }

    // ------------------------------------------------------------------ one call

    /// <summary>
    /// Starts this program again with these words. So a command does the same as for a person, also one that writes with other programs, breaks or ends
    /// everything, and the server goes on.
    /// </summary>
    private static async Task<ToolOutput> CallAsync(Tool tool, ToolCall call, Task over, CancellationToken cancellationToken)
    {
        (string file, string[] words) = Program();
        var start = new ProcessStartInfo(file, [.. words, .. call.Words]);
        start.Environment["NO_COLOR"] = "1"; // also when the agent or a build server asks for colors
        if (OperatingSystem.IsWindows()) start.Environment.TryAdd("LC_CTYPE", "C.UTF-8"); // all letters, see ConsoleCharset
        start.Environment.TryAdd("COLUMNS", "200"); // no row of a table is broken for a width that nobody has
        foreach ((string name, string value) in call.Secrets) start.Environment[name] = value;
        ProgramRun run = await ProgramRun.Do(start, static _ => { }, cancellationToken, () => Task.WhenAny(over, Task.Delay(Patience, CancellationToken.None)), LongestOutput).ConfigureAwait(false);
        if (!run.Began) return new ToolOutput(string.Empty, [run.Problem], IsError: true);
        string left = run.Left > 0 ? Said($"It wrote {run.Left:N0} characters more, which are not here.") : string.Empty;
        return new ToolOutput(Clean(run.Output), [Clean(run.Errors), left, run.Code == 0 ? string.Empty : tool.Ended(run.Code)], IsError: run.Code != 0);
    }

    /// <summary>How this program was started: by its name, or as <c>dotnet shop.dll</c>.</summary>
    private static (string File, string[] Words) Program()
    {
        string file = Environment.ProcessPath ?? Environment.GetCommandLineArgs()[0];
        return (file, Path.GetFileNameWithoutExtension(file).Equals("dotnet", StringComparison.OrdinalIgnoreCase) ? [Environment.GetCommandLineArgs()[0]] : []);
    }

    /// <summary>The text without the codes for colors that another program has written.</summary>
    private static string Clean(string text)
    {
        text = text.ReplaceLineEndings("\n");
        if (text.AsSpan().ContainsAny('\x1b', '\r')) text = string.Concat(new AnsiText(text).Runs.ConvertAll(run => run.Text));
        return text.TrimEnd();
    }

    // ------------------------------------------------------------------ for a person

    /// <summary>
    /// The place where the shell finds this program. It stays the same after an update, and the file behind it often gets another one.
    /// </summary>
    private static string Place(string file)
    {
        string? first = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder, Path.GetFileName(file))).FirstOrDefault(File.Exists);
        return first is not null && (File.ResolveLinkTarget(first, returnFinalTarget: true)?.FullName ?? first) == file ? first : file;
    }

    /// <summary>What to tell the agent, and which tools it gets. The place of the program is only for somebody who sits at this computer.</summary>
    private static void Explain(string name, string[] words, List<Tool> tools, bool isHere)
    {
        (string file, string[] before) = isHere ? Program() : (name, []);
        var data = new DataWriter();
        data.Object(() =>
        {
            data.Name("mcpServers");
            data.Object(() =>
            {
                data.Name(name);
                data.Object(() =>
                {
                    data.Pair("command", isHere ? Place(file) : file);
                    data.Name("args");
                    data.List([.. before, .. words], data.Text);
                });
            });
        });
        UI.Say(Said("An AI agent starts this command by itself. Its list of servers needs this:"));
        UI.Say();
        // A long place of the program is broken by the terminal and not here, so what somebody copies is still right.
        UiOutput output = UI.Output;
        foreach (Row row in JsonView.From(data.ToString()).Pad(2).RowsFor(100_000)) output.WriteLine(output.LineOf(row));
        UI.Say();
        if (tools.Count == 0)
        {
            UI.Print(UI.Line().Muted(Said("There are no commands that it can use.")));
            return;
        }

        UI.Say(Said("Then it has these tools:"));
        UI.Say();
        var table = new Table("", "", "").ShowHeader(false).Style(TableStyles.Borderless);
        foreach (Tool tool in tools) table.Row(UI.Line().Accent(tool.Name), tool.Help, UI.Line().Muted(tool.IsReadOnly ? Said("changes nothing") : string.Empty));
        UI.Print(table.Pad(2));
    }
}
