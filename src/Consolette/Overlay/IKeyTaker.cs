namespace Consolette;

/// <summary>
/// A part of a window that the user can work with. Tab goes from one to the next, and the one with the focus gets the keys. Lists, text fields,
/// tables, a <see cref="Pager"/>, a <see cref="TabBar"/> and sections are such parts already. For a part of your own add this to a <see cref="UiPart"/>:
/// <code>
/// public sealed class Counter : UiPart, IKeyTaker
/// {
///     private int _count;
///     public bool HasFocus { get; set; }
///     public bool TakeKey(ConsoleKeyInfo key) => key.KeyChar == '+' &amp;&amp; ++_count > 0;
///     protected override UiComponent Build() => UI.Line().Text("Count ").Styled($"{_count}", HasFocus ? UI.Theme.AccentStyle : UI.Theme.MutedStyle);
/// }
/// UI.FullScreen(() => new Stack(new Pane(list), new Pane(counter)));
/// </code>
/// Keep the part in a variable. The window finds it in the picture by itself, wherever it stands.
/// </summary>
public interface IKeyTaker
{
    /// <summary>True while the keys go to this part. The window sets it. Draw a cursor or a stronger color only then.</summary>
    bool HasFocus { get; set; }

    /// <summary>Uses one key. Return false when the key means nothing here, so that the window or the program can use it.</summary>
    bool TakeKey(ConsoleKeyInfo key);

    /// <summary>
    /// Uses a click, in a window with <see cref="UiScreen.Mouse"/>. The part has the focus already. Return false when the click means nothing here.
    /// </summary>
    bool TakeClick(UiClick click) => false;

    /// <summary>
    /// Follows the pointer after a click here, as long as the button is down. The last one says that it is over. Return true when the picture changes.
    /// </summary>
    bool TakeDrag(UiDrag drag) => false;

    /// <summary>True while the user writes a text here. Then a letter belongs to the text, also when it is a key of the program.</summary>
    bool IsTyping => false;

    /// <summary>The keys that work here, for the line at the end of the window: <c>[("+", "count")]</c>.</summary>
    IEnumerable<(string Key, string Text)> Keys => [];
}
