using System.Text;
using Consolette.Input;
using Consolette.Rendering;
using Consolette.Text;
using Xunit;

namespace Consolette.Tests;

/// <summary>
/// What a user sees in a text field: always exactly one cursor, on the right character, and …
/// exactly on the sides where text is hidden. Checked for every cursor position.
/// </summary>
public sealed class TextBoxViewportTests
{
    private const string Mixed = "ab😀cđžℓ😀😀mnopqrstuvwxyz";

    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    private static TextBox Typed(string text)
    {
        var box = new TextBox();
        box.Focus();
        foreach (char c in text) box.HandleKey(new ConsoleKeyInfo(c, ConsoleKey.A, false, false, false));
        return box;
    }

    private static (string Row, List<int> Cursors, ScreenBuffer Buffer) Draw(Action<ScreenBuffer> render, int room)
    {
        // Wider than the field, so that everything drawn outside of it is found.
        var buffer = ScreenBuffer.Create(room + 5, 1);
        render(buffer);
        var row = new StringBuilder();
        var cursors = new List<int>();
        for (int x = 0; x < buffer.Width; x++)
        {
            Cell cell = buffer.ReadCell(x, 0);
            if (x >= room) Assert.True(cell.IsEmpty, $"cell {x} is outside of the field of {room} columns");
            if (cell.Style.IsReverse && !cell.IsContinuation) cursors.Add(x);
            if (!cell.IsContinuation) row.Append(cell.Rune.Value == 0 ? " " : cell.Rune.ToString());
        }

        return (row.ToString().TrimEnd(), cursors, buffer);
    }

    private static void Check(TextBox box, int room)
    {
        string text = box.Text;
        int cursor = box.CursorPosition;
        var (row, cursors, buffer) = Draw(b => box.Render(b, 0, 0, room), room);
        string about = $"{text.Length} characters, cursor {cursor}, room {room}: |{row}|";

        Assert.True(cursors.Count == 1, $"{cursors.Count} cursors, {about}");
        string expected = cursor == text.Length ? " " : Rune.GetRuneAt(text, cursor).ToString();
        Assert.True(buffer.ReadCell(cursors[0], 0).Rune.ToString() == expected, $"cursor on the wrong character, {about}");

        string shown = row.Trim('…');
        int at = text.IndexOf(shown, StringComparison.Ordinal);
        Assert.True(at >= 0, $"the row is not a part of the text, {about}");
        int needed = CharacterWidth.Width(text) + (cursor == text.Length ? 1 : 0);
        if (needed <= room)
        {
            Assert.True(row == text, $"the text fits but is not complete, {about}");
        }
        else
        {
            Assert.True(row.StartsWith('…') || text.StartsWith(shown, StringComparison.Ordinal), $"no … on the left, {about}");
            Assert.True(row.EndsWith('…') || text.EndsWith(shown, StringComparison.Ordinal), $"no … on the right, {about}");
            Assert.True(row.StartsWith('…') || row.EndsWith('…'), $"text is hidden without …, {about}");
        }
    }

    [Theory]
    [InlineData(40)]
    [InlineData(20)]
    [InlineData(7)]
    public void The_cursor_is_visible_at_every_position(int room)
    {
        string letters = string.Concat(Enumerable.Range(0, 200).Select(i => (char)(0x100 + i))); // 200 different letters
        foreach (string text in new[] { "", "a", letters[..20], letters[..39], letters[..40], letters[..41], letters, Mixed })
        {
            TextBox box = Typed(text);
            Check(box, room);
            for (int guard = 0; box.CursorPosition > 0 && guard <= text.Length; guard++)
            {
                box.HandleKey(Key(ConsoleKey.LeftArrow));
                Check(box, room);
            }

            Assert.Equal(0, box.CursorPosition);
            for (int guard = 0; box.CursorPosition < text.Length && guard <= text.Length; guard++)
            {
                box.HandleKey(Key(ConsoleKey.RightArrow));
                Check(box, room);
            }

            Assert.Equal(text.Length, box.CursorPosition);
            box.HandleKey(Key(ConsoleKey.Home));
            Check(box, room);
        }
    }

    [Fact]
    public void The_field_follows_a_new_width()
    {
        TextBox box = Typed(new string('x', 30) + "END");
        foreach (int room in new[] { 40, 12, 60, 9, 33, 34 }) Check(box, room);
    }

    [Fact]
    public void The_text_stands_still_while_the_cursor_moves_inside_the_visible_part()
    {
        TextBox box = Typed(string.Concat(Enumerable.Range(0, 200).Select(i => (char)(0x100 + i))));
        string before = Draw(b => box.Render(b, 0, 0, 40), 40).Row;
        for (int i = 0; i < 10; i++) box.HandleKey(Key(ConsoleKey.LeftArrow));
        Assert.Equal(before[..38], Draw(b => box.Render(b, 0, 0, 40), 40).Row[..38]);
    }

    [Fact]
    public void Backspace_and_delete_remove_a_whole_emoji()
    {
        TextBox box = Typed("a😀b😀");
        box.HandleKey(Key(ConsoleKey.Backspace));
        Assert.Equal("a😀b", box.Text);
        box.HandleKey(Key(ConsoleKey.Home));
        box.HandleKey(Key(ConsoleKey.RightArrow));
        box.HandleKey(Key(ConsoleKey.Delete));
        Assert.Equal("ab", box.Text);
    }

    [Fact]
    public void An_empty_field_shows_the_cursor_on_the_placeholder()
    {
        var box = new TextBox().WithPlaceholder("you@example.com and more");
        box.Focus();
        var (row, cursors, _) = Draw(b => box.Render(b, 0, 0, 16), 16);
        Assert.Equal("you@example.com…", row);
        Assert.Equal([0], cursors);
    }

    [Fact]
    public void A_password_scrolls_and_shows_one_cursor()
    {
        var box = new PasswordBox();
        box.Focus();
        foreach (char c in new string('p', 50)) box.HandleKey(new ConsoleKeyInfo(c, ConsoleKey.P, false, false, false));
        var (row, cursors, _) = Draw(b => box.Render(b, 0, 0, 20), 20);
        Assert.Equal("…" + new string('•', 18), row);
        Assert.Equal([19], cursors);
    }

    [Fact]
    public void A_long_question_is_wrapped_and_not_cut()
    {
        TextBox box = Typed("yes").WithLabel("Do you want to delete all old backups now?");
        Assert.Equal(4, box.Rows(20));
        var buffer = ScreenBuffer.Create(20, 4);
        box.Render(buffer, 0, 0, 20);
        string all = string.Concat(Enumerable.Range(0, 4).SelectMany(y => Enumerable.Range(0, 20).Select(x => buffer.ReadCell(x, y).Rune.ToString()))).Replace("\0", " ");
        Assert.Contains("now?", all);
        Assert.Contains("yes", all);
    }
}
