using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Runs a command line: reads it, shows help or errors, calls the command.</summary>
internal sealed class CommandRunner(CommandDefinition root)
{
    /// <summary>The exit code after Ctrl+C, as in every shell.</summary>
    public const int Cancelled = 130;

    public async Task<int> RunAsync(string[] args, UiOutput errors, CancellationToken outside)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args is [CommandCompletion.Question, ..])
        {
            UI.Output.WriteText(CommandCompletion.Answer(root, args, Environment.GetEnvironmentVariable));
            return 0;
        }

        StateTeller.App = root.Name;
        _ = UI.Output.Teller; // the time in which the user waits begins now
        foreach (Parameter parameter in root.All.SelectMany(command => command.Parameters)) parameter.Validate();
        // A test of one command line has no keys, so nothing can be asked there.
        if (args.Length == 0 && root.Shell is not null && (UI.TestKeys is not null || errors is not UiRecorder)) return await new CommandShell(root, this).RunAsync(errors, outside).ConfigureAwait(false);
        var line = new CommandLine(root);
        int code;
        try
        {
            code = await RunAsync(line, args, errors, outside).ConfigureAwait(false);
        }
        catch (UiAppException e)
        {
            // What goes wrong belongs on the error stream, so it never gets into a file or a pipe.
            UI.WriteTo(errors, () =>
            {
                UI.Error(e.Message);
                if (e.More is { } more) UI.Muted(more);
                if (e is UsageError) UI.Muted(Said($"Help: {line.Command.FullName} --help"));
            });
            code = e.ExitCode;
        }
        catch (OperationCanceledException e) when (IsQuiet(e))
        {
            code = Cancelled;
        }
        catch (Exception e) when (root.OnError?.Invoke(e) is { } own)
        {
            code = own;
        }
        catch (Exception e) when (PromptLoop.IsWrongAnswer(e))
        {
            UI.WriteTo(errors, () =>
            {
                UI.WrongAnswer(e); // like a wrong option: the program itself is fine
                // A script or an AI agent cannot type an answer. It can write it into its next call, when it knows where.
                if (PromptLoop.Unanswered(e) is { } question && line.CouldAnswer(question is Confirm or Toggle) is { Length: > 0 } others)
                    UI.Muted(Said($"Perhaps this answers it: {string.Join(", ", others)}"));
            });
            code = 2;
        }
        catch (Exception e)
        {
            code = Show(e, errors);
        }

        try
        {
            return root.After?.Invoke(code) ?? code;
        }
        catch (Exception e)
        {
            return Show(e, errors); // the shell of the program goes on
        }
    }

    private static int Show(Exception error, UiOutput errors)
    {
        UI.WriteTo(errors, () => UI.Error(error));
        return 1;
    }

    private async Task<int> RunAsync(CommandLine line, string[] args, UiOutput errors, CancellationToken outside)
    {
        line.Read(args);
        CommandDefinition command = line.Command;
        if (line.CompletionShell is { } shell)
        {
            UI.Output.WriteText(CommandCompletion.Script(root.Name, shell));
            return 0;
        }

        if (line.WantsVersion)
        {
            UI.Say(root.VersionText);
            return 0;
        }

        bool help = line.WantsHelp || (args.Length == 0 && command.Handler is null);
        return await (command.Chain.LastOrDefault(c => c.Around is not null)?.Around is { } around ? around(line, errors, Work) : Work()).ConfigureAwait(false);

        Task<int> Work() => help ? Task.FromResult(Help(command)) : RunAsync(line, command, errors, outside);
    }

    private static int Help(CommandDefinition command)
    {
        UI.Print(CommandHelp.Of(command));
        return 0;
    }

    private static async Task<int> RunAsync(CommandLine line, CommandDefinition command, UiOutput errors, CancellationToken outside)
    {
        if (command.Handler is null)
            throw new UsageError(Said($"\"{command.FullName}\" needs a command."), Said($"Possible: {string.Join(", ", command.Commands.Where(c => !c.IsHidden).Select(c => c.Name))}"));

        CommandValues values = line.Resolve(Environment.GetEnvironmentVariable);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(outside);
        using var signals = command.HandlesCancel && errors is not UiRecorder ? new Signals(cancel) : null;
        try
        {
            foreach (var before in command.Chain.SelectMany(c => c.Before)) await before(values).ConfigureAwait(false);
            return await command.Handler(values, cancel.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return Cancelled;
        }
    }

    /// <summary>
    /// True when somebody wanted the end: Esc in a question, or a program that throws this exception by itself. A server
    /// that does not answer in time throws the same kind of exception, and that is an error the user must see.
    /// </summary>
    private static bool IsQuiet(OperationCanceledException error) =>
        PromptLoop.IsFromUser(error) || (!error.CancellationToken.CanBeCanceled && error.InnerException is not TimeoutException);

    /// <summary>The first Ctrl+C (or a stop from the system) asks the command to end. The second one ends the program.</summary>
    internal sealed class Signals : IDisposable
    {
        private readonly PosixSignalRegistration[] _all = [];
        private readonly RemoteStop? _remote;

        public Signals(CancellationTokenSource cancel)
        {
            _remote = RemoteStop.For(cancel, goesOn: true);
            if (_remote is not null) return;
            _all = [PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop), PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop)];

            void Stop(PosixSignalContext signal)
            {
                if (cancel.IsCancellationRequested) return;
                signal.Cancel = true;
                cancel.Cancel();
            }
        }

        public void Dispose()
        {
            _remote?.Dispose();
            foreach (PosixSignalRegistration signal in _all) signal.Dispose();
        }
    }
}
