using System.Diagnostics;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

// Errors that nobody catches.
public static partial class UI
{
    private static Action<ExceptionView>? _errorLook;
    private static int _catchesErrors, _crashedThread;

    /// <summary>
    /// The first line of a program: from now on an error that nobody catches is shown in the look of <see cref="ExceptionView"/> on the
    /// error stream, and the program ends with exit code 1. It works for every thread, and also while something moves.
    /// <c>UI.CatchErrors(e => e.Code().Hide("Dapper"))</c> says how errors look, also in <see cref="Error(Exception)"/> and <see cref="App"/>.
    /// With a debugger nothing changes, so that it can stop at the error.
    /// </summary>
    public static void CatchErrors(Action<ExceptionView>? look = null)
    {
        _errorLook = look;
        if (Interlocked.Exchange(ref _catchesErrors, 1) == 0) AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject);
    }

    /// <summary>An error with the look of <see cref="CatchErrors"/>.</summary>
    internal static ExceptionView ErrorView(Exception error)
    {
        var view = new ExceptionView(error);
        _errorLook?.Invoke(view);
        return view;
    }

    private static void Crash(object error)
    {
        if (Debugger.IsAttached) return;
        int thread = Environment.CurrentManagedThreadId, first = Interlocked.CompareExchange(ref _crashedThread, thread, 0);
        if (first == thread) return; // the end of the program fails too, that is for .NET
        if (first != 0) Thread.Sleep(Timeout.Infinite); // another thread already ends the program

        // Ctrl+C and a cancelled question are no errors. A web request that takes too long is one.
        if (error is OperationCanceledException { InnerException: not TimeoutException }) Environment.Exit(130);

        // Everything that moves and a full screen give the terminal back at the end of the program. The error comes after them.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => WriteCrash(error);
        Environment.Exit(1);
    }

    private static void WriteCrash(object error)
    {
        try
        {
            UiOutput output = UiOutput.Error;
            string text = Capture(() => Print(error is Exception known ? ErrorView(known) : new ExceptionView(new InvalidOperationException(error.ToString()))), output.Width, output.Colors);
            text = (output.IsInteractive && !Plain ? UiOutput.FreshLine(output.Width) : string.Empty) + text.ReplaceLineEndings(Environment.NewLine);
            if (output.Stage is { KeepsText: true }) output.WriteRaw(Encoding.UTF8.GetBytes(text)); // no next picture comes any more
            else output.WriteText(text);
        }
        catch (Exception)
        {
            Console.Error.WriteLine(error); // the look of the program fails, or there is no console
        }
    }
}
