using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Consolette.Rendering;

namespace Consolette;

// A program as a page in the browser.
public static partial class UI
{
    private static int _watchesErrors;

    /// <summary>
    /// Shows a program in the browser: <c>await UI.Serve(() => Shop.Run())</c> opens a page on this computer where it works as in a terminal, for
    /// several people at the same time. Everybody gets a run of their own, and the program does not change for it. Ctrl+C ends it.
    /// <c>server => server.Network()</c> lets phones and other computers in too, with a secret key in the address.
    /// </summary>
    /// <param name="program">Runs once for everybody who opens the page.</param>
    /// <param name="settings">What can be different, such as the port.</param>
    /// <param name="cancellationToken">Ends it as Ctrl+C does.</param>
    [UnsupportedOSPlatform("browser")]
    public static Task Serve(Action program, Action<UiServer>? settings = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(program);
        return Open(_ =>
        {
            program();
            return null;
        }, settings, cancellationToken);
    }

    /// <summary>Shows a program with "await" in the browser: <c>await UI.Serve(async () => await Shop.RunAsync())</c>.</summary>
    [UnsupportedOSPlatform("browser")]
    public static Task Serve(Func<Task> program, Action<UiServer>? settings = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(program);
        return Open(_ => program(), settings, cancellationToken);
    }

    /// <summary>
    /// The same for a program that wants to know when it should end: <c>await UI.Serve(token => Shop.RunAsync(token))</c>. The token is cancelled
    /// when the person has closed the page, and at the end of the server.
    /// </summary>
    [UnsupportedOSPlatform("browser")]
    public static Task Serve(Func<CancellationToken, Task> program, Action<UiServer>? settings = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(program);
        return Open(program, settings, cancellationToken);
    }

    /// <param name="program">The program of one person. The result is the rest of one with "await".</param>
    /// <param name="settings">What can be different.</param>
    /// <param name="cancellationToken">Ends the server.</param>
    private static async Task Open(Func<CancellationToken, Task?> program, Action<UiServer>? settings, CancellationToken cancellationToken)
    {
        if (RemoteTerminal.Now is not null) throw new InvalidOperationException("A program that runs in a page cannot open another page. Call UI.Serve once, around the whole program.");
        var wanted = new UiServer();
        settings?.Invoke(wanted);
        if (TestKeys is not null || Output is MemoryOutput)
        {
            program(cancellationToken)?.GetAwaiter().GetResult(); // in a test and in a picture there is one person, and nobody opens a page
            return;
        }

        ExecutionContext? here = ExecutionContext.Capture();
        int hints = 0;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop), terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        WatchErrors();
        CatchConsole(); // for all programs at once, so that no writer of the console comes and goes while others write
        ShareThreads(wanted.People);
        try
        {
            var server = new PageServer(wanted, program, Tell);
            await server.Run(address => Welcome(wanted, address), stop.Token).ConfigureAwait(false);
        }
        finally
        {
            LeaveConsole();
        }

        void Stop(PosixSignalContext signal)
        {
            if (stop.IsCancellationRequested) return; // the second one ends the process
            signal.Cancel = true;
            _ = stop.CancelAsync();
        }

        // It comes from a thread of the person, and what is the console there is their page. It is for the console of the server only.
        void Tell(Exception? error)
        {
            if (error is null && (stop.IsCancellationRequested || Interlocked.Exchange(ref hints, 1) != 0)) return; // once is enough
            if (here is null) Show();
            else ExecutionContext.Run(here, _ => Show(), null);

            void Show()
            {
                if (error is not null) Print(ErrorView(error));
                else Warn(Said("The program of somebody who has gone still runs. UI.Serve(token => …) tells it when to end."));
            }
        }
    }

    /// <summary>
    /// The threads of the pool are those of all programs and of the server too. A program can hold one for a long time, for example with a question
    /// after an "await" or with <c>Parallel.ForEach</c>, and a pool that has none left makes only two new ones in a second. With one more for everybody
    /// nobody waits for that. What nobody needs is not made.
    /// </summary>
    private static void ShareThreads(int people)
    {
        ThreadPool.GetMinThreads(out int workers, out int others);
        int wanted = (int)Math.Min(people + (long)Environment.ProcessorCount, short.MaxValue);
        if (workers < wanted) ThreadPool.SetMinThreads(wanted, others);
    }

    /// <summary>Says where the page is.</summary>
    private static void Welcome(UiServer server, string address)
    {
        if (server.Started is { } started)
        {
            started(address);
            return;
        }

        Ok(new StyledLine(server.Name).Text("  ").Link(address, address));
        if (server.Outside is not null)
        {
            if (Output.IsInteractive) Print(new QrCode(address));
            Muted(Said("Everybody with this address can come in. What they type is not encrypted, so use it only in a network that you trust."));
        }

        Muted(Said("Ctrl+C ends it."));
    }

    /// <summary>
    /// An error that nobody catches ends the whole process, for example in a thread or a timer. Here that would be the program of all people, so it
    /// takes only the one that has started the thread or the timer with it.
    /// </summary>
    private static void WatchErrors()
    {
        if (Interlocked.Exchange(ref _watchesErrors, 1) != 0) return;
        // At the end nobody knows any more whose timer it was, but where the error is thrown it is known. The last place counts: several people can get
        // the same error, for example from a task that loads something for all of them.
        var owners = new ConditionalWeakTable<Exception, Visitor>();
        AppDomain.CurrentDomain.FirstChanceException += (_, begun) =>
        {
            if (Visitor.Now is { Fails: not null } person) owners.AddOrUpdate(begun.Exception, person);
        };
        try
        {
            ExceptionHandling.SetUnhandledExceptionHandler(error =>
            {
                if (!owners.TryGetValue(error, out Visitor? person)) return false;
                person.Fails!(error);
                return true;
            });
        }
        catch (InvalidOperationException)
        {
            // The program looks after such errors by itself.
        }
    }
}
