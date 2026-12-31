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
    /// An answer from a pipe that is wrong or missing is one line without a place in the code: it is a mistake in the input, not in the program.
    /// With a debugger nothing changes, so that it can stop at the error.
    /// </summary>
    public static void CatchErrors(Action<ExceptionView>? look = null)
    {
        _errorLook = look;
        if (Interlocked.Exchange(ref _catchesErrors, 1) == 0) AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject);
    }

    /// <summary>The program says that something went wrong. When it ends with an error, the tab of the terminal shows the reason.</summary>
    private static void HasFailed(string why) => Output.Teller?.Failed(why);

    /// <summary>An error with the look of <see cref="CatchErrors"/>.</summary>
    internal static ExceptionView ErrorView(Exception error)
    {
        var view = new ExceptionView(error);
        _errorLook?.Invoke(view);
        return view;
    }

    /// <summary>Ctrl+C and a cancelled question are no errors, so the program ends without a word. A web request that takes too long is one.</summary>
    internal static bool IsCancelled(object error) => error is OperationCanceledException { InnerException: not TimeoutException } cancelled
        && (Volatile.Read(ref _catchesErrors) != 0 || PromptLoop.IsFromUser(cancelled));

    private static void Crash(object error)
    {
        if (Debugger.IsAttached) return;
        int thread = Environment.CurrentManagedThreadId, first = Interlocked.CompareExchange(ref _crashedThread, thread, 0);
        if (first == thread) return; // the end of the program fails too, that is for .NET
        if (first != 0) Thread.Sleep(Timeout.Infinite); // another thread already ends the program

        if (IsCancelled(error)) Environment.Exit(130);

        if (error is Exception { Message: var why }) UiOutput.Error.Teller?.Failed(why);

        // Everything that moves and a full screen give the terminal back at the end of the program. The error comes after them.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => WriteCrash(error);
        Environment.Exit(1);
    }

    /// <summary>An answer that is wrong or missing. In a pipe or a log it stays one line, also a long one.</summary>
    internal static void WrongAnswer(Exception error, bool wide = true)
    {
        HasFailed(error.Message);
        Output.Print(new StatusIndicator().Style(Signs).Error(error.Message), wide);
    }

    private static void ShowCrash(object error, bool wide)
    {
        if (error is not Exception known) Print(new ExceptionView(new InvalidOperationException(error.ToString())));
        else if (PromptLoop.IsWrongAnswer(known)) WrongAnswer(known, wide); // a mistake in the input, so no place in the code helps
        else Print(ErrorView(known));
    }

    private static void WriteCrash(object error)
    {
        try
        {
            UiOutput output = UiOutput.Error;
            string text = Capture(() => ShowCrash(error, wide: !output.IsInteractive), output.Width, output.Colors);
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
