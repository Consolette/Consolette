namespace Consolette.Cli.Tests;

/// <summary>The commands that ask for a day, a time, a color, a number, switches and stars.</summary>
public class ValueTests
{
    /// <summary>Tests with the day of today. When midnight comes in between, they begin again with the new day.</summary>
    private static void OnOneDay(Action<DateOnly> test)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        try
        {
            test(today);
        }
        catch when (today != DateOnly.FromDateTime(DateTime.Now))
        {
            test(DateOnly.FromDateTime(DateTime.Now));
        }
    }

    [Fact]
    public void Date_prints_a_day_that_a_script_can_read()
    {
        Assert.Equal((0, "2026-12-25"), Cui.Ask(k => k.See("24 Dec 2026").Right().Enter(), "date", "Day", "--default", "2026-12-24"));
        Assert.Equal((0, "24.12.2026"), Cui.Ask(k => k.Enter(), "date", "Day", "--default", "2026-12-24", "--format", "dd.MM.yyyy"));
        OnOneDay(today => Assert.Equal((0, today.AddDays(7).ToString("yyyy-MM-dd")), Cui.Ask(k => k.Enter(), "date", "Day", "--default", "+7")));
        Assert.Equal((0, "2026-12-24"), Cui.Ask(k => k.Right().Enter(), "date", "Day", "--default", "2026-12-24", "--max", "2026-12-24"));
        Assert.Equal((0, "2026-12-24T08:30"), Cui.Ask(k => k.Enter().Enter(), "date", "Start", "--default", "2026-12-24", "--time=08:30"));
        Assert.Equal((130, ""), Cui.Ask(k => k.Escape(), "date", "Day"));
        Assert.Contains("soon", Cui.Wrong("date", "Day", "--min", "soon"));
    }

    [Fact]
    public void Dates_prints_the_first_and_the_last_day()
    {
        Assert.Equal((0, "2026-12-24\n2026-12-26"), Cui.Ask(k => k.Enter(), "dates", "Holiday", "--default", "2026-12-24,2026-12-26"));
        OnOneDay(today => Assert.Equal((0, $"{today:yyyy-MM-dd}\n{today.AddDays(2):yyyy-MM-dd}"), Cui.Ask(k => k.Enter().Right(2).Enter(), "dates", "Holiday")));
    }

    [Fact]
    public void Time_and_color()
    {
        Assert.Equal((0, "22:15"), Cui.Ask(k => k.Right().Up().Enter(), "time", "At", "--default", "22:00", "--step", "15"));
        Assert.Equal((0, "#ff8800"), Cui.Ask(k => k.Enter(), "color", "Accent", "--default", "#ff8800"));
        Assert.Contains("nocolor", Cui.Wrong("color", "Accent", "--default", "nocolor"));
    }

    [Fact]
    public void Slide_prints_one_or_two_numbers()
    {
        Assert.Equal((0, "45"), Cui.Ask(k => k.See("40%").Right().Enter(), "slide", "Volume", "--default", "40", "--step", "5", "--unit", "%"));
        Assert.Equal((0, "50\n200"), Cui.Ask(k => k.Enter(), "slide", "Price", "--max", "500", "--range", "--default", "50,200"));
        Assert.Contains("--max must be more", Cui.Wrong("slide", "Price", "--min", "9", "--max", "1"));
        Assert.Contains("500 is not between 0 and 100", Cui.Wrong("slide", "Price", "--default", "500"));
        Assert.Contains("two numbers", Cui.Wrong("slide", "Price", "--range", "--default", "5"));
    }

    [Fact]
    public void Toggle_prints_on_and_off()
    {
        Assert.Equal((0, "on"), Cui.Ask(k => k.Space().Enter(), "toggle", "Dark"));
        Assert.Equal((0, "on"), Cui.Ask(k => k.Enter(), "toggle", "Dark", "--on"));
        Assert.Equal((0, "dark=off\nsounds=off\nbackup=on"), Cui.Ask(k => k.Space().Enter(), "toggle", "Settings", "dark=on", "sounds", "backup=yes"));
        Assert.Contains("on or off", Cui.Wrong("toggle", "Settings", "dark=maybe", "sounds"));
        Assert.Contains("two switches", Cui.Wrong("toggle", "Settings", "dark", "dark"));
    }

    [Fact]
    public void Rate_prints_the_stars() => Assert.Equal((0, "4"), Cui.Ask(k => k.Type("4").Enter(), "rate", "How was it?"));

    [Fact]
    public void Rate_has_words_for_the_stars()
    {
        Assert.Equal((0, "3"), Cui.Ask(k => k.Type("3").See("great").Enter(), "rate", "How was it?", "--max", "3", "--words", "bad,good,great"));
        Assert.Contains("from 1 to 5", Cui.Wrong("rate", "How was it?", "--default", "9"));
    }
}
