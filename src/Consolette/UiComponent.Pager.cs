namespace Consolette;

public partial class UiComponent
{
    /// <summary>
    /// True for a component that a <see cref="Pager"/> shows as wide as it wants to be, for example a table. The arrows move it sideways.
    /// All others get the width of the window.
    /// </summary>
    internal virtual bool IsWide => false;

    /// <summary>
    /// Lets the user scroll the component in its area of a window: <c>screen["main"].Show(text.Scroll())</c>. The arrows, the wheel of the mouse and
    /// PgUp and PgDn move it, and / looks for a text. What the component shows can change at any time. Keep the result in a variable, because it knows
    /// the place where the user is. A <see cref="LogView"/> begins at its end and follows the new lines until the user goes up.
    /// </summary>
    public Pager Scroll()
    {
        Pager pager = new Pager(this).Style(PagerStyles.Bare).Rereads();
        return GrowsAtEnd ? pager.Follow() : pager;
    }

    /// <summary>What a <see cref="Pager"/> shows of this component, when that is more than it shows by itself.</summary>
    internal virtual UiComponent ToRead => this;

    /// <summary>True for something that gets new lines at its end, such as a log. The user begins there and sees them come.</summary>
    internal virtual bool GrowsAtEnd => false;

    /// <summary>
    /// Its headings as a list to choose from, with the cursor at this one. The owner shows it in its own picture and gives it the keys and the clicks. Only a
    /// text that has headings makes it, so a native program without such a text does not carry the list.
    /// </summary>
    internal virtual UiComponent? HeadingList(IKeyTaker owner, MarkdownPlace here, Action<MarkdownPlace> onAnswer) => null;

    /// <summary>The first rows that stay on the screen while the others move, for example the header of a table.</summary>
    internal virtual int HeadRows(int width) => 0;
}
