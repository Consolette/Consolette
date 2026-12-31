namespace Consolette;

// A marked text in a field of the window, or marked rows of a table. As long as there are some, Ctrl+C copies them and ends nothing.
public sealed partial class UiScreen
{
    /// <summary>What is marked in the part with the focus, or null.</summary>
    private IMarking? Marked => Focused() is IQuestion { Marking: { IsMarked: true } marked } ? marked : null;

    /// <summary>Ctrl+C. True when something was marked, which is copied now.</summary>
    private bool Copies()
    {
        if (Marked is not { } marked || !Handing(marked.Copies)) return false;
        Wake();
        return true;
    }

    /// <summary>
    /// Called at every look while somebody waits. A signal can have come for what is marked while the program worked, and the next Ctrl+C comes as a
    /// key when <paramref name="reads"/> says that somebody wants one. A question on this window has the keys and a text of its own.
    /// </summary>
    private void KeepMark(bool reads)
    {
        if (_inner is not null || _turn is { HasKeys: false }) return;
        if (reads) CopyKey.Keep(_reader, this, Marked is not null);
        if (CopyKey.IsAsked(this)) Copies();
    }
}
