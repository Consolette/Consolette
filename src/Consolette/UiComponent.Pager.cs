namespace Consolette;

public abstract partial class UiComponent
{
    /// <summary>
    /// True for a component that a <see cref="Pager"/> shows as wide as it wants to be, for example a table. The arrows move it sideways.
    /// All others get the width of the window.
    /// </summary>
    internal virtual bool IsWide => false;

    /// <summary>
    /// Lets the user scroll the component in its area of a window: <c>screen["main"].Show(text.Scroll())</c>. The arrows, the wheel of the mouse and
    /// PgUp and PgDn move it, and / looks for a text. What the component shows can change at any time. Keep the result in a variable, because it knows
    /// the place where the user is.
    /// </summary>
    public Pager Scroll() => new Pager(this).Style(PagerStyles.Bare).Rereads();

    /// <summary>The first rows that stay on the screen while the others move, for example the header of a table.</summary>
    internal virtual int HeadRows(int width) => 0;
}
