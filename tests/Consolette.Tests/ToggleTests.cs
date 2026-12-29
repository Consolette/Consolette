using Xunit;

namespace Consolette.Tests;

/// <summary>One switch, and a list of switches.</summary>
public sealed class ToggleTests
{
    private static Toggles Settings(IInputReader? reader = null) => new Toggles("Settings", reader).Add("Dark mode", true).Add("Sounds")
        .Group("Updates", g => g.Add("Every night", true, "at 3 o'clock").Add("Beta versions"));

    // ---------- one switch ----------

    [Fact]
    public void A_switch_stands_beside_the_question()
    {
        Shown.Is("""
            ? Dark mode  ●○  off
              Space switch   Enter take
            """, new Toggle("Dark mode"));
        Shown.Is("? Dark mode  ○●  on\n  Space switch   Enter take", new Toggle("Dark mode").Default(true));
    }

    [Fact]
    public void Space_the_arrows_and_letters_turn_it()
    {
        var toggle = new Toggle("Dark mode");
        Assert.True(toggle.Press(ConsoleKey.Spacebar).IsOn);
        Assert.False(toggle.Press(ConsoleKey.Spacebar).IsOn);
        Assert.True(toggle.Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).IsOn);
        Assert.False(toggle.Press(ConsoleKey.LeftArrow).IsOn);
        Assert.True(toggle.Type("y").IsOn);
        Assert.False(toggle.Type("n").IsOn);
        Assert.False(toggle.IsAnswered); // only Enter answers, so a wrong key is no accident
        Assert.False(toggle.Press(ConsoleKey.Enter).Answer);
        Assert.False(new Toggle("Dark mode").Press(ConsoleKey.Spacebar).Reset().IsOn);
    }

    [Fact]
    public void The_words_can_be_your_own()
    {
        Toggle theme = new Toggle("Theme").Words("dark", "light").Type("d");
        Assert.True(theme.IsOn);
        Assert.Contains("dark", theme.ToText());
        Assert.Equal("✓ Theme  light", theme.Type("l").Press(ConsoleKey.Enter).ToText().TrimEnd());
        // The picture has the same width for both words, so nothing jumps.
        Assert.Contains("light ▐dark▌", new Toggle("Theme").Words("dark", "light").Default(true).Style(ToggleStyles.Buttons).ToText());
    }

    [Fact]
    public void A_switch_asks_with_keys_and_in_a_pipe()
    {
        string log = PromptTests.Recorded(() => Assert.True(new Toggle("Dark mode", PromptTests.Keys(" \r")).Ask()));
        Assert.Equal("✓ Dark mode  on\n", log);
        PipeTests.With("on\noff\nyes\nfalse\nlight\n\n", () =>
        {
            Assert.Equal([true, false, true, false], Enumerable.Range(0, 4).Select(_ => new Toggle("A").Ask()));
            Assert.False(new Toggle("A").Words("dark", "light").Ask());
            Assert.True(new Toggle("A").Default(true).Ask());
        });
        PipeTests.With("maybe\n", () => Assert.Throws<InvalidOperationException>(() => new Toggle("A").Ask()));
        UI.Test(() => Assert.True(UI.Toggle("Dark mode")), keys => keys.See("off").Press(ConsoleKey.Spacebar).Enter()).Contains("✓ Dark mode  on");
    }

    [Fact]
    public void There_are_different_looks_and_every_size_works()
    {
        Shown.Presets<ToggleStyle>(typeof(ToggleStyles), style => new Toggle("Dark mode").Default(true).Style(style));
        Shown.Presets<ToggleStyle>(typeof(ToggleStyles), style => Settings().Style(style));
        foreach (ToggleStyle style in ToggleStyles.All)
        {
            // On and off are different without colors too.
            Assert.NotEqual(new Toggle("A").Style(style).ToText(), new Toggle("A").Default(true).Style(style).ToText());
            for (int width = 1; width <= 60; width += 3)
            {
                for (int height = 1; height <= 8; height++)
                {
                    Assert.NotEmpty(DatePickerTests.Low(new Toggle("Dark mode").Style(style), width, height));
                    Assert.NotEmpty(DatePickerTests.Low(Settings().Style(style), width, height));
                }
            }
        }
    }

    /// <summary>
    /// A knob from one set of signs on a line from another one is never exactly in the middle: fonts put ● and ─ at different heights, and
    /// many terminals draw the line themselves. So all signs of a switch come from one set in which every font has the same middle.
    /// </summary>
    [Fact]
    public void All_parts_of_a_switch_have_the_same_middle()
    {
        string[] sets = ["●○", "■□", "█▓▒░", "─━═╸╺"];
        foreach (ToggleStyle style in ToggleStyles.All)
        {
            foreach (string picture in new[] { style.On, style.Off, style.Some })
            {
                string signs = string.Concat(picture.Where(sign => sign > '~'));
                // One sign alone, such as a check mark, stands on nothing.
                Assert.True(signs.Distinct().Count() < 2 || sets.Any(set => signs.All(set.Contains)), $"The parts of \"{picture}\" do not fit together.");
                Assert.Equal(style.On.Length, picture.Length); // the switch does not move when it turns
            }
        }

        // On, off and "some" are three pictures, so nobody needs a color.
        Assert.All(ToggleStyles.All, style => Assert.Equal(3, new[] { style.On, style.Off, style.Some }.Distinct().Count()));
    }

    /// <summary>In a form a question with yes or no stands beside switches.</summary>
    [Fact]
    public void A_question_with_yes_or_no_has_the_same_switch()
    {
        foreach (bool on in new[] { true, false })
        {
            string picture = on ? ToggleStyles.Line.On : ToggleStyles.Line.Off;
            Shown.Is($"? Deploy?  No {picture} Yes\n  ←→ move   Enter take   y/n answer", new Confirm("Deploy?").Default(on).Style(ConfirmStyles.Toggle));
        }
    }

    [Fact]
    public void A_switch_can_be_read_without_special_signs()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        Shown.Is("? Dark mode  *o  off\n  Space switch   Enter take", new Toggle("Dark mode"));
        Shown.Is("? Dark mode  o*  on\n  Space switch   Enter take", new Toggle("Dark mode").Default(true));
    }

    // ---------- many switches ----------

    [Fact]
    public void All_settings_are_on_one_screen() => Shown.Is("""
        ? Settings
        ❯ Dark mode         ○●
          Sounds            ●○
          Updates           ●●
            Every night     ○●  at 3 o'clock
            Beta versions   ●○
          2 of 4 on   Space switch   Enter done   Esc cancel
        """, Settings());

    [Fact]
    public void Space_turns_one_switch_or_a_whole_group()
    {
        Toggles settings = Settings().Press(ConsoleKey.Spacebar).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar)
            .Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar);
        Assert.False(settings.IsOn("Dark mode"));
        Assert.True(settings.IsOn("Sounds"));
        Assert.True(settings.IsOn("Beta versions") && settings.IsOn("Every night"));
        Assert.False(settings.IsOn("no such name"));
        IReadOnlyDictionary<string, bool> answer = settings.Press(ConsoleKey.Enter).Answer!;
        Assert.Equal(["Dark mode", "Sounds", "Every night", "Beta versions"], answer.Keys);
        Assert.Equal([false, true, true, true], answer.Values);
        Assert.Equal("✓ Settings  Sounds, Every night, Beta versions on", settings.ToText().TrimEnd());
    }

    [Fact]
    public void The_answer_of_nothing_is_said_too()
    {
        Toggles none = new Toggles("Settings").Add("Sounds").Press(ConsoleKey.Enter);
        Assert.False(none.Answer!["Sounds"]);
        Assert.StartsWith("✓ Settings  ", none.ToText());
        Assert.NotEqual("✓ Settings", none.ToText().Trim());
    }

    [Fact]
    public void Many_settings_scroll_and_a_name_exists_only_once()
    {
        var many = new Toggles("Settings");
        for (int i = 1; i <= 40; i++) many.Add($"Setting {i}", i % 2 == 0);
        string low = DatePickerTests.Low(many.Press(ConsoleKey.End), 40, 8);
        Assert.Contains("❯ Setting 40", low);
        Assert.DoesNotContain("Setting 1 ", low);
        Assert.Throws<ArgumentException>(() => new Toggles("Settings").Add("Sounds").Add("Sounds"));
    }

    [Fact]
    public void Settings_in_a_pipe_are_names_with_on_or_off()
    {
        static IEnumerable<string> On(Toggles settings) => settings.Ask().Where(one => one.Value).Select(one => one.Key);
        PipeTests.With("Sounds, dark mode=off, Beta versions = on\n\n", () =>
        {
            Assert.Equal(["Sounds", "Every night", "Beta versions"], On(Settings())); // what is not named stays as it is
            Assert.Equal(["Dark mode", "Every night"], On(Settings()));
            Assert.Equal(["Dark mode", "Every night"], On(Settings())); // no more lines
        });
        PipeTests.With("Lights\n", () => Assert.Throws<InvalidOperationException>(() => Settings().Ask()));
        PipeTests.With("Sounds=loud\n", () => Assert.Throws<InvalidOperationException>(() => Settings().Ask()));
    }

    [Fact]
    public void A_locked_switch_keeps_its_value()
    {
        Toggles settings = new Toggles("Privacy").Add("Cookies", true).Add("Statistics").Disable(x => x == "Cookies" ? "needed for the login" : null);
        Assert.Contains("needed for the login", settings.ToText());
        foreach (ConsoleKey key in new[] { ConsoleKey.UpArrow, ConsoleKey.Spacebar, ConsoleKey.Home, ConsoleKey.Spacebar }) settings.Press(key);
        Assert.True(settings.IsOn("Cookies"));
        Assert.True(settings.Press(ConsoleKey.Enter).Answer!["Cookies"]);
    }
}
