using System.Text;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;

namespace Consolette.Showcase.Tests;

/// <summary>Draws the whole catalog in plain mode: no drawing may be left, everything fits, and nothing is empty.</summary>
public sealed class PlainSweepTests : IDisposable
{
    public PlainSweepTests() => UI.Plain = true;

    public void Dispose() => UI.Plain = false;

    public static TheoryData<string> Components => [.. Catalog.Catalog.Components];

    // Lines, blocks, simple shapes, braille dots and the signs for "done" and "failed". Letters and emoji are texts.
    private static bool IsDrawn(Rune c) => c.Value is >= 0x2500 and <= 0x25ff or >= 0x2800 and <= 0x28ff or '✓' or '✔' or '✗' or '✘' or '…' or '→';

    [Theory]
    [MemberData(nameof(Components))]
    public void Every_example_has_a_plain_form(string component)
    {
        UiTheme theme = UiThemes.Aurora.WithAsciiGlyphs();
        foreach (Example example in Catalog.Catalog.ForComponent(component))
        {
            foreach (int width in (int[])[72, 40, 12])
            {
                foreach (ScreenBuffer buffer in example.DrawFrames(theme, width))
                {
                    var text = new StringBuilder();
                    for (int i = 0; i < buffer.Width * buffer.Height; i++)
                    {
                        Rune c = buffer.ReadCell(i % buffer.Width, i / buffer.Width).Rune;
                        if (c.Value != 0) text.Append(c);
                        Assert.False(IsDrawn(c), $"{component}, {example.Name}, width {width}: {c}");
                    }

                    Assert.True(buffer.Width <= width, $"{component}, {example.Name}, width {width}: {buffer.Width} columns");
                    Assert.False(example.Steps is null && string.IsNullOrWhiteSpace(text.ToString()), $"{component}, {example.Name}, width {width}: nothing to read");
                }
            }
        }
    }
}
