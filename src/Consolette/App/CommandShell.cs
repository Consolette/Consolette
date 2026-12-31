using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The own shell of a program: a prompt that runs one command after the other, until "exit" or Ctrl+D. In a pipe every line is a command,
/// so a file with commands works too.
/// </summary>
internal sealed class CommandShell(CommandDefinition root, CommandRunner runner)
{
    private static readonly string[] Ends = ["exit", "quit"];

    public async Task<int> RunAsync(UiOutput errors, CancellationToken outside)
    {
        if (UI.TestKeys is not null) errors = UI.Output; // a test sees everything on its screen
        bool asks, person = TerminalDetection.IsInputInteractive();
        using (PromptTerminal? terminal = PromptTerminal.Open(null, cancellationToken: outside))
        {
            asks = terminal is not null;
            // The first words are for the person and not for a file or a pipe that takes the output of the commands.
            if (asks || person) UI.WriteTo(terminal?.Output ?? PromptTerminal.ForLines(), Greet);
        }

        ShellLine? line = asks ? new ShellLine(root) : null;
        int code = 0;
        bool any = false;
        while (!outside.IsCancellationRequested)
        {
            if ((line is null ? Read(person, outside) : line.Next(outside)) is not { } typed) break;
            string[] words = Words(typed);
            if (words.Length == 0) continue;
            if (words.Length == 1 && IsEnd(root, words[0])) return asks || person ? 0 : code;
            any = true;
            code = await runner.RunAsync(words, errors, outside).ConfigureAwait(false);
            if (code != 0) UI.Output.Teller?.Ended(failed: true);
        }

        if (asks || person) return outside.IsCancellationRequested ? CommandRunner.Cancelled : 0;
        if (!any) UI.Print(CommandHelp.Of(root)); // an empty input, for example of a scheduled job
        return code;
    }

    /// <summary>The words of a line. The name of the program in front is possible, because the help shows it. A line with # says something to people.</summary>
    private string[] Words(string line)
    {
        if (line.AsSpan().TrimStart().StartsWith("#")) return [];
        string[] words = CommandLine.Split(line);
        return words.Length > 1 && root.IsNamed(words[0]) ? words[1..] : words;
    }

    /// <summary>True for "exit" and "quit", when the program has no such command.</summary>
    public static bool IsEnd(CommandDefinition root, string word) => Ends.Contains(word, StringComparer.OrdinalIgnoreCase) && root.Find(word) is null;

    private void Greet()
    {
        UI.Print(UI.Line().Styled(root.Name, UI.Theme.HeadingStyle).Text("  " + root.Help));
        UI.Muted(Said("Type help to see the commands, and exit to leave."));
    }

    /// <summary>A line of a pipe, or of a person whose terminal knows no codes.</summary>
    private string? Read(bool person, CancellationToken cancellationToken)
    {
        UiOutput output = PromptTerminal.ForLines();
        if (person) output.WriteText(root.Shell!.TrimEnd() + " ");
        if (RemoteTerminal.Now is not { } remote) return Console.In.ReadLine();
        using KeyTurn turn = KeyTurn.Take(remote.Keys, isWindow: false, root.Name, cancellationToken);
        return RemoteLine.Read(output, remote.Keys, secret: false, root.Name, cancellationToken);
    }
}
