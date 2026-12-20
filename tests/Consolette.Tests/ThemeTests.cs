using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class ThemeTests
{
    [Fact]
    public void AllBuiltinThemesHaveCompleteDefinitions()
    {
        foreach (var theme in new[] { UiThemes.Aurora, UiThemes.Ember, UiThemes.Lagoon, UiThemes.Classic })
        {
            // Every semantic color must be defined (not the default/none value).
            Assert.NotEqual(default, theme.Accent);
            Assert.NotEqual(default, theme.Secondary);
            Assert.NotEqual(default, theme.Success);
            Assert.NotEqual(default, theme.Warning);
            Assert.NotEqual(default, theme.Error);
            Assert.NotEqual(default, theme.Muted);
            Assert.NotEqual(default, theme.Text);
            Assert.NotNull(theme.Glyphs);
            Assert.NotEmpty(theme.Glyphs.Horizontal);
            Assert.NotEmpty(theme.Glyphs.CheckBoxEmpty);
        }
    }

    [Fact]
    public void AsciiGlyphsContainNoNonAscii()
    {
        foreach (var glyph in new[]
                 {
                     ThemeGlyphs.Ascii.Horizontal, ThemeGlyphs.Ascii.Vertical,
                     ThemeGlyphs.Ascii.TopLeft, ThemeGlyphs.Ascii.TopRight,
                     ThemeGlyphs.Ascii.BottomLeft, ThemeGlyphs.Ascii.BottomRight,
                     ThemeGlyphs.Ascii.TeeRight, ThemeGlyphs.Ascii.TeeLeft,
                     ThemeGlyphs.Ascii.TeeTop, ThemeGlyphs.Ascii.TeeBottom,
                     ThemeGlyphs.Ascii.TreeBranch, ThemeGlyphs.Ascii.TreeEnd, ThemeGlyphs.Ascii.TreeLine,
                     ThemeGlyphs.Ascii.CheckBoxEmpty, ThemeGlyphs.Ascii.CheckBoxChecked,
                     ThemeGlyphs.Ascii.RadioEmpty, ThemeGlyphs.Ascii.RadioSelected,
                 })
        {
            Assert.All(glyph, c => Assert.True(c < 128, $"non-ascii glyph: {glyph}"));
        }
    }

    [Fact]
    public void UnicodeGlyphsUseBoxDrawing()
    {
        Assert.Equal("─", ThemeGlyphs.Unicode.Horizontal);
        Assert.Equal("│", ThemeGlyphs.Unicode.Vertical);
        Assert.Equal("☐", ThemeGlyphs.Unicode.CheckBoxEmpty);
        Assert.Equal("☑", ThemeGlyphs.Unicode.CheckBoxChecked);
    }

    [Fact]
    public void ThemeManagerSwitchAppliesAndRestores()
    {
        var original = ThemeManager.Current;
        try
        {
            ThemeManager.Current = UiThemes.Ember;
            Assert.Same(UiThemes.Ember, ThemeManager.Current);
            using (ThemeManager.Use(UiThemes.Lagoon))
            {
                Assert.Same(UiThemes.Lagoon, ThemeManager.Current);
            }

            Assert.Same(UiThemes.Ember, ThemeManager.Current);
        }
        finally
        {
            ThemeManager.Current = original;
        }

        Assert.Same(original, ThemeManager.Current);
    }

    [Fact]
    public void LightThemeHasLightFlagAndDarkDoesNot()
    {
        Assert.True(UiThemes.Lagoon.IsLight);
        Assert.False(UiThemes.Aurora.IsLight);
        Assert.False(UiThemes.Ember.IsLight);
    }

    [Fact]
    public void WithAsciiGlyphsReplacesGlyphSet()
    {
        var theme = UiThemes.Aurora.WithAsciiGlyphs();
        Assert.Same(ThemeGlyphs.Ascii, theme.Glyphs);
        Assert.Equal(UiThemes.Aurora.Accent, theme.Accent);
    }

    [Fact]
    public void ThemeRendersThroughTestTerminal()
    {
        var terminal = new TestTerminal(80, 24);
        using (ThemeManager.Use(UiThemes.Ember))
        {
            var buffer = ScreenBuffer.Create(80, 24);
            buffer.WriteText(0, 0, "ember", UiThemes.Ember.AccentStyle);
            var diff = new FrameDiff();
            diff.Compute(ScreenBuffer.Create(80, 24), buffer, Consolette.ColorMode.TrueColor);
            terminal.Write(diff.Bytes);
            Assert.Contains("ember", terminal.GetScreenText());
            Assert.Equal(UiThemes.Ember.Accent, terminal.GetStyle(0, 0).Foreground);
        }
    }

    [Fact]
    public void Every_text_of_a_theme_has_enough_contrast()
    {
        var weak = new List<string>();
        foreach (UiTheme theme in UiThemes.All)
        {
            if (theme.Text.Kind != ColorKind.Rgb) continue; // the terminal has its own basic colors
            UiColor page = ScreenText.PageColor(theme);
            foreach ((string name, UiColor color) in new[] { ("text", theme.Text), ("muted", theme.Muted), ("accent", theme.Accent), ("secondary", theme.Secondary), ("success", theme.Success), ("warning", theme.Warning), ("error", theme.Error), ("info", theme.Info) })
                if (UiTheme.Contrast(color, page) < 4.5) weak.Add($"{theme.Name} {name} {UiTheme.Contrast(color, page):0.00}");
        }

        Assert.True(weak.Count == 0, string.Join("\n", weak));
    }
}
