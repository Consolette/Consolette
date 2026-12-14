using Xunit;

namespace Consolette.Tests;

/// <summary>What is the same for all questions with a picture: the calendar, the slider, the switches, the stars and the colors.</summary>
public sealed class PickerTests
{
    private static readonly DateOnly Monday = new(2027, 1, 11);

    private static IEnumerable<UiComponent> Everything() =>
    [
        .. DatePickerStyles.All.Select(style => new DatePicker("Day").Today(Monday).Mark(Monday.AddDays(2)).Disable(DayOfWeek.Sunday).Style(style)),
        .. DatePickerStyles.All.Select(style => new DateSpanPicker("Days").Today(Monday).Default(Monday, Monday.AddDays(9)).Style(style)),
        .. TimePickerStyles.All.Select(style => new TimePicker("Time").Start(new TimeOnly(14, 30)).AmPm().Seconds().Style(style)),
        .. TimePickerStyles.All.Select(style => new DateTimePicker("Moment").Today(Monday).Start(Monday.ToDateTime(new TimeOnly(9, 0))).Style(style).Press(ConsoleKey.Tab)),
        .. SliderStyles.All.Select(style => new Slider("Volume").Zones((50, Tone.Warning)).Ends("low", "high").Default(60).Style(style)),
        .. SliderStyles.All.Select(style => new RangeSlider("Price").Default(20, 60).Style(style)),
        .. ToggleStyles.All.Select(style => new Toggle("Dark mode").Default(true).Style(style)),
        .. ToggleStyles.All.Select(style => new Toggles("Settings").Group("All", g => g.Add("Sounds", true, "loud").Add("News")).Style(style)),
        .. RatingStyles.All.Select(style => new Rating("Stars").Words("bad", "good").Default(3).Style(style)),
        .. ColorPickerStyles.All.SelectMany(style => new[] { new ColorPicker("Color").Default("orange").Style(style), new ColorPicker("Color").Hues().Style(style) }),
    ];

    [Fact]
    public void A_theme_for_old_terminals_uses_only_ascii()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        foreach (UiComponent one in Everything())
        {
            foreach (int width in new[] { 80, 40, 18 })
            {
                string text = Shown.Text(one, width), other = string.Concat(text.Where(c => c > 127).Distinct());
                Assert.True(other.Length == 0, $"{one.GetType().Name} at {width} prints {other}\n{text}");
            }
        }
    }

    [Fact]
    public void Every_picture_has_more_than_one_color()
    {
        foreach (UiComponent one in Everything())
        {
            string ansi = one.ToAnsi(80);
            int colors = System.Text.RegularExpressions.Regex.Matches(ansi, @"38;2;\d+;\d+;\d+").Select(match => match.Value).Distinct().Count();
            Assert.True(colors >= 3, $"{one.GetType().Name} has {colors} colors\n{one.ToText(80)}");
        }
    }

    [Fact]
    public void They_stand_in_other_components()
    {
        string text = new Pane(new Columns(new DatePicker("Day").Today(Monday), new Slider("Volume").Style(SliderStyles.Scale))).Title("Setup").ToText(100);
        Assert.Contains("‹ January 2027 ›", text);
        Assert.Contains("Volume", text);
        Assert.All(text.TrimEnd().Split('\n'), row => Assert.True(row.TrimEnd().Length <= 100));
    }

    [Fact]
    public async Task They_can_be_awaited()
    {
        UiOutput before = UI.Output;
        UI.Output = UiOutput.Record();
        try
        {
            Assert.Equal(Monday, await new DatePicker("Day", PromptTests.Keys("\r")).Today(Monday).AskAsync());
            Assert.Equal(new TimeOnly(8, 0), await new TimePicker("Time", PromptTests.Keys("8:00\r")).AskAsync());
            Assert.Equal(7, await new Slider("Volume", PromptTests.Keys("7\r")).AskAsync());
        }
        finally
        {
            UI.Output = before;
        }
    }

    [Fact]
    public void Esc_gives_no_answer()
    {
        PromptTests.Recorded(() =>
        {
            Assert.False(new DatePicker("Day", PromptTests.Keys("", ConsoleKey.Escape)).Today(Monday).TryAsk(out _));
            Assert.False(new Toggles("Settings", PromptTests.Keys("", ConsoleKey.Escape)).Add("a").TryAsk(out _));
            Assert.Throws<OperationCanceledException>(() => new ColorPicker("Color", PromptTests.Keys("", ConsoleKey.Escape)).Ask());
        });
    }

    [Fact]
    public void Validate_and_Help_work_as_in_every_question()
    {
        DatePicker day = new DatePicker("Day").Today(Monday).Help("We are closed in summer.").Validate(x => x.Month == 1 ? "Not in January" : null).Press(ConsoleKey.Enter);
        Assert.Contains("✗ Not in January", day.ToText());
        Assert.Equal(new DateOnly(2027, 2, 11), day.Press(ConsoleKey.PageDown).Press(ConsoleKey.Enter).Answer);
        Assert.Contains("We are closed in summer.", new DatePicker("Day").Today(Monday).Help("We are closed in summer.").ToText());
        Assert.Contains("✗ Too loud", new Slider("Volume").Default(90).Validate(x => x > 80 ? "Too loud" : null).Press(ConsoleKey.Enter).ToText());
    }
}
