using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>Many build servers, old consoles and some connections have only 16 colors. A color still says the same there.</summary>
public class SixteenColorsTests
{
    private static readonly string[] Names =
        ["black", "red", "green", "yellow", "blue", "magenta", "cyan", "silver", "gray", "RED", "GREEN", "YELLOW", "BLUE", "MAGENTA", "CYAN", "WHITE"]; // the light ones in capital letters

    private static string Name(UiColor color)
    {
        Assert.Equal(ColorKind.Ansi16, color.Kind);
        return Names[color.Index];
    }

    /// <summary>The theme that a component sees when it is drawn for a terminal with these colors.</summary>
    private static UiTheme Seen(UiTheme theme, ColorMode colors)
    {
        using var scope = ThemeManager.Use(theme);
        return PlainText.Draw(colors, () => ThemeManager.Current);
    }

    [Theory]
    [InlineData("#fb7185", "RED")] // the closest one would be silver, and an error in gray says nothing
    [InlineData("#f38ba8", "RED")]
    [InlineData("#cb8c94", "RED")]
    [InlineData("#c81e4a", "red")] // a strong color for a light background
    [InlineData("#ff8a4c", "YELLOW")] // orange
    [InlineData("#a15c00", "yellow")]
    [InlineData("#f9e2af", "YELLOW")]
    [InlineData("#4ade80", "GREEN")]
    [InlineData("#a3be8c", "GREEN")]
    [InlineData("#859900", "GREEN")]
    [InlineData("#15803d", "green")]
    [InlineData("#5eead4", "CYAN")]
    [InlineData("#0f766e", "cyan")]
    [InlineData("#60a5fa", "BLUE")]
    [InlineData("#0969da", "blue")]
    [InlineData("#a371f7", "MAGENTA")]
    [InlineData("#f472b6", "MAGENTA")]
    [InlineData("#7a0099", "magenta")]
    [InlineData("#8b949e", "gray")]
    [InlineData("#c0caf5", "silver")] // a gray with some blue in it
    [InlineData("#3d444d", "gray")] // was cyan
    [InlineData("#fbf1c7", "WHITE")]
    [InlineData("#002b36", "black")] // too dark for a color
    public void A_color_keeps_its_hue(string color, string name) => Assert.Equal(name, Name(UiColor.FromHex(color).Adapt(ColorMode.Ansi16)));

    [Fact]
    public void The_16_colors_stay_what_they_are()
    {
        (byte R, byte G, byte B)[] usual =
        [
            (0, 0, 0), (128, 0, 0), (0, 128, 0), (128, 128, 0), (0, 0, 128), (128, 0, 128), (0, 128, 128), (192, 192, 192),
            (128, 128, 128), (255, 0, 0), (0, 255, 0), (255, 255, 0), (0, 0, 255), (255, 0, 255), (0, 255, 255), (255, 255, 255),
        ];
        for (byte i = 0; i < 16; i++)
        {
            Assert.Equal(UiColor.Ansi16(i), UiColor.Rgb(usual[i].R, usual[i].G, usual[i].B).Adapt(ColorMode.Ansi16));
            Assert.Equal(UiColor.Ansi16(i), UiColor.Ansi256(i).Adapt(ColorMode.Ansi16));
            Assert.Equal(UiColor.Ansi16(i), UiColor.Ansi16(i).Adapt(ColorMode.Ansi16));
        }
    }

    [Fact]
    public void Every_theme_says_the_same_with_16_colors()
    {
        var table = new List<string>();
        foreach (UiTheme theme in UiThemes.All)
        {
            UiTheme few = Seen(theme, ColorMode.Ansi16);
            Assert.Equal((theme.Name, theme.IsLight), (few.Name, few.IsLight));
            table.Add($"{theme.Name}: {Name(few.Error)} {Name(few.Warning)} {Name(few.Success)} {Name(few.Info)}, {Name(few.Accent)} {Name(few.Secondary)}, {Name(few.Text)} {Name(few.Muted)} {Name(few.Border)}");
        }

        Assert.Equal("""
            Aurora: RED YELLOW GREEN BLUE, BLUE CYAN, WHITE gray gray
            Daybreak: red yellow green blue, blue cyan, black gray gray
            Classic: RED YELLOW GREEN CYAN, BLUE cyan, WHITE gray gray
            Ember: RED YELLOW GREEN CYAN, YELLOW YELLOW, WHITE gray gray
            Lagoon: red yellow green blue, cyan blue, black gray gray
            Meadow: red yellow green cyan, green yellow, black gray gray
            Paper: red yellow green blue, red blue, black gray gray
            Sakura: red yellow green blue, red blue, black gray gray
            Mono: WHITE silver silver silver, WHITE silver, WHITE gray gray
            Phosphor: RED YELLOW GREEN CYAN, GREEN GREEN, GREEN green green
            Amber: RED YELLOW GREEN YELLOW, YELLOW YELLOW, YELLOW yellow yellow
            Dune: RED YELLOW GREEN BLUE, YELLOW CYAN, WHITE gray gray
            Contrast: red yellow green blue, blue magenta, black gray gray
            ContrastDark: RED YELLOW GREEN BLUE, YELLOW CYAN, WHITE gray gray
            Mocha: RED YELLOW GREEN CYAN, MAGENTA BLUE, silver gray gray
            Latte: red yellow cyan blue, magenta blue, black gray gray
            Dracula: RED YELLOW GREEN CYAN, MAGENTA MAGENTA, WHITE gray BLUE
            Nord: RED YELLOW GREEN BLUE, CYAN silver, silver gray gray
            TokyoNight: RED YELLOW GREEN CYAN, BLUE MAGENTA, silver gray gray
            TokyoDay: red yellow green cyan, magenta blue, blue gray gray
            Gruvbox: RED YELLOW GREEN CYAN, YELLOW GREEN, silver gray gray
            GruvboxLight: red yellow green cyan, yellow green, black gray gray
            RosePine: RED YELLOW GREEN CYAN, MAGENTA silver, WHITE gray gray
            RosePineDawn: red yellow green cyan, cyan cyan, black gray gray
            OneDark: RED YELLOW GREEN CYAN, BLUE MAGENTA, silver gray gray
            SolarizedDark: RED YELLOW GREEN BLUE, BLUE CYAN, silver gray gray
            SolarizedLight: red yellow blue blue, blue magenta, black gray gray
            Everforest: RED YELLOW GREEN CYAN, GREEN YELLOW, silver gray gray
            Kanagawa: RED YELLOW GREEN CYAN, BLUE gray, silver gray gray
            Monokai: RED YELLOW GREEN BLUE, CYAN RED, WHITE gray gray
            GitHubDark: RED YELLOW GREEN BLUE, BLUE MAGENTA, WHITE gray gray
            GitHubLight: red yellow green blue, blue magenta, black gray gray
            Ayu: RED YELLOW GREEN BLUE, YELLOW MAGENTA, silver gray gray
            Synthwave: RED YELLOW GREEN CYAN, MAGENTA CYAN, WHITE gray blue
            """, string.Join('\n', table));
    }

    [Fact]
    public void An_error_a_warning_and_a_success_never_look_the_same()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            UiTheme few = Seen(theme, ColorMode.Ansi16);
            if (theme.Name == "Mono") continue; // it has no colors on purpose
            Assert.Equal(3, new[] { few.Error, few.Warning, few.Success }.Distinct().Count());
            Assert.Equal("red", Name(few.Error).ToLowerInvariant());
            Assert.All([few.Error, few.Warning, few.Success, .. few.Series.Take(3)], color => Assert.Equal(theme.IsLight, color.Index is < 7 or 8)); // it can be read on its page
        }
    }

    [Fact]
    public void A_theme_has_all_its_colors_where_the_terminal_has_them()
    {
        Assert.Same(UiThemes.Nord, Seen(UiThemes.Nord, ColorMode.TrueColor));
        Assert.Same(UiThemes.Nord, Seen(UiThemes.Nord, ColorMode.Ansi256));
        Assert.Same(UiThemes.Classic, Seen(UiThemes.Classic, ColorMode.Ansi16)); // it is made of them
        using var scope = ThemeManager.Use(UiThemes.Nord);
        Assert.Same(UiThemes.Nord, UI.Theme);
        Assert.Same(PlainText.Draw(ColorMode.Ansi16, () => UI.Theme), PlainText.Draw(ColorMode.Ansi16, () => UI.Theme)); // made only once
    }

    [Fact]
    public void Two_series_of_a_chart_never_get_the_same_color_before_all_are_used()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            IReadOnlyList<UiColor> series = Seen(theme, ColorMode.Ansi16).Series;
            Assert.Equal(series.Count, series.Distinct().Count());
            Assert.True(series.Count >= (theme.Name == "Mono" ? 3 : 6), $"{theme.Name} has {series.Count}");
        }
    }

    [Fact]
    public void An_error_is_red_on_a_build_server()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        Assert.Contains("\e[0;91m", UI.Line().Error("It broke").ToAnsi(40, ColorMode.Ansi16), StringComparison.Ordinal);
        Assert.Contains("\e[0;92m", UI.Line().Success("Saved").ToAnsi(40, ColorMode.Ansi16), StringComparison.Ordinal);
        Assert.Contains("\e[0;93m", UI.Line().Warning("Slow").ToAnsi(40, ColorMode.Ansi16), StringComparison.Ordinal);
        Assert.Contains("\e[0;93m", UI.Line().Styled("Hot", UiColor.FromHex("#ff8800")).ToAnsi(40, ColorMode.Ansi16), StringComparison.Ordinal);
    }

    [Fact]
    public void Somebody_who_chooses_a_color_of_the_theme_gets_the_real_one()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        var picker = new ColorPicker().Theme();
        _ = picker.ToAnsi(60, ColorMode.Ansi16);
        Assert.Equal(UiThemes.Aurora.Accent, PlainText.Draw(ColorMode.Ansi16, () => picker.Color));
    }
}
