using Consolette.Input;
using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;
using Xunit;

namespace Consolette.Tests;

/// <summary>Breaking text into rows, and the components that use it.</summary>
public class TextLayoutTests
{
    private const string Address = "https://example.com/a/very/long/address";

    private static string[] Rows(IUiComponent component, int width)
    {
        var (_, height) = component.Measure(width);
        var buffer = ScreenBuffer.Create(width, height);
        component.RenderComponent(buffer, 0, 0, width, height);
        return RowsOf(buffer);
    }

    private static string[] RowsOf(ScreenBuffer buffer) =>
    [
        .. Enumerable.Range(0, buffer.Height).Select(row => string.Concat(Enumerable.Range(0, buffer.Width)
            .Select(col => buffer.ReadCell(col, row))
            .Where(cell => !cell.IsContinuation)
            .Select(cell => cell.Rune.Value == 0 ? " " : cell.Rune.ToString())).TrimEnd()),
    ];

    [Theory]
    [InlineData("one two three", 7, "one two|three")]
    [InlineData("  - build", 20, "  - build")]
    [InlineData("one\ntwo", 20, "one|two")]
    [InlineData("one\r\n\r\ntwo", 20, "one||two")]
    [InlineData("abcdefgh", 3, "abc|def|gh")]
    [InlineData("a abcdefgh", 4, "a|abcd|efgh")]
    [InlineData("日本語", 4, "日本|語")]
    [InlineData("", 10, "")]
    public void Line_breaks_between_words_and_keeps_everything(string text, int width, string expected)
        => Assert.Equal(expected.Split('|'), Rows(UI.Line(text), width));

    [Fact]
    public void Runs_that_touch_are_one_word_and_keep_their_styles()
    {
        var line = UI.Line("see ").Accent("db").Text("-prod");
        Assert.Equal(["see", "db-prod"], Rows(line, 8));

        var buffer = ScreenBuffer.Create(8, 2);
        line.RenderComponent(buffer, 0, 0, 8, 2);
        Assert.Equal(ThemeManager.Current.AccentStyle, buffer.ReadCell(1, 1).Style);
        Assert.Equal(ThemeManager.Current.TextStyle, buffer.ReadCell(2, 1).Style);
    }

    [Theory]
    [InlineData(80)]
    [InlineData(24)]
    [InlineData(12)]
    public void Pane_keeps_its_border_and_every_character(int width)
    {
        string[] rows = Rows(new Pane { Title = "A rather long title for a small pane" }.WithContent("See " + Address), width);
        Assert.All(rows, row => Assert.Equal(width, row.Length));
        Assert.All(rows[1..^1], row => Assert.True(row[0] == '│' && row[^1] == '│'));
        Assert.Contains(Address, string.Concat(rows[1..^1].Select(row => row.Trim('│', ' '))));
    }

    [Fact]
    public void Pane_without_border_shows_its_content()
        => Assert.Equal(["only the text"], Rows(new Pane().WithBorder(false).WithContent("only the text"), 40));

    [Fact]
    public void Own_colors_of_a_pane_win()
    {
        UiStyle red = UiStyle.Plain.WithForeground(ThemeManager.Current.Error);
        var pane = new Pane { Title = "T" }.WithTitleStyle(red).WithBorderStyle(red).WithContent("x");
        var buffer = ScreenBuffer.Create(20, 3);
        pane.RenderComponent(buffer, 0, 0, 20, 3);
        Assert.Equal(red, buffer.ReadCell(0, 0).Style);
        Assert.Equal(red, buffer.ReadCell(3, 0).Style);
    }

    [Theory]
    [InlineData(80)]
    [InlineData(24)]
    public void Confirm_never_cuts_the_question(int width)
    {
        var confirm = new Confirm { Prompt = "Open " + Address + " now?" };
        var (_, height) = confirm.Measure(width);
        var buffer = ScreenBuffer.Create(width, height);
        confirm.RenderComponent(buffer, 0, 0, width, height);
        string all = string.Concat(RowsOf(buffer)).Replace(" ", "");
        Assert.Contains(Address, all);
        Assert.Matches(@"\[(Y/n|y/N)\]$", all);
    }

    [Fact]
    public void Growing_buffer_is_the_same_as_one_with_a_fixed_size()
    {
        var grown = ScreenBuffer.Create();
        var full = ScreenBuffer.Create(30, 200);
        foreach (ScreenBuffer buffer in new[] { grown, full })
        {
            for (int row = 0; row < 200; row++) buffer.WriteText(row % 20, row, $"row {row}", UiStyle.Plain);
            buffer.WriteText(28, 3, "xy", UiStyle.Plain);
            buffer.Fill(2, 2, 5, 3, new System.Text.Rune('#'), UiStyle.Plain);
        }

        Assert.Equal((30, 200), (grown.Width, grown.Height));
        Assert.Equal(RowsOf(full), RowsOf(grown));

        var fromGrown = new FrameDiff();
        var fromFull = new FrameDiff();
        fromGrown.Compute(ScreenBuffer.Create(30, 200), grown, ColorMode.TrueColor);
        fromFull.Compute(ScreenBuffer.Create(30, 200), full, ColorMode.TrueColor);
        Assert.Equal(fromFull.Bytes.ToArray(), fromGrown.Bytes.ToArray());
    }

    [Fact]
    public void Growing_buffer_does_not_waste_memory()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var buffer = ScreenBuffer.Create();
        for (int row = 0; row < 100; row++) buffer.WriteText(0, row, "short", UiStyle.Plain);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 2_000_000);
    }
}
