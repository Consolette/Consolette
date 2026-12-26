using System.Diagnostics;

namespace Consolette.Cli;

/// <summary>The command that runs another command for many items at the same time.</summary>
internal static class TogetherCommand
{
    private const string Place = "{}";

    /// <summary>What one run wrote, and its exit code.</summary>
    private sealed record Ran(string Item, int Code, string Output, string Errors);

    public static void Add(UiCommand cui) => cui.AddCommand("together", "Runs a command for many items at the same time", c => c
        .Argument<string>("text", "What is going on")
        .Arguments<string>("command", "The command for every line of the pipe, after \"--\"; {} is the place of the item, else it comes last", 1)
        .Option<string?>("file|f", "Read the items from this file instead of the pipe", null).File()
        .Option<int?>("most|m", "How many run at the same time, else as many as the computer has cores, up to 8", null).Check(n => n > 0, "must be more than 0").Called("number")
        .Flag("show", "Also show the output of the commands that worked")
        .Do(Run)
        .Example("ls *.png | cui together Shrinking -- convert {} -resize 50% small/{}", "One bar for all, below it what runs now")
        .Example("cat hosts.txt | cui together Asking --most 20 -- ssh {} uptime > answers.txt", "The output comes in the order of the items")
        .About("Items that fail stay red, and the others go on. Their output comes at the end.")
        .ExitCode(0, "all worked").ExitCode(1, "some failed"));

    private static async Task<int> Run(string text, string[] command, string? file, int? most, bool show, CancellationToken stop)
    {
        string all = Source.Piped(file) ?? throw new UiAppException("The items come through a pipe: one line for each.", 2);
        string[] items = [.. Source.Lines(all).Split('\n').Where(line => line.Trim().Length > 0)];
        if (items.Length == 0) return 0;

        var ran = new Ran?[items.Length];
        UiOutput screen = LiveCommands.Screen;
        try
        {
            await In(screen, () => UI.Together(text, items.Index(), async (item, token) =>
            {
                Ran one = await Start(command, item.Item, token).ConfigureAwait(false);
                ran[item.Index] = one;
                if (one.Code != 0) throw new UiAppException(Reason(one), one.Code); // the line below the bar becomes red
            }, name: item => item.Item, most: most ?? 0, stop)).ConfigureAwait(false);
        }
        catch (AggregateException)
        {
            // The bar has said it. The other items go on.
        }

        NextProgram? next = NextProgram.Find();
        foreach (Ran? one in ran)
        {
            if (one is null) continue;
            if (one.Code != 0) Tell(one);
            else if (next is not null && one.Output.Length > 0 && !next.Write(one.Output)) return NextProgram.EndedCode;
            else if (next is null && show) Tell(one);
        }

        return ran.Any(one => one is not { Code: 0 }) ? 1 : 0;
    }

    private static Task In(UiOutput screen, Func<Task> work) => UI.WriteTo(screen, work);

    /// <summary>The name of the item and what its command wrote, on the error stream.</summary>
    private static void Tell(Ran one)
    {
        string said = (one.Output + (one.Errors.Length > 0 && one.Output.Length > 0 ? "\n" : "") + one.Errors).Trim();
        // One line of an error already stands beside the item.
        if (said.Length > 0 && (one.Code == 0 || said.Contains('\n'))) UI.WriteTo(UiOutput.Error, () => UI.Print(new Stack(UI.Line().Styled(one.Item, UI.Theme.HeadingStyle), UI.Ansi(said))));
    }

    private static string Reason(Ran one) => Source.Lines(one.Errors).Split('\n').Select(Programs.Clean).LastOrDefault(line => line.Trim().Length > 0) ?? $"code {one.Code}";

    private static async Task<Ran> Start(string[] command, string item, CancellationToken stop)
    {
        string[] words = [.. command.Select(word => word.Replace(Place, item, StringComparison.Ordinal))];
        if (words.SequenceEqual(command)) words = [.. words, item];
        using Process process = Programs.Start(words, keyboard: false);
        try
        {
            Task<string> output = process.StandardOutput.ReadToEndAsync(stop), errors = process.StandardError.ReadToEndAsync(stop);
            await process.WaitForExitAsync(stop).ConfigureAwait(false);
            return new Ran(item, process.ExitCode, Source.Lines(await output.ConfigureAwait(false)), Source.Lines(await errors.ConfigureAwait(false)));
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }
}
