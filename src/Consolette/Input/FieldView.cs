using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;

namespace Consolette.Input;

/// <summary>
/// Shows one line of editable text in a fixed number of columns. When the text is longer, the
/// view scrolls sideways so that the cursor is always visible, and <c>…</c> marks every side
/// where text is hidden. Shared by all controls with a text field.
/// </summary>
internal static class FieldView
{
    /// <summary>One visible character: its text, its columns and where it starts in the string.</summary>
    private readonly record struct Item(string Text, int Width, int Start);

    /// <param name="cursor">Index in <paramref name="text"/> (a char index, like the caret of a string), or -1 for no cursor.</param>
    /// <param name="scroll">The first visible character. The control keeps it between two frames,
    /// so the text stands still while the cursor moves inside the visible part.</param>
    public static void Write(ScreenBuffer buffer, int x, int y, int room, string text, int cursor,
        ref int scroll, UiStyle textStyle, UiStyle cursorStyle)
    {
        room = Math.Min(room, buffer.Width - x);
        if (room <= 0) return;

        List<Item> items = Split(text);
        int at = cursor < 0 ? -1 : items.FindLastIndex(item => item.Start <= cursor);
        if (cursor >= text.Length || (cursor >= 0 && items.Sum(item => item.Width) > room))
        {
            // Behind the last character the cursor stands on a blank of its own. A text that scrolls
            // always has this blank, so it does not jump when the cursor leaves the end.
            items.Add(new Item(" ", 1, text.Length));
            if (cursor >= text.Length) at = items.Count - 1;
        }

        int first = 0;
        int last = items.Count - 1;
        if (items.Sum(item => item.Width) > room)
        {
            first = Math.Clamp(scroll, 0, items.Count - 1);
            if (at >= 0 && at < first) first = at;
            while (first < at && LastVisible(items, first, room) < at) first++;
            while (first > 0 && LastVisible(items, first - 1, room) == items.Count - 1) first--;
            last = LastVisible(items, first, room);
        }

        scroll = first;
        int column = x;
        if (first > 0 && last >= first) buffer.WriteText(column++, y, "…", textStyle);
        for (int i = first; i <= last; i++)
        {
            buffer.WriteText(column, y, items[i].Text, i == at ? cursorStyle : textStyle);
            column += items[i].Width;
        }

        if (last >= first && last < items.Count - 1) buffer.WriteText(column, y, "…", textStyle);
        if (last < first && at >= 0) buffer.WriteText(x, y, "…", cursorStyle); // no room for even one character
    }

    /// <summary>The next character position to the left (-1) or right (+1): never inside an emoji
    /// and never between a letter and its accent.</summary>
    public static int Step(string text, int cursor, int direction)
    {
        List<Item> items = Split(text);
        if (direction < 0)
        {
            int before = items.FindLastIndex(item => item.Start < cursor);
            return before < 0 ? 0 : items[before].Start;
        }

        int after = items.FindIndex(item => item.Start > cursor);
        return after < 0 ? text.Length : items[after].Start;
    }

    private static int LastVisible(List<Item> items, int first, int room)
    {
        int used = first > 0 ? 1 : 0;
        int last = first - 1;
        for (int i = first; i < items.Count; i++)
        {
            int marker = i < items.Count - 1 ? 1 : 0;
            if (used + items[i].Width + marker > room) break;
            used += items[i].Width;
            last = i;
        }

        return last;
    }

    private static List<Item> Split(string text)
    {
        var items = new List<Item>(text.Length + 1);
        int start = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            int width = CharacterWidth.Width(rune);
            if (width == 0 && items.Count > 0)
            {
                items[^1] = items[^1] with { Text = items[^1].Text + rune };
            }
            else
            {
                items.Add(new Item(rune.ToString(), Math.Max(1, width), start));
            }

            start += rune.Utf16SequenceLength;
        }

        return items;
    }
}
