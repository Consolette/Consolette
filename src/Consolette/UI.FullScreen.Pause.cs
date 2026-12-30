namespace Consolette;

// The window goes away for a while: another program gets the terminal, for example an editor, or the shell after Ctrl+Z.
public sealed partial class UiScreen
{
    private volatile KeyTurn? _lent; // who has given the terminal to another program. Only the lowest window knows it
    private bool _startsFresh; // nobody knows where the cursor of the normal screen is now

    /// <summary>
    /// Gives the terminal to another program until the result is disposed: <c>using (screen.Pause()) Process.Start("vi", file).WaitForExit();</c>.
    /// Keys and Ctrl+C belong to that program, and what others print waits.
    /// </summary>
    public IDisposable Pause() => Loan.Begin(Writer);

    /// <summary>The window that all the others lie on.</summary>
    internal UiScreen Lowest
    {
        get
        {
            UiScreen screen = this;
            while (screen._outer is { } outer) screen = outer;
            return screen;
        }
    }

    /// <summary>True for the code that has given the terminal to another program. For it there is no window now.</summary>
    private bool IsLentHere => Lowest._lent is { IsHere: true };

    /// <summary>Gives the terminal away until <see cref="TakeBack"/>. What was printed until now stands on the normal screen then.</summary>
    internal void Lend(KeyTurn turn)
    {
        _console?.FlushRest();
        _lent = turn;
        CloseAll();
        for (UiScreen? screen = this; screen is not null; screen = screen._inner)
        {
            if (screen.BringsMouse) screen.Listen(false);
            screen.WriteTexts();
        }

        _session?.Lend();
    }

    internal void TakeBack()
    {
        _session?.TakeBack();
        for (UiScreen? screen = this; screen is not null; screen = screen._inner)
        {
            if (screen.BringsMouse && !screen._isGone) screen.Listen(true);
        }

        (_lent, _startsFresh) = (null, true);
        OpenAll();
    }

    /// <summary>Closes the windows that lie on this one, and then this one. Each of them has its own settings of the terminal.</summary>
    private void CloseAll()
    {
        UiScreen? screen = this;
        while (screen._inner is { } inner) screen = inner;
        for (; screen is not null; screen = screen._outer) screen.Close();
    }

    /// <summary>Opens them again with the picture that they had.</summary>
    private void OpenAll()
    {
        if (_lent is not null) return; // Ctrl+Z and "fg" in the other program
        UiScreen top = this;
        top.Open();
        while (top._inner is { } inner)
        {
            top = inner;
            top.Open();
        }

        top.ShowAgain();
    }
}
