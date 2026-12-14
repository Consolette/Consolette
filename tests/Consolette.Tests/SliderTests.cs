using Xunit;

namespace Consolette.Tests;

/// <summary>A number with a line and one or two knobs.</summary>
public sealed class SliderTests
{
    private static Slider Volume(IInputReader? reader = null) => new Slider("Volume", reader).Unit("%").Default(60);

    // ---------- the picture ----------

    [Fact]
    public void The_line_and_the_value_stand_beside_the_question()
    {
        Shown.Is("""
            ? Volume  ━━━━━━━━━━━━━━━━━━━━━━━●────────────────   60%
              ←→ change   Enter take   Shift+←→ faster   0-9 type
            """, Volume());
        Shown.Is("""
            ? Volume
              ━━━●──   60%
              ←→ change
            """, Volume(), 14);
        Assert.Equal("60%", Shown.Text(Volume(), 5).Split('\n')[^1]);
    }

    [Fact]
    public void The_value_never_moves_the_line()
    {
        int[] ends = [.. new[] { 0, 5, 50, 100 }.Select(value => Shown.Text(Volume().Default(value)).Split('\n')[0].Length)];
        Assert.Single(ends.Distinct());
    }

    [Fact]
    public void A_scale_has_numbers_and_a_tag_stands_above_the_knob()
    {
        Shown.Is("""
            ? Volume  60%
              ━━━━━━━━━━━━━━━━━━━━━━━●────────────────
              ╵         ╵         ╵        ╵         ╵
              0%       25%       50%      75%     100%
              ←→ change   Enter take   Shift+←→ faster   0-9 type
            """, Volume().Style(SliderStyles.Scale));
        Shown.Is("""
            ? Volume
                        ▐20%▌
              quiet ━━━━━━◆────────────────────── loud
              ←→ change   Enter take   Shift+←→ faster   0-9 type
            """, Volume().Default(20).Ends("quiet", "loud").Style(SliderStyles.Tag));
        // Without room for the numbers, or without a way, the line stays. The value is not written two times.
        Assert.Equal("? Volume  60%\n  ━━━━━━━━━━━━━━━━━━━━━━━●────────────────", DatePickerTests.Low(Volume().Style(SliderStyles.Scale), 60, 2));
        Assert.Contains("? One  5\n  ●──────", Shown.Text(new Slider("One").Range(5, 5).Style(SliderStyles.Scale)));
        // A narrow scale keeps its two ends.
        Assert.Contains("0%", Shown.Text(Volume().Style(SliderStyles.Scale), 16));
        Assert.Contains("100%", Shown.Text(Volume().Style(SliderStyles.Scale), 16));
    }

    [Fact]
    public void There_are_different_looks_and_every_size_works()
    {
        Shown.Presets<SliderStyle>(typeof(SliderStyles), style => Volume().Style(style));
        foreach (SliderStyle style in SliderStyles.All)
        {
            foreach (int value in new[] { 0, 1, 50, 99, 100 })
            {
                for (int width = 1; width <= 80; width += 4)
                {
                    for (int height = 1; height <= 10; height++) Assert.NotEmpty(DatePickerTests.Low(Volume().Default(value).Style(style), width, height));
                }
            }

            Assert.NotEmpty(new RangeSlider("Price").Style(style).ToText(50));
        }

        foreach (ProgressBarStyle bar in ProgressBarStyles.All) Assert.Contains("60%", Volume().Style(bar).ToText());
        foreach (GaugeStyle gauge in GaugeStyles.All) Assert.Contains("60", Volume().Style(gauge).ToText());
    }

    [Fact]
    public void Zones_give_the_value_its_color()
    {
        UiTheme theme = ThemeManager.Current;
        string Ansi(int value) => new Slider("Load").Zones((90, Tone.Error), (70, Tone.Warning)).Default(value).ToAnsi();
        string Color(UiColor color) => $"{color.R};{color.G};{color.B}";
        Assert.Contains(Color(theme.Success), Ansi(20));
        Assert.Contains($"1;38;2;{Color(theme.Error)}m95", Ansi(95));
        Assert.Contains($"1;38;2;{Color(theme.Warning)}m70", Ansi(70));
    }

    [Fact]
    public void Without_colors_the_rest_of_a_smooth_bar_is_seen() =>
        Assert.Contains("████████████████████████░░░░░░░░░░░░░░░░", Volume().Style(SliderStyles.Gradient).ToText());

    // ---------- keys ----------

    [Fact]
    public void Arrows_move_the_knob()
    {
        Slider slider = Volume().Step(5);
        Assert.Equal(65, slider.Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(60, slider.Press(ConsoleKey.LeftArrow).Value);
        Assert.Equal(80, slider.Press(ConsoleKey.RightArrow, ConsoleModifiers.Shift).Value); // a fifth of the way
        Assert.Equal(60, slider.Press(ConsoleKey.PageDown).Value);
        Assert.Equal(0, slider.Press(ConsoleKey.Home).Press(ConsoleKey.LeftArrow).Value);
        Assert.Equal(100, slider.Press(ConsoleKey.End).Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(95, slider.Type("-").Value);
        Assert.Equal(100, slider.Type("+").Value);
    }

    [Fact]
    public void Digits_type_the_value()
    {
        Slider slider = Volume().Step(5).Type("63");
        Assert.Equal(63, slider.Value);
        Assert.Contains("✗ Please choose 60% or 65%", slider.Press(ConsoleKey.Enter).ToText());
        Assert.Equal(65, slider.Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter).Answer);
        slider = Volume().Type("630").Press(ConsoleKey.Enter);
        Assert.Contains("✗ Please choose a number from 0% to 100%", slider.ToText());
        Assert.Equal(63, slider.Press(ConsoleKey.Backspace).Press(ConsoleKey.Enter).Answer);
        Assert.Equal(-7, new Slider("Shift").Range(-10, 10).Type("-7").Press(ConsoleKey.Enter).Answer);
    }

    [Fact]
    public void Without_a_step_the_steps_fit_the_range()
    {
        Assert.Equal(10_000, new Slider("People").Range(0, 1_000_000).Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(1, new Slider("Small").Range(0, 200).Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(1000, new Slider("Port").Range(1, 65535).Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(1234, new Slider("Port").Range(1, 65535).Type("1234").Press(ConsoleKey.Enter).Answer);
        Assert.Equal(0.55, new Slider<double>("Zoom").Range(0.5, 3).Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(0.01, new Slider<double>("Part").Range(0, 1).Press(ConsoleKey.RightArrow).Value);
    }

    // ---------- numbers ----------

    [Fact]
    public void Decimal_numbers_are_exact()
    {
        Slider<double> zoom = new Slider<double>("Zoom").Range(0, 1).Step(0.1);
        for (int i = 0; i < 3; i++) zoom.Press(ConsoleKey.RightArrow);
        Assert.Equal(0.3, zoom.Value);
        Assert.Contains("0.3", zoom.ToText());
        Assert.Contains("2.50 €", new Slider<decimal>("Price").Range(0, 10).Step(0.25m).Unit("€").Default(2.5m).ToText());
    }

    [Fact]
    public void Extreme_ranges_do_not_break_anything()
    {
        foreach (SliderStyle style in SliderStyles.All)
        {
            Assert.NotEmpty(new Slider<long>("Big").Range(long.MinValue, long.MaxValue).Style(style).Press(ConsoleKey.RightArrow, ConsoleModifiers.Shift).ToText());
            Assert.NotEmpty(new Slider<double>("Odd").Range(double.NaN, double.PositiveInfinity).Style(style).Press(ConsoleKey.RightArrow).ToText());
            Assert.NotEmpty(new Slider<double>("Tiny").Range(0, 1e-12).Style(style).Press(ConsoleKey.RightArrow).ToText());
            Slider one = new Slider("One").Range(5, 5).Style(style).Press(ConsoleKey.RightArrow);
            Assert.Equal(5, one.Press(ConsoleKey.Enter).Answer);
            Assert.Equal(10, new Slider("Turned").Range(10, 0).Style(style).Press(ConsoleKey.End).Value);
            Assert.Equal(byte.MaxValue, new Slider<byte>("Byte").Range(0, 255).Style(style).Press(ConsoleKey.End).Value);
        }
    }

    [Fact]
    public void A_default_outside_of_the_range_goes_to_its_end() => Assert.Equal(10, new Slider("Number").Default(50).Range(0, 10).Value);

    [Fact]
    public void A_text_of_the_program_stands_for_a_value()
    {
        Slider wait = new Slider("Wait").Range(0, 60).Step(5).Show(x => x == 0 ? "never" : $"{x} min").Default(0);
        Assert.Contains("never", wait.ToText());
        Assert.Contains("5 min", wait.Press(ConsoleKey.RightArrow).ToText());
        Assert.Contains("5 min", wait.Style(SliderStyles.Dial).ToText());
    }

    // ---------- two ends ----------

    [Fact]
    public void Two_knobs_never_go_over_each_other()
    {
        RangeSlider price = new RangeSlider("Price").Range(0, 500).Step(10).Unit("€").Default(120, 340);
        Shown.Is("""
            ? Price  ─────────○━━━━━━━━━━━━━━━●────────────  120 – 340 €
              ←→ change   Tab other end   Enter take   Shift+←→ faster
            """, price);
        price.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.Tab).Press(ConsoleKey.End);
        Assert.Equal((330, 330), price.Press(ConsoleKey.Enter).Answer);
        price = new RangeSlider("Price").Range(0, 500).Type("200").Press(ConsoleKey.Spacebar).Type("50").Press(ConsoleKey.Enter);
        (int from, int to) = price.Answer;
        Assert.Equal((50, 200), (from, to));
        Assert.Contains("50 – 200", price.ToText());
        Assert.Contains("✗ Please choose 200 or less", new RangeSlider("Price").Range(0, 500).Default(0, 200).Press(ConsoleKey.Tab).Type("300").Press(ConsoleKey.Enter).ToText());
    }

    // ---------- asking ----------

    [Fact]
    public void It_asks_with_keys_and_in_a_pipe()
    {
        string log = PromptTests.Recorded(() => Assert.Equal(61, Volume(PromptTests.Keys("", ConsoleKey.RightArrow, ConsoleKey.Enter)).Ask()));
        Assert.Equal("✓ Volume  61%\n", log);
        PipeTests.With("35\n40%\n\n10 20\n30 5\n", () =>
        {
            Assert.Equal(35, new Slider("A").Ask());
            Assert.Equal(40, Volume().Ask());
            Assert.Equal(60, Volume().Ask());
            Assert.Equal((10, 20), new RangeSlider("B").Ask());
            Assert.Equal((5, 30), new RangeSlider("C").Ask());
        });
        foreach (string wrong in new[] { "many\n", "101\n", "2.5\n" }) PipeTests.With(wrong, () => Assert.Throws<InvalidOperationException>(() => new Slider("A").Ask()));
        UI.Test(() =>
        {
            Assert.Equal(1, UI.Slide("Volume", 0, 100));
            Assert.Equal(1.5, UI.Slide("Zoom", 0.5, 3.0, start: 1, step: 0.5));
            Assert.Equal((0, 499), UI.SlideRange("Price", 0, 500, step: 1));
        }, keys => keys.See("Volume").Press(ConsoleKey.RightArrow).Enter().See("Zoom").Press(ConsoleKey.RightArrow).Enter().See("Price").Press(ConsoleKey.LeftArrow).Enter()).Contains("✓ Price  0 – 499");
    }
}
