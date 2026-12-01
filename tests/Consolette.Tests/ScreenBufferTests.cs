using System.Text;
using Consolette.Rendering;
using Consolette.Style;

namespace Consolette.Tests;

public class ScreenBufferTests
{
    [Fact]
    public void WriteText_stores_runes_and_styles()
    {
        var buffer = ScreenBuffer.Create(20, 3);
        UiStyle style = UiStyle.Plain.WithForeground(UiColor.Rgb(10, 20, 30));
        buffer.WriteText(2, 1, "hello", style);

        Assert.Equal('h', buffer.ReadCell(2, 1).Rune.Value);
        Assert.Equal('o', buffer.ReadCell(6, 1).Rune.Value);
        Assert.Equal(style, buffer.ReadCell(2, 1).Style);
    }

    [Fact]
    public void WriteText_clips_at_right_edge()
    {
        var buffer = ScreenBuffer.Create(5, 2);
        buffer.WriteText(3, 0, "abcdef", UiStyle.Plain);
        Assert.Equal('a', buffer.ReadCell(3, 0).Rune.Value);
        Assert.Equal('b', buffer.ReadCell(4, 0).Rune.Value);
        Assert.Equal(0, buffer.ReadCell(5, 0).Rune.Value); // clipped past the right edge
        Assert.Equal(0, buffer.ReadCell(0, 1).Rune.Value); // nothing on other rows
    }

    [Fact]
    public void Wide_characters_take_two_cells_with_continuation()
    {
        var buffer = ScreenBuffer.Create(20, 2);
        buffer.WriteText(0, 0, "日本", UiStyle.Plain);

        Assert.Equal('日', buffer.ReadCell(0, 0).Rune.Value);
        Assert.True(buffer.ReadCell(1, 0).IsContinuation);
        Assert.Equal('本', buffer.ReadCell(2, 0).Rune.Value);
        Assert.True(buffer.ReadCell(3, 0).IsContinuation);
    }

    [Fact]
    public void Wide_character_at_last_column_is_dropped()
    {
        var buffer = ScreenBuffer.Create(3, 2);
        buffer.WriteText(2, 0, "日", UiStyle.Plain); // only one free column
        Assert.Equal(0, buffer.ReadCell(2, 0).Rune.Value);
    }

    [Fact]
    public void Control_characters_never_break_output()
    {
        var buffer = ScreenBuffer.Create(20, 2);
        buffer.WriteText(0, 0, "a\u0007b\u001B[31mc", UiStyle.Plain); // bell and raw escape in user data
        Assert.Equal('a', buffer.ReadCell(0, 0).Rune.Value);
        Assert.Equal('b', buffer.ReadCell(1, 0).Rune.Value); // escape skipped, not written
        Assert.Equal('c', buffer.ReadCell(2, 0).Rune.Value);
    }

    [Fact]
    public void Tabs_expand_to_eight_columns()
    {
        var buffer = ScreenBuffer.Create(20, 2);
        buffer.WriteText(0, 0, "\tx", UiStyle.Plain);
        Assert.Equal('x', buffer.ReadCell(8, 0).Rune.Value);
    }

    [Fact]
    public void Clear_resets_everything()
    {
        var buffer = ScreenBuffer.Create(10, 2);
        buffer.WriteText(0, 0, "abc", UiStyle.Plain.WithBold());
        buffer.Clear();
        Assert.True(buffer.ReadCell(0, 0).IsEmpty);
    }

    [Fact]
    public void Fill_covers_rectangle()
    {
        var buffer = ScreenBuffer.Create(10, 3);
        buffer.Fill(1, 1, 5, 2, new Rune('━'), UiStyle.Plain);
        Assert.Equal('━', buffer.ReadCell(1, 1).Rune.Value);
        Assert.Equal('━', buffer.ReadCell(5, 2).Rune.Value);
        Assert.Equal(0, buffer.ReadCell(6, 1).Rune.Value);
    }

    [Fact]
    public void Create_rejects_invalid_sizes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScreenBuffer.Create(-1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScreenBuffer.Create(10, -1));
    }

    [Fact]
    public void Create_without_sizes_makes_growable_buffer()
    {
        var buffer = ScreenBuffer.Create();
        Assert.Equal(0, buffer.Width);
        Assert.Equal(0, buffer.Height);

        buffer.WriteText(0, 0, "hello", Consolette.Style.UiStyle.Plain);
        Assert.Equal(5, buffer.Width);
        Assert.Equal(1, buffer.Height);

        buffer.WriteText(0, 5, "world", Consolette.Style.UiStyle.Plain);
        Assert.Equal(5, buffer.Width);
        Assert.Equal(6, buffer.Height);

        buffer.WriteText(100, 0, "far", Consolette.Style.UiStyle.Plain);
        Assert.Equal(103, buffer.Width);
        Assert.Equal(6, buffer.Height);
    }
}