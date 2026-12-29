namespace Consolette;

/// <summary>Shows one view with levels on the whole window until the user closes it, for <c>tree.Browse()</c>.</summary>
internal static class LevelBrowser
{
    public static void Show<TView>(TView view, string title, CancellationToken cancellationToken) where TView : UiComponent, ILevelView
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Only a window can have keys. A mistake in JSON is something to read.
        using PromptTerminal? terminal = UI.Output.IsInteractive && view.HasLevels ? PromptTerminal.Open(null, pipeIsData: true, title, cancellationToken) : null;
        if (terminal is null)
        {
            UI.Print(view);
            return;
        }

        using var screen = new UiScreen(terminal.Output, terminal.Reader, terminal.Turn);
        try
        {
            screen.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return view;
            }, _ => { }, cancellationToken.CanBeCanceled ? TimeSpan.FromMilliseconds(100) : null);
        }
        catch (OperationCanceledException) when (screen.HasEnded || screen.IsCtrlC)
        {
            screen.Dispose();
            throw PromptLoop.Quietly(title);
        }
        catch
        {
            // Not only "using": without a catch the runtime would print the exception on the screen that disappears.
            screen.Dispose();
            throw;
        }
    }
}
