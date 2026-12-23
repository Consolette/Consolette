using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>A date is read the same way in every question.</summary>
public sealed class DateTextTests
{
    public sealed class Trip
    {
        public DateOnly First { get; set; } = new(2027, 1, 11);

        public DateOnly? Last { get; set; }

        public DateTime? Meeting { get; set; }
    }

    private static string Ask<T>(string typed) where T : IParsable<T> => Answers.TryParse(typed, out T day, out string problem) ? Answers.Text(day) : problem;

    [Theory]
    [InlineData("2026-03-05", "2026-03-05")]
    [InlineData("05.03.2026", "2026-03-05")]
    [InlineData("5. 3. 2026.", "2026-03-05")]
    [InlineData("05.03.26", "2026-03-05")]
    [InlineData("28/12/2026", "2026-12-28")]
    [InlineData("12/28/2026", "2026-12-28")]
    [InlineData("5 March 2026", "2026-03-05")]
    [InlineData("March 5, 2026", "2026-03-05")]
    [InlineData("01/02/2026", "\"01/02/2026\" can be two days. Please type 2026-01-02 or 2026-02-01")]
    [InlineData("5 3 2026", "Please type a date like 2026-12-28")]
    [InlineData("2026-12", "Please type a date like 2026-12-28")]
    [InlineData("31.2.2026", "Please type a date like 2026-12-28")]
    public void A_day_means_the_same_everywhere(string typed, string expected)
    {
        Assert.Equal(expected, Ask<DateOnly>(typed));
        Assert.Equal(expected, Ask<DateTime>(typed));
        if (expected.Length > 10)
        {
            Assert.False(ValueText.TryRead(typeof(DateOnly), typed, out _));
            Assert.False(ValueText.TryRead(typeof(DateTime), typed, out _));
            return;
        }

        var day = DateOnly.Parse(expected, CultureInfo.InvariantCulture);
        Assert.True(ValueText.TryRead(typeof(DateOnly?), typed, out object? value));
        Assert.Equal(day, value);
        Assert.True(ValueText.TryRead(typeof(DateTime), typed, out value));
        Assert.Equal(day.ToDateTime(default), value);
        Assert.True(ValueText.TryRead(typeof(DateTimeOffset), typed, out value));
        Assert.Equal(day.ToDateTime(default), ((DateTimeOffset)value!).DateTime);
        if (char.IsLetter(typed[0]) || typed.Contains("March")) return; // a calendar takes no names
        PipeTests.With(typed + "\n", () => Assert.Equal(day, new DatePicker("Day").Today(new DateOnly(2027, 1, 11)).Ask()));
    }

    [Theory]
    [InlineData("2026-12-28 14:30", "2026-12-28 14:30")]
    [InlineData("28.12.2026 2:30 pm", "2026-12-28 14:30")]
    [InlineData("2026-12-28T14:30", "2026-12-28 14:30")]
    [InlineData("2026-12-28T14:30:00.25", "2026-12-28 14:30")]
    [InlineData("05/03/2026 14:30", "\"05/03/2026\" can be two days. Please type 2026-05-03 or 2026-03-05")]
    public void A_moment_is_a_day_and_a_time(string typed, string expected) => Assert.Equal(expected, Ask<DateTime>(typed));

    [Fact]
    public void The_question_shows_the_order_that_it_expects()
    {
        Shown.Is("? Birthday  year-month-day", new TextBox<DateOnly>("Birthday"));
        Assert.Contains("Last      year-month-day", new Form<Trip>("Trip").Rest().ToText());
        Assert.Contains("year-month-day hour:minute", new Form<Trip>("Trip").Rest().ToText());
        Shown.Is("? Birthday (2026-12-28)", new TextBox<DateOnly>("Birthday").Default(new DateOnly(2026, 12, 28)));
    }

    [Fact]
    public void The_calendar_shows_how_to_type_a_day_and_says_why_it_takes_none()
    {
        DatePicker box = new DatePicker("Day").Today(new DateOnly(2027, 1, 11)).Type("3/4");
        Assert.Contains("3/4  like 2026-12-28", box.ToText());
        Assert.Contains("✗ \"3/4\" can be two days. Please type 2027-03-04 or 2027-04-03", box.Press(ConsoleKey.Enter).ToText());
    }
}
