using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A wide character has two columns. When one of them gets something else, the other one is empty.</summary>
public sealed class HalfCharacterTests
{
    private static readonly UiStyle Red = UiStyle.Plain.On(UiColor.Red);

    /// <summary>The cells of a row: "&lt;" is the second half of a wide character, "·" is an empty cell.</summary>
    private static string Cells(ScreenBuffer buffer, int row = 0) =>
        string.Concat(Enumerable.Range(0, buffer.Width).Select(x => buffer.ReadCell(x, row)).Select(c => c.IsContinuation ? "<" : c.Rune.Value == 0 ? "·" : c.Text));

    private static ScreenBuffer Wide(string text = "語語語", int width = 8)
    {
        var buffer = ScreenBuffer.Create(width, 1);
        buffer.WriteText(0, 0, text, Red);
        return buffer;
    }

    private static string After(Action<ScreenBuffer> change)
    {
        ScreenBuffer buffer = Wide();
        change(buffer);
        return Cells(buffer);
    }

    [Fact]
    public void Writing_over_one_half_clears_the_other_one()
    {
        Assert.Equal("語<語<語<··", After(_ => { }));
        Assert.Equal(" |語<語<··", After(b => b.WriteText(1, 0, "|", default)));
        Assert.Equal("| 語<語<··", After(b => b.WriteText(0, 0, "|", default)));
        Assert.Equal(" ab 語<··", After(b => b.WriteText(1, 0, "ab", default)));
        Assert.Equal(" 日< 語<··", After(b => b.WriteText(1, 0, "日", default)));
        Assert.Equal(" x語<語<··", After(b => b.WriteCell(1, 0, 'x', default)));
        Assert.Equal("x 語<語<··", After(b => b.WriteCell(0, 0, 'x', default)));
        Assert.Equal(" -- 語<··", After(b => b.FillRun(1, 0, 2, new Rune('-'), default)));
        Assert.Equal(" -- 語<··", After(b => b.Fill(1, 0, 2, 1, new Rune('-'), default)));
        Assert.Equal("    語<··", After(b => b.Fill(1, 0, 2, 1, default, default)));
        Assert.Equal("語<語<語<··", After(b => b.WriteText(0, 0, "語", default)));
        Assert.Equal("語<語<語<··", After(b => b.WriteCell(1, 0, ' ', default, isContinuation: true))); // it belongs to the one before
    }

    [Fact]
    public void The_empty_half_keeps_its_background()
    {
        ScreenBuffer buffer = Wide();
        buffer.WriteText(1, 0, "ab", default);
        Assert.Equal(Red, buffer.ReadCell(0, 0).Style);
        Assert.Equal(Red, buffer.ReadCell(3, 0).Style);
    }

    [Fact]
    public void A_character_of_several_code_points_goes_away_completely()
    {
        ScreenBuffer buffer = Wide("👩‍💻x");
        buffer.WriteText(1, 0, "|", default);
        Assert.Equal(" |x", ScreenText.Plain(buffer));
    }

    [Fact]
    public void What_does_not_fit_at_an_edge_is_left_out()
    {
        ScreenBuffer source = Wide("ab語", 4);
        var right = ScreenBuffer.Create(5, 1);
        right.Copy(source, 2, 0);
        Assert.Equal("··ab·", Cells(right));

        var left = ScreenBuffer.Create(5, 1);
        left.Copy(Wide("語ab", 4), -1, 0);
        Assert.Equal("·ab··", Cells(left));

        var text = ScreenBuffer.Create(5, 1);
        text.WriteText(-1, 0, "語ab", default);
        Assert.Equal(" ab··", Cells(text));
    }

    [Fact]
    public void A_copy_over_half_of_a_character_clears_the_other_half()
    {
        ScreenBuffer target = Wide();
        target.Copy(Wide("ab", 2), 1, 0);
        Assert.Equal(" ab 語<··", Cells(target));
    }

    [Fact]
    public void The_rest_of_the_row_stays_at_its_place_in_the_terminal()
    {
        ScreenBuffer buffer = Wide(width: 12);
        buffer.WriteText(1, 0, "|", default);
        buffer.WriteText(8, 0, "end", default);
        var diff = new FrameDiff();
        diff.Compute(ScreenBuffer.Create(12, 1), buffer, ColorMode.TrueColor);
        var terminal = new TestTerminal(12, 1);
        terminal.Write(diff.Bytes);
        Assert.Equal(" |語語  end", terminal.GetRowText(0));
    }

    [Fact]
    public void A_growing_buffer_has_room_for_everything_behind_a_tab()
    {
        var buffer = ScreenBuffer.Create();
        buffer.WriteText(0, 0, "a\t語 text", default);
        Assert.Equal("a       語 text", ScreenText.Plain(buffer));
    }

    /// <summary>Whatever is drawn over each other: every wide character has all its cells, and the terminal shows the same cells.</summary>
    [Fact]
    public void No_half_stays_behind_after_many_random_changes()
    {
        var random = new Random(7);
        string[] texts = ["a", "語", "ab語c", "👩‍💻", "語語", "x\ty", "می\u200cخ", "│──│", "🇭🇷e\u0301"];
        var buffer = ScreenBuffer.Create(14, 3);
        var shown = ScreenBuffer.Create(14, 3);
        var terminal = new TestTerminal(14, 4);
        for (int i = 0; i < 5_000; i++)
        {
            (int column, int row, string text) = (random.Next(-2, 15), random.Next(3), texts[random.Next(texts.Length)]);
            switch (random.Next(6))
            {
                case 0: buffer.Fill(column, row, random.Next(1, 5), 2, new Rune('.'), default); break;
                case 1: buffer.WriteCell(column, row, '#', default); break;
                case 2: buffer.Erase(column, row, random.Next(1, 4)); break;
                case 3:
                    var part = ScreenBuffer.Create();
                    part.WriteText(random.Next(2), 0, text, default);
                    buffer.Copy(part, column, row);
                    break;
                default: buffer.WriteText(column, row, text, default); break;
            }

            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 14; x++)
                {
                    if (buffer.ReadCell(x, y).IsContinuation) continue;
                    int width = CharacterWidth.Width(buffer.ReadCell(x, y).Text);
                    for (int next = 1; next < width; next++) Assert.True(x + next < 14 && buffer.ReadCell(x + next, y).IsContinuation, $"step {i}: {Cells(buffer, y)}");
                    Assert.False(buffer.ReadCell(x + width, y).IsContinuation, $"step {i}: {Cells(buffer, y)}");
                }
            }

            var diff = new FrameDiff();
            diff.Compute(shown, buffer, ColorMode.TrueColor);
            terminal.Write(diff.Bytes);
            terminal.Write("\e[H");
            Assert.Equal(ScreenText.Plain(buffer), string.Join('\n', terminal.GetRows().Take(3)));
            shown.Clear();
            shown.Copy(buffer, 0, 0);
        }
    }
}
