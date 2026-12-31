using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>What a terminal says about itself, and the theme that fits its background.</summary>
public sealed class AutoThemeTests : IDisposable
{
    private readonly UiTheme _before = UI.Theme;

    public void Dispose()
    {
        TerminalQuestion.Test = null;
        while (TypedAhead.Any) TypedAhead.TryTake(out _);
        AutoTheme.Forget();
        UI.Theme = _before;
    }

    private static TerminalAnswers Read(string bytes, out string typed)
    {
        TerminalAnswers answers = TerminalAnswers.Read(Encoding.ASCII.GetBytes(bytes), out byte[] keys);
        typed = Encoding.ASCII.GetString(keys);
        return answers;
    }

    /// <summary>The theme that the program gets when the terminal gives this answer.</summary>
    private static UiTheme ThemeFor(UiTheme wanted, string? answer, params (string, string?)[] variables)
    {
        using var _ = new Variables(variables);
        TerminalQuestion.Test = _ => answer is null ? null : Encoding.ASCII.GetBytes(answer);
        AutoTheme.Forget();
        UI.Theme = wanted;
        return UI.Theme;
    }

    [Theory]
    [InlineData("rgb:1e1e/1e1e/2e2e", "#1e1e2e")]
    [InlineData("rgb:ff/ff/ff", "#ffffff")]
    [InlineData("rgb:f/8/0", "#ff8800")]
    [InlineData("rgba:0000/0000/0000/ffff", "#000000")]
    [InlineData("#1E1E2E", "#1e1e2e")]
    [InlineData("rgb:zz/00/00", null)]
    [InlineData("rgb:00/00", null)]
    [InlineData("white", null)]
    [InlineData("", null)]
    public void A_color_can_be_written_in_many_ways(string text, string? expected) =>
        Assert.Equal(expected is null ? UiColor.None : UiColor.Parse(expected), TerminalAnswers.ColorOf(text));

    [Fact]
    public void Answers_and_typed_keys_are_told_apart()
    {
        TerminalAnswers answers = Read("ab\e]11;rgb:ffff/ffff/ffff\e\\\e[A\e[6;20;10t\e_Gi=31;OK\e\\c\e[?62;4;22c\r", out string typed);
        Assert.Equal(UiColor.Rgb(255, 255, 255), answers.Background);
        Assert.Equal((10, 20), answers.Cell);
        Assert.True(answers is { Kitty: true, Sixel: true, Complete: true });
        Assert.Equal("ab\e[Ac\r", typed);
    }

    [Theory]
    [InlineData("\e_Gi=31;OK\e\\", true, false)]
    [InlineData("\e_Gi=31;OK\e\\\e_Gi=4096,p=1;ENOENT:image not found\e\\", true, true)]
    [InlineData("\e_Gi=31;OK\e\\\e_Gi=4096;ENOENT:No such image\e\\", true, true)]
    [InlineData("\e_Gi=31;OK\e\\\e_Gi=3194880,p=1;ENOENT:image not found\e\\", true, true)] // process 3120
    [InlineData("\e_Gi=31;OK\e\\\e_Gi=31744,p=1;ENOENT:image not found\e\\", true, true)] // process 31
    [InlineData("\e_Gi=31;OK\e\\\e_Gi=4096,p=1;OK\e\\", true, false)] // nobody has asked for that one
    [InlineData("\e_Gi=31;EINVAL:no\e\\", false, false)]
    [InlineData("\e_Gi=31,I=7;EINVAL:no\e\\", false, false)]
    public void A_terminal_says_whether_it_keeps_a_picture(string bytes, bool kitty, bool forgets)
    {
        TerminalAnswers answers = Read(bytes + "\e[?62c", out string typed);
        Assert.Equal((kitty, forgets, true, ""), (answers.Kitty, answers.Forgets, answers.Complete, typed));
    }

    [Theory]
    [InlineData("\e[?1;2c", false, true)]
    [InlineData("\e[?4c", false, true)] // here 4 is the kind of the terminal
    [InlineData("\e[?64;1;4c", true, true)]
    [InlineData("\e_Gi=31;ENOTSUP:no\e\\", false, false)]
    [InlineData("", false, false)]
    [InlineData("\e]11;rgb:ff", false, false)]
    [InlineData("\e", false, false)]
    public void Half_and_unknown_answers_do_no_harm(string bytes, bool sixel, bool complete)
    {
        TerminalAnswers answers = Read(bytes, out _);
        Assert.Equal((sixel, false, complete), (answers.Sixel, answers.Kitty, answers.Complete));
    }

    [Fact]
    public void The_default_theme_follows_the_background()
    {
        Assert.Same(UiThemes.Daybreak, ThemeFor(UiThemes.Auto, "\e]11;rgb:ffff/ffff/ffff\a\e[?1c"));
        Assert.Same(UiThemes.Aurora, ThemeFor(UiThemes.Auto, "\e]11;rgb:0000/0000/0000\a\e[?1c"));
        Assert.Same(UiThemes.Aurora, ThemeFor(UiThemes.Auto, "\e[?1c")); // it did not say it
        Assert.Same(UiThemes.Aurora, ThemeFor(UiThemes.Auto, null));
    }

    [Fact]
    public void The_variables_help_when_the_terminal_says_nothing()
    {
        Assert.Same(UiThemes.Daybreak, ThemeFor(UiThemes.Auto, null, ("COLORFGBG", "0;15")));
        Assert.Same(UiThemes.Aurora, ThemeFor(UiThemes.Auto, null, ("COLORFGBG", "15;default;0")));
        Assert.Same(UiThemes.Aurora, ThemeFor(UiThemes.Auto, null, ("COLORFGBG", "default;default")));
        Assert.Same(UiThemes.Daybreak, ThemeFor(UiThemes.Auto, "\e]11;rgb:00/00/00\a\e[?1c", ("CONSOLETTE_BACKGROUND", "light")));
    }

    [Fact]
    public void The_terminal_is_asked_once_and_only_for_an_automatic_theme()
    {
        using var variables = new Variables();
        int asked = 0;
        TerminalQuestion.Test = _ =>
        {
            asked++;
            return "\e]11;rgb:ff/ff/ff\a\e[?1c"u8.ToArray();
        };
        AutoTheme.Forget();
        UI.Theme = UiThemes.Paper;
        Assert.Equal("Paper", UI.Theme.Name);
        Assert.Equal(0, asked);
        UI.Theme = UiThemes.Auto;
        for (int i = 0; i < 3; i++) Assert.True(UI.Theme.IsLight);
        using (ThemeManager.Use(UiThemes.Mocha.Auto())) Assert.Same(UiThemes.Latte, UI.Theme);
        Assert.Same(UiThemes.Daybreak, UI.Theme);
        Assert.Equal(1, asked);
    }

    [Fact]
    public void Every_theme_has_a_partner_for_the_other_background()
    {
        const string Light = "\e]11;#ffffff\a\e[?1c", Dark = "\e]11;#000000\a\e[?1c";
        foreach (UiTheme theme in UiThemes.All)
        {
            UiTheme light = ThemeFor(theme.Auto(), Light), dark = ThemeFor(theme.Auto(), Dark);
            Assert.True(light.IsLight, theme.Name);
            Assert.False(dark.IsLight, theme.Name);
            Assert.Same(theme, theme.IsLight ? light : dark);
        }

        Assert.Same(UiThemes.Paper, ThemeFor(UiThemes.Nord.Auto(UiThemes.Paper), Light));
        Assert.Same(UiThemes.Nord, ThemeFor(UiThemes.Paper.Auto(UiThemes.Nord), Dark));
        Assert.Throws<ArgumentException>(() => UiThemes.Nord.Auto(UiThemes.Aurora));
    }

    [Fact]
    public void What_was_changed_after_auto_holds_in_both_forms()
    {
        UiTheme mine = UiThemes.Auto.WithAsciiGlyphs();
        Assert.Equal(ThemeGlyphs.Ascii, ThemeFor(mine, "\e]11;#ffffff\a\e[?1c").Glyphs);
        Assert.Equal(ThemeGlyphs.Ascii, ThemeFor(mine, "\e]11;#000000\a\e[?1c").Glyphs);
        UiTheme red = ThemeFor(UiThemes.Auto with { Accent = "#cc0000" }, "\e]11;#ffffff\a\e[?1c");
        Assert.True(red.IsLight);
        Assert.True(UiTheme.Contrast(red.Accent, "#ffffff") >= 4.5);
    }

    [Fact]
    public void Text_of_a_theme_can_be_read_on_the_background_it_is_made_for()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            // The library does not paint the background, so the one of the terminal counts: white or black.
            UiColor behind = theme.IsLight ? "#ffffff" : "#000000";
            Assert.True(UiTheme.Contrast(theme.Text, behind) >= 4.5, $"{theme.Name} text {UiTheme.Contrast(theme.Text, behind):0.0}");
            (string, UiColor)[] tones = [("accent", theme.Accent), ("success", theme.Success), ("warning", theme.Warning), ("error", theme.Error), ("info", theme.Info), ("muted", theme.Muted)];
            foreach ((string name, UiColor color) in tones)
            {
                if (color.Kind != ColorKind.Rgb) continue; // Classic: the terminal has its own red and blue
                double contrast = UiTheme.Contrast(color, behind);
                Assert.True(contrast >= 4.5, $"{theme.Name} {name} {contrast:0.0}");
            }
        }

        UiTheme day = UiThemes.Daybreak;
        foreach (UiColor color in (UiColor[])[day.Text, day.Muted, day.Accent, day.Secondary, day.Success, day.Warning, day.Error, day.Info])
        {
            Assert.True(UiTheme.Contrast(color, "#ffffff") >= 4.5, $"{color} on white {UiTheme.Contrast(color, "#ffffff"):0.0}");
            Assert.True(UiTheme.Contrast(color, day.Background) >= 4.5, $"{color} on its own background {UiTheme.Contrast(color, day.Background):0.0}");
        }
    }
}
