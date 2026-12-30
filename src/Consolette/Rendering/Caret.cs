namespace Consolette.Rendering;

/// <summary>
/// The place where the user types. A field paints it as a cell with swapped colors, and that cell carries a mark through frames, panes
/// and wrapped rows. A terminal gets its real cursor there instead: the window of an input method for Chinese, Japanese or Korean opens
/// at the real cursor, and screen readers and magnifiers follow it.
/// </summary>
internal static class Caret
{
    public const string Hide = "\e[?25l", Show = "\e[?25h";

    /// <summary>The look of the character under the cursor in a picture.</summary>
    public static UiStyle Style(UiTheme theme) => On(theme.TextStyle);

    /// <summary>The same for a character that looks like this without the cursor.</summary>
    public static UiStyle On(UiStyle style) => style.Reverse(!style.IsReverse).WithCaret(true);

    /// <summary>
    /// Finds the place and gives its cell the colors that it has without the cursor, because the terminal draws that itself. The same picture can come
    /// here again. Null: nobody types here.
    /// </summary>
    public static (int Column, int Row)? Take(ScreenBuffer frame)
    {
        int at = Find(frame);
        if (at < 0) return null;
        UiStyle style = frame.Cells[at].Style;
        if (!style.IsCaretTaken) frame.Cells[at].Style = style.Reverse(!style.IsReverse).WithCaret(true, taken: true);
        return (at % frame.Width, at / frame.Width);
    }

    /// <summary>Something lies on this picture and takes the keys, so its own field only looks like one.</summary>
    public static void Forget(ScreenBuffer frame)
    {
        int at = Find(frame);
        if (at >= 0) frame.Cells[at].Style = frame.Cells[at].Style.WithCaret(false);
    }

    private static int Find(ScreenBuffer frame)
    {
        ReadOnlySpan<Cell> cells = frame.Cells.AsSpan(0, frame.Width * frame.Height);
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i].IsCaret) return i;
        }

        return -1;
    }
}
