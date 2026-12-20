using Consolette.Rendering;

namespace Consolette.Tests;

public class StyleSequenceTests
{
    [Fact]
    public void Plain_style_uses_shared_reset()
    {
        var seq = StyleSequence.For(UiStyle.Plain, ColorMode.TrueColor);
        Assert.Equal("\x1b[0m", seq.Sequence);
    }

    [Fact]
    public void Builds_true_color_sequence()
    {
        var style = UiStyle.Plain.WithForeground(UiColor.Rgb(1, 2, 3)).WithUnderline();
        var seq = StyleSequence.For(style, ColorMode.TrueColor);
        Assert.Equal("\x1b[0;4;38;2;1;2;3m", seq.Sequence);
    }

    [Fact]
    public void Builds_ansi16_sequence()
    {
        var style = UiStyle.Plain.WithForeground(UiColor.Ansi16(9)); // bright red
        var seq = StyleSequence.For(style, ColorMode.Ansi16);
        Assert.Equal("\x1b[0;91m", seq.Sequence);
    }

    [Fact]
    public void Builds_background_sequence()
    {
        var style = UiStyle.Plain.WithBackground(UiColor.Ansi256(236));
        var seq = StyleSequence.For(style, ColorMode.Ansi256);
        Assert.Equal("\x1b[0;48;5;236m", seq.Sequence);
    }

    [Fact]
    public void Bold_survives_in_color_modes()
    {
        var style = UiStyle.Plain.WithBold().WithForeground(UiColor.Ansi16(1));
        var seq = StyleSequence.For(style, ColorMode.Ansi16);
        Assert.StartsWith("\x1b[0;1;31m", seq.Sequence);
    }

    [Fact]
    public void A_new_link_does_not_copy_all_the_others()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 8_000; i++) Assert.Equal($"https://many.example/{i}", UiStyle.Plain.Link($"https://many.example/{i}").LinkAddress);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(bytes < 8_000 * 1_000, $"{bytes / 8_000} bytes for a link");
    }
}
