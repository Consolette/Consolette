using Xunit;

namespace Consolette.Tests;

/// <summary>Hours and minutes, changed with the arrows or typed.</summary>
public sealed class TimePickerTests
{
    private static TimePicker Picker(IInputReader? reader = null) => new TimePicker("Start", reader).Start(new TimeOnly(14, 30));

    // ---------- the picture ----------

    [Fact]
    public void The_time_stands_beside_the_question() => Shown.Is("""
        ? Start  ▐14▌: 30
          ↑↓ change   ←→ next part   Enter take   0-9 type   n now
        """, Picker());

    [Fact]
    public void A_wheel_shows_what_comes_next() => Shown.Is("""
        ? Start
              4   00
              3   45   AM
          ▸   2 :▐30▌  PM  ◂
              1   15   AM
             12   00
          ↑↓ change   ←→ next part   Enter take   0-9 type   n now
        """, Picker().Step(15).AmPm().Style(TimePickerStyles.Wheel).Press(ConsoleKey.RightArrow));

    [Fact]
    public void The_line_of_a_day_shows_what_is_possible() => Shown.Is("""
        ? Start  ▐14▌: 30
          ┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄┄━━━━━━━━━━━━━●━━━━━━━┄┄┄┄┄┄┄┄┄┄┄┄
          0           6          12          18          24
          ↑↓ change   ←→ next part   Enter take   0-9 type   n now
        """, Picker().Range(new TimeOnly(8, 0), new TimeOnly(18, 0)).Style(TimePickerStyles.Day));

    [Fact]
    public void The_wheel_stops_at_the_end_of_the_range()
    {
        string text = Shown.Text(Picker().Range(new TimeOnly(8, 0), new TimeOnly(15, 0)).Style(TimePickerStyles.Wheel));
        Assert.Contains("15", text);
        Assert.DoesNotContain("16", text);
    }

    [Fact]
    public void There_are_different_looks_and_every_size_works()
    {
        Shown.Presets<TimePickerStyle>(typeof(TimePickerStyles), style => Picker().Style(style));
        foreach (TimePickerStyle style in TimePickerStyles.All)
        {
            foreach (TimePicker picker in new[] { Picker(), Picker().AmPm().Seconds() })
            {
                for (int width = 1; width <= 70; width += 3)
                {
                    for (int height = 1; height <= 12; height++) Assert.True(DatePickerTests.Low(picker.Style(style), width, height).Split('\n').Length <= height);
                }
            }
        }
    }

    // ---------- keys ----------

    [Fact]
    public void Arrows_change_a_part_and_minutes_carry()
    {
        TimePicker picker = Picker().Press(ConsoleKey.UpArrow);
        Assert.Equal(new TimeOnly(15, 30), picker.Time);
        picker.Press(ConsoleKey.RightArrow).Press(ConsoleKey.DownArrow);
        Assert.Equal(new TimeOnly(15, 29), picker.Time);
        for (int i = 0; i < 31; i++) picker.Press(ConsoleKey.UpArrow);
        Assert.Equal(new TimeOnly(16, 0), picker.Time);
        Assert.Equal(new TimeOnly(0, 0), Picker().Press(ConsoleKey.Home).Time);
        Assert.Equal(new TimeOnly(23, 59), Picker().Press(ConsoleKey.End).Time);
        Assert.Equal(new TimeOnly(0, 0), Picker().Press(ConsoleKey.End).Press(ConsoleKey.RightArrow).Press(ConsoleKey.UpArrow).Time); // around the clock
        Assert.Equal(new TimeOnly(15, 30), Picker().Press(ConsoleKey.PageUp).Time);
    }

    [Theory]
    [InlineData("0915", 9, 15)]
    [InlineData("9:15", 9, 15)]
    [InlineData("915", 9, 15)]
    [InlineData("23", 23, 30)]
    [InlineData("27", 2, 7)]
    [InlineData("1:5", 1, 5)]
    [InlineData("99", 9, 9)]
    public void Digits_type_the_time(string typed, int hour, int minute) => Assert.Equal(new TimeOnly(hour, minute), Picker().Type(typed).Time);

    [Fact]
    public void Twelve_hours_know_noon_and_midnight()
    {
        Assert.Equal(new TimeOnly(0, 30), Picker().AmPm().Type("12a").Time);
        Assert.Equal(new TimeOnly(12, 30), Picker().AmPm().Type("12p").Time);
        Assert.Equal(new TimeOnly(19, 5), Picker().AmPm().Type("7:05p").Time);
        TimePicker picker = Picker().AmPm().Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow).Press(ConsoleKey.UpArrow);
        Assert.Equal(new TimeOnly(2, 30), picker.Time);
        Assert.Equal("✓ Start  2:30 AM", picker.Press(ConsoleKey.Enter).ToText().TrimEnd());
    }

    [Fact]
    public void Seconds_are_a_third_part() =>
        Assert.All(["102030", "10:20:30", "10.20.30"], typed => Assert.Equal(new TimeOnly(10, 20, 30), Picker().Seconds().Type(typed).Press(ConsoleKey.Enter).Answer));

    // ---------- what is possible ----------

    [Fact]
    public void Steps_go_to_the_next_quarter_and_other_times_are_refused()
    {
        TimePicker picker = Picker().Step(15).Type("1407").Press(ConsoleKey.Enter);
        Assert.False(picker.IsAnswered);
        Assert.Contains("for example 14:00 or 14:15", picker.ToText(100));
        Assert.Equal(new TimeOnly(14, 15), picker.Press(ConsoleKey.UpArrow).Time);
        Assert.DoesNotContain("✗", picker.ToText());
        Assert.Equal(new TimeOnly(14, 15), picker.Press(ConsoleKey.Enter).Answer);
        Assert.Equal(new TimeOnly(14, 0), Picker().Step(15).Type("1407").Press(ConsoleKey.DownArrow).Time);
    }

    [Fact]
    public void A_range_has_ends_and_can_go_over_midnight()
    {
        TimePicker office = Picker().Range(new TimeOnly(8, 0), new TimeOnly(17, 0));
        Assert.Equal(new TimeOnly(17, 0), office.Press(ConsoleKey.End).Press(ConsoleKey.UpArrow).Time);
        Assert.Contains("Please choose a time from 08:00 to 17:00", office.Press(ConsoleKey.LeftArrow).Type("1930").Press(ConsoleKey.Enter).ToText());
        TimePicker night = Picker().Range(new TimeOnly(22, 0), new TimeOnly(6, 0));
        Assert.True(night.Start(new TimeOnly(2, 0)).IsValid);
        Assert.True(night.Start(new TimeOnly(23, 0)).IsValid);
        Assert.False(night.Start(new TimeOnly(12, 0)).IsValid);
        Assert.Equal(new TimeOnly(0, 0), night.Start(new TimeOnly(23, 0)).Press(ConsoleKey.UpArrow).Time);
    }

    // ---------- asking ----------

    [Fact]
    public void It_asks_with_keys_and_in_a_pipe()
    {
        string log = PromptTests.Recorded(() => Assert.Equal(new TimeOnly(15, 30), Picker(PromptTests.Keys("", ConsoleKey.UpArrow, ConsoleKey.Enter)).Ask()));
        Assert.Equal("✓ Start  15:30\n", log);
        PipeTests.With("9:15\n7:05 pm\n\n", () =>
        {
            Assert.Equal(new TimeOnly(9, 15), Picker().Ask());
            Assert.Equal(new TimeOnly(19, 5), Picker().AmPm().Ask());
            Assert.Equal(new TimeOnly(8, 0), Picker().Default(new TimeOnly(8, 0)).Ask());
        });
        PipeTests.With("25:00\n", () => Assert.Throws<InvalidOperationException>(() => Picker().Ask()));
        UI.Test(() => Assert.Equal(new TimeOnly(10, 0), UI.PickTime("At", new TimeOnly(9, 0))), keys => keys.See("▐09▌: 00").Press(ConsoleKey.UpArrow).Enter()).Contains("✓ At  10:00");
        Assert.Equal(new TimeOnly(14, 30), Picker().Press(ConsoleKey.UpArrow).Reset().Time);
    }
}
