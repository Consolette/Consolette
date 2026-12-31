namespace Consolette;

// What is shown can change, on every thread. The windows that show it hear of it.
public partial class UiComponent
{
    private UiScreen[]? _windows; // those that have drawn the component since its last change

    /// <summary>
    /// This window draws the component now. It has to say so before the data is read: then the change of another thread is in this picture, or the window
    /// hears of it.
    /// </summary>
    internal void AppearsIn(UiScreen window)
    {
        while (true)
        {
            UiScreen[]? known = Volatile.Read(ref _windows);
            foreach (UiScreen one in known ?? [])
                if (one == window) return;
            // People in the browser can look at the same component, so there can be several windows. Those that are closed are forgotten here.
            UiScreen[] all = known is null ? window.Itself : [.. Array.FindAll(known, static one => !one.IsGone), window];
            if (Interlocked.CompareExchange(ref _windows, all, known) == known) return;
        }
    }

    /// <summary>The same for the window that is drawn at this moment, when there is one.</summary>
    private protected void Appears()
    {
        if (UiScreen.Drawing is { } window) AppearsIn(window);
    }

    /// <summary>
    /// The component looks different now, so every window that shows it draws it again. Every thread can say it. A window hears it only once until its next
    /// picture, so a thousand changes cost nothing, and what is not seen any more does not wake anybody.
    /// </summary>
    private protected void Wake()
    {
        if (Volatile.Read(ref _windows) is null) return;
        foreach (UiScreen window in Interlocked.Exchange(ref _windows, null) ?? [])
            if (!window.Wake()) AppearsIn(window); // the window itself has changed it while it draws, so it still waits for the others
    }
}
