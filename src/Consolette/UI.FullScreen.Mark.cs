namespace Consolette;

// A marked text in a field of the window. As long as there is one, Ctrl+C copies it and ends nothing.
public sealed partial class UiScreen
{
    /// <summary>The text of the field with the focus, when a part of it is marked.</summary>
    private LineEditor? Marked => Focused() is IQuestion { Edited: { IsMarked: true } text } ? text : null;

    /// <summary>Ctrl+C. True when a text was marked, which is copied now.</summary>
    private bool Copies()
    {
        if (Marked is not { } text || !Handing(text.Copies)) return false;
        Wake();
        return true;
    }

    /// <summary>
    /// Called at every look while somebody waits. A signal can have come for the marked text while the program worked, and the next Ctrl+C comes as a
    /// key when <paramref name="reads"/> says that somebody wants one. A question on this window has the keys and a text of its own.
    /// </summary>
    private void KeepMark(bool reads)
    {
        if (_inner is not null || _turn is { HasKeys: false }) return;
        if (reads) CopyKey.Keep(_reader, this, Marked is not null);
        if (CopyKey.IsAsked(this)) Copies();
    }
}
