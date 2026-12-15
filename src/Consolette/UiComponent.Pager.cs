namespace Consolette;

public abstract partial class UiComponent
{
    /// <summary>
    /// True for a component that a <see cref="Pager"/> shows as wide as it wants to be, for example a table. The arrows move it sideways.
    /// All others get the width of the window.
    /// </summary>
    internal virtual bool IsWide => false;

    /// <summary>The first rows that stay on the screen while the others move, for example the header of a table.</summary>
    internal virtual int HeadRows(int width) => 0;
}
