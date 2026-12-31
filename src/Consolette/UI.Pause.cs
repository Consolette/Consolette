using Consolette.Rendering;

namespace Consolette;

public static partial class UI
{
    /// <summary>
    /// Gives the terminal to another program until the result is disposed, also from a full screen:
    /// <c>using (UI.Pause()) Process.Start("vi", file).WaitForExit();</c>. Then everything is there as before.
    /// </summary>
    public static IDisposable Pause() => Loan.Begin(Output);
}

/// <summary>
/// Another program has the terminal until this is disposed: the window is closed, nothing moves, nobody reads a key, and what others write
/// waits. For the code that has asked for it, and for all that it starts, it is as if nothing had been there before: it can print, ask, show
/// something that moves and open a window.
/// </summary>
internal sealed class Loan : IDisposable
{
    private readonly KeyTurn _turn;
    private readonly UiOutput _output;
    private readonly UiScreen? _screen;
    private readonly LiveStage? _stage;
    private bool _stops;
    private int _ended;

    private Loan(KeyTurn turn, UiOutput output)
    {
        (_turn, _screen) = (turn, (GuideOutput.Without(output) as UiScreen.Output)?.Screen.Lowest);
        _output = _screen?.Writer.Below ?? output;
        _stage = _output.Stage;
        turn.TakeBack = Dispose;
    }

    /// <summary>Gives the terminal of this output away. Without a terminal nothing happens.</summary>
    public static IDisposable Begin(UiOutput output)
    {
        if (!output.IsInteractive) return NoPause.Instance;
        object? keys = UiScreen.KeysOf(output);
        KeyTurn turn = KeyTurn.Lend(keys);
        var loan = new Loan(turn, UiScreen.Front(output)); // a window can have come or gone while this waited
        try
        {
            loan.Start(isConsole: keys is null);
            return loan;
        }
        catch
        {
            loan.Dispose();
            throw;
        }
    }

    private void Start(bool isConsole)
    {
        _stage?.Lend(_turn, _output);
        _screen?.Lend(_turn);
        if (isConsole) ShellStop.Lend();
        _stops = isConsole;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _ended, 1) != 0) return;
        _turn.EndForgotten();
        _turn.WaitForOthers();
        if (_stops) ShellStop.TakeBack();
        _screen?.TakeBack();
        _stage?.TakeBack();
        _output.Title?.Again();
        _output.Teller?.IsHere();
        _turn.Dispose();
    }
}

/// <summary>There is no terminal to give away.</summary>
internal sealed class NoPause : IDisposable
{
    public static NoPause Instance { get; } = new();

    public void Dispose()
    {
    }
}
