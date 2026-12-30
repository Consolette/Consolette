using System.Globalization;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A day, some days and a day with a time, chosen in a calendar.</summary>
public sealed class DatePickerTests
{
    private static readonly DateOnly Monday = new(2027, 1, 11), Friday = new(2027, 1, 15);

    private static DatePicker Picker(IInputReader? reader = null) => new DatePicker("Delivery", reader).Today(Monday).Start(Friday);

    /// <summary>What a window with this number of rows shows.</summary>
    internal static string Low(UiComponent component, int width, int height)
    {
        var buffer = ScreenBuffer.Create(width, height);
        int rows = component.RenderComponent(buffer, 0, 0, width, height);
        return string.Join("\n", Enumerable.Range(0, rows).Select(y => Shown.Row(buffer, y)));
    }

    // ---------- the picture ----------

    [Fact]
    public void The_calendar_stands_below_the_question() => Shown.Is("""
        ? Delivery  Fri, 15 Jan 2027
               ‹ January 2027 ›
          Mo  Tu  We  Th  Fr  Sa  Su
                           1   2   3
           4   5   6•  7   8   9  10
          11  12  13  14 ▐15▌ 16  17
          18  19  20  21  22  23  24
          25  26  27  28  29  30  31
          ←→ day   ↑↓ week   Enter choose   PgUp/PgDn month
        """, Picker().Mark(new DateOnly(2027, 1, 6), Tone.Warning, "Epiphany"));

    [Fact]
    public void A_narrow_window_gets_a_narrow_calendar_and_then_only_the_day()
    {
        Shown.Is("""
            ? Delivery
              Fri, 15 Jan 2027
              ‹ January 2027 ›
            Mo Tu We Th Fr Sa Su
                         1  2  3
             4  5  6  7  8  9 10
            11 12 13 14▐15▌16 17
            18 19 20 21 22 23 24
            25 26 27 28 29 30 31
              ←→ day   ↑↓ week
            """, Picker(), 22);
        Shown.Is("""
            ? Delivery
              15 Jan
              ←→ day
            """, Picker(), 12);
    }

    [Fact]
    public void A_low_window_keeps_the_week_of_the_cursor()
    {
        Assert.Equal("""
            ? Delivery  Fri, 15 Jan 2027
              Mo  Tu  We  Th  Fr  Sa  Su
               4   5   6   7   8   9  10
              11  12  13  14 ▐15▌ 16  17
              ←→ day   ↑↓ week   Enter choose   PgUp/PgDn month
            """, Low(Picker(), 60, 5));
        // Then the names of the keys go, and at the end there is only the week.
        Assert.Equal("""
            ? Delivery  Fri, 15 Jan 2027
             ‹  11   12   13   14  ▐15▌  16   17   ›
            """, Low(Picker(), 60, 2));
        Assert.Contains("▐15▌", Low(Picker(), 60, 1));
    }

    [Fact]
    public void Every_size_works()
    {
        foreach (DatePickerStyle style in DatePickerStyles.All)
        {
            foreach (int width in new[] { 1, 2, 5, 8, 12, 20, 21, 22, 28, 33, 40, 62, 63, 64, 66, 80, 200 })
            {
                for (int height = 1; height <= 14; height++)
                {
                    string shown = Low(Picker().Style(style), width, height);
                    Assert.True(shown.Split('\n').Length <= height);
                    if (width >= 20 && height >= 3) Assert.True(shown.Contains("15"), $"{width}x{height}\n{shown}");
                }
            }
        }
    }

    [Fact]
    public void The_height_does_not_jump_from_month_to_month()
    {
        DatePicker picker = Picker().Start(new DateOnly(2027, 5, 31));
        int rows = picker.Rows(60); // May 2027 needs six weeks
        Assert.Equal(rows, picker.Press(ConsoleKey.PageDown).Rows(60));
        Assert.Equal(rows, picker.Press(ConsoleKey.PageUp).Press(ConsoleKey.PageUp).Rows(60));
    }

    [Fact]
    public void Without_colors_a_closed_day_has_a_sign()
    {
        string plain = Picker().Disable(DayOfWeek.Sunday).ToText(60);
        Assert.Contains("17×", plain);
        Assert.Contains("▐15▌", plain);
        Assert.DoesNotContain("×", Shown.Text(Picker().Disable(DayOfWeek.Sunday)));
        Assert.Contains("\x1b[", Picker().ToAnsi(60));
    }

    [Fact]
    public void Two_months_stand_still_while_the_day_is_on_one_of_them()
    {
        DatePicker picker = Picker().Style(DatePickerStyles.Twin);
        Assert.Contains("January 2027", Shown.Text(picker, 80));
        string text = Shown.Text(picker.Press(ConsoleKey.PageDown), 80);
        Assert.Contains("January 2027", text);
        Assert.Contains("February 2027", text);
        text = Shown.Text(picker.Press(ConsoleKey.PageDown), 80);
        Assert.DoesNotContain("January", text);
        Assert.Contains("March 2027", text);
        // One month when there is no room for two: the one of the day.
        Assert.Contains("‹ March 2027 ›", Shown.Text(picker, 60));
        Assert.DoesNotContain("February", Shown.Text(picker, 60));
    }

    [Fact]
    public void There_are_different_looks() =>
        Shown.Presets<DatePickerStyle>(typeof(DatePickerStyles), style => Picker().Style(style).Disable(DayOfWeek.Sunday).Mark(Monday));

    // ---------- keys ----------

    [Theory]
    [InlineData(ConsoleKey.LeftArrow, ConsoleModifiers.None, "2027-01-14")]
    [InlineData(ConsoleKey.RightArrow, ConsoleModifiers.None, "2027-01-16")]
    [InlineData(ConsoleKey.UpArrow, ConsoleModifiers.None, "2027-01-08")]
    [InlineData(ConsoleKey.DownArrow, ConsoleModifiers.None, "2027-01-22")]
    [InlineData(ConsoleKey.PageUp, ConsoleModifiers.None, "2026-12-15")]
    [InlineData(ConsoleKey.PageDown, ConsoleModifiers.None, "2027-02-15")]
    [InlineData(ConsoleKey.PageUp, ConsoleModifiers.Shift, "2026-01-15")]
    [InlineData(ConsoleKey.PageDown, ConsoleModifiers.Control, "2028-01-15")]
    [InlineData(ConsoleKey.LeftArrow, ConsoleModifiers.Shift, "2026-12-15")]
    [InlineData(ConsoleKey.RightArrow, ConsoleModifiers.Control, "2027-02-15")]
    [InlineData(ConsoleKey.UpArrow, ConsoleModifiers.Shift, "2026-01-15")]
    [InlineData(ConsoleKey.DownArrow, ConsoleModifiers.Control, "2028-01-15")]
    [InlineData(ConsoleKey.Home, ConsoleModifiers.None, "2027-01-01")]
    [InlineData(ConsoleKey.End, ConsoleModifiers.None, "2027-01-31")]
    [InlineData(ConsoleKey.T, ConsoleModifiers.None, "2027-01-11")]
    [InlineData(ConsoleKey.M, ConsoleModifiers.None, "2027-02-15")]
    [InlineData(ConsoleKey.Y, ConsoleModifiers.None, "2028-01-15")]
    public void Keys_move_the_cursor(ConsoleKey key, ConsoleModifiers with, string expected) =>
        Assert.Equal(DateOnly.ParseExact(expected, "yyyy-MM-dd", CultureInfo.InvariantCulture), Picker().Press(key, with).Day);

    [Fact]
    public void A_short_month_takes_its_last_day() =>
        Assert.Equal(new DateOnly(2027, 2, 28), Picker().Start(new DateOnly(2027, 1, 31)).Press(ConsoleKey.PageDown).Day);

    [Theory]
    [InlineData("2027-02-03", "2027-02-03")]
    [InlineData("3.2.2027", "2027-02-03")]
    [InlineData("20270203", "2027-02-03")]
    [InlineData("12-28", "2027-12-28")]
    [InlineData("28", "2027-01-28")]
    [InlineData("+3", "2027-01-18")]
    [InlineData("-3", "2027-01-12")]
    [InlineData("+2w", "2027-01-29")]
    [InlineData("+1m", "2027-02-15")]
    [InlineData("+1y", "2028-01-15")]
    public void A_typed_day_moves_the_cursor(string typed, string expected)
    {
        DatePicker picker = Picker().Type(typed);
        Assert.Equal(DateOnly.ParseExact(expected, "yyyy-MM-dd", CultureInfo.InvariantCulture), picker.Day);
        Assert.True(picker.Press(ConsoleKey.Enter).IsAnswered);
    }

    [Fact]
    public void A_text_that_is_no_day_is_refused_and_the_arrows_remove_it()
    {
        DatePicker picker = Picker().Type("2027-13").Press(ConsoleKey.Enter);
        Assert.False(picker.IsAnswered);
        Assert.Contains("✗", picker.ToText());
        Assert.Equal(Friday, picker.Day);
        picker.Press(ConsoleKey.RightArrow);
        Assert.DoesNotContain("✗", picker.ToText());
        Assert.DoesNotContain("2027-13", picker.ToText());
        for (int i = 0; i < 9; i++) picker.Type("2").Press(ConsoleKey.Backspace).Press(ConsoleKey.Backspace);
        Assert.Equal(new DateOnly(2027, 1, 16), picker.Day);
    }

    // ---------- what is possible ----------

    [Fact]
    public void Days_outside_of_the_range_cannot_be_reached_or_typed()
    {
        DatePicker picker = Picker().Range(new DateOnly(2027, 1, 14), new DateOnly(2027, 1, 20));
        Assert.Equal(new DateOnly(2027, 1, 14), picker.Press(ConsoleKey.PageUp).Day);
        Assert.Equal(new DateOnly(2027, 1, 20), picker.Press(ConsoleKey.PageDown).Day);
        picker.Type("2027-03-01").Press(ConsoleKey.Enter);
        Assert.Contains("Please choose a day from Thu, 14 Jan 2027 to Wed, 20 Jan 2027", picker.ToText(100));
        Assert.Contains("The first possible day is", Picker().Min(Friday).Type("2027-01-01").Press(ConsoleKey.Enter).ToText(100));
        Assert.Contains("The last possible day is", Picker().Max(Friday).Type("2027-02-01").Press(ConsoleKey.Enter).ToText(100));
        Assert.Equal(new DateOnly(2027, 1, 14), new DatePicker("Day").Today(Monday).Range(new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 14)).Day);
    }

    [Fact]
    public void A_closed_day_says_why()
    {
        DatePicker picker = Picker().Disable(day => day == Friday ? "the truck is full" : null).Start(Friday);
        Assert.Contains("Fri, 15 Jan 2027  the truck is full", picker.ToText());
        picker.Press(ConsoleKey.Enter);
        Assert.False(picker.IsAnswered);
        Assert.Contains("✗ the truck is full", picker.ToText());
        Assert.Single(picker.ToText().Split('\n'), row => row.Contains("the truck is full"));
        Assert.Equal(new DateOnly(2027, 1, 16), picker.Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter).Answer);
    }

    [Fact]
    public void Without_a_start_the_cursor_goes_to_the_first_possible_day()
    {
        Assert.Equal(Monday, new DatePicker("Day").Today(Monday).Day);
        Assert.Equal(new DateOnly(2027, 1, 13), new DatePicker("Day").Today(Monday).Disable(DayOfWeek.Monday, DayOfWeek.Tuesday).Day);
        Assert.Equal(Friday, new DatePicker("Day").Today(Monday).Min(Friday).Day);
        // Every day is closed: the question still works and says why.
        Assert.False(new DatePicker("Day").Today(Monday).Disable(_ => "closed").Press(ConsoleKey.Enter).IsAnswered);
    }

    [Fact]
    public void The_ends_of_the_calendar_do_not_break_anything()
    {
        foreach (DateOnly end in new[] { DateOnly.MinValue, DateOnly.MaxValue })
        {
            foreach (DatePickerStyle style in DatePickerStyles.All)
            {
                DatePicker picker = new DatePicker("Day").Today(end).Start(end).Style(style);
                foreach (ConsoleKey key in new[] { ConsoleKey.LeftArrow, ConsoleKey.RightArrow, ConsoleKey.UpArrow, ConsoleKey.DownArrow, ConsoleKey.PageUp, ConsoleKey.PageDown, ConsoleKey.Home, ConsoleKey.End })
                {
                    Assert.NotEmpty(picker.Press(key).ToText(80));
                    Assert.NotEmpty(picker.Press(key, ConsoleModifiers.Shift).ToText(80));
                }

                Assert.NotEmpty(picker.Type("+99999999999").ToText(80));
            }
        }
    }

    // ---------- the answer ----------

    [Fact]
    public void One_line_stays()
    {
        string log = PromptTests.Recorded(() => Assert.Equal(new DateOnly(2027, 1, 16), Picker(PromptTests.Keys("", ConsoleKey.RightArrow, ConsoleKey.Enter)).Ask()));
        Assert.Equal("✓ Delivery  Sat, 16 Jan 2027\n", log);
        log = PromptTests.Recorded(() => Picker(PromptTests.Keys("\r")).Format("dd.MM.yyyy").Ask());
        Assert.Equal("✓ Delivery  15.01.2027\n", log);
    }

    [Fact]
    public void A_default_is_the_start_and_the_answer_without_a_terminal()
    {
        DatePicker picker = new DatePicker("Day").Today(Monday).Default(Friday);
        Assert.Equal(Friday, picker.Day);
        Assert.Equal(Friday, picker.Press(ConsoleKey.RightArrow).Reset().Day);
        string log = PipeTests.With("\n2027-02-03\n+1\n", () =>
        {
            Assert.Equal(Friday, new DatePicker("A").Today(Monday).Default(Friday).Ask());
            Assert.Equal(new DateOnly(2027, 2, 3), new DatePicker("B").Today(Monday).Ask());
            Assert.Equal(new DateOnly(2027, 1, 12), new DatePicker("C").Today(Monday).Ask());
            Assert.Equal(Friday, new DatePicker("D").Today(Monday).Default(Friday).Ask()); // no more lines
        });
        Assert.Equal("✓ A  Fri, 15 Jan 2027\n✓ B  Wed, 3 Feb 2027\n✓ C  Tue, 12 Jan 2027\n✓ D  Fri, 15 Jan 2027\n", log);
        PipeTests.With("soon\n", () => Assert.Throws<InvalidOperationException>(() => new DatePicker("Day").Today(Monday).Ask()));
        PipeTests.With("2027-01-17\n", () => Assert.Throws<InvalidOperationException>(() => new DatePicker("Day").Today(Monday).Disable(DayOfWeek.Sunday).Ask()));
    }

    [Fact]
    public void The_clock_of_the_output_says_which_day_is_today()
    {
        UiOutput before = UI.Output;
        var screen = new MemoryScreen();
        UI.Output = screen;
        try
        {
            Assert.Equal(DateOnly.FromDateTime(screen.Clock.GetLocalNow().DateTime), new DatePicker("Day").Day);
            Assert.Equal(TimeOnly.FromDateTime(screen.Clock.GetLocalNow().DateTime), new TimePicker("Time").Time);
        }
        finally
        {
            UI.Output = before;
        }
    }

    [Fact]
    public void The_short_way_asks_at_once() =>
        UI.Test(() =>
        {
            Assert.Equal(new DateOnly(2027, 1, 16), UI.PickDate("Delivery", start: Friday));
            Assert.Equal(new DateSpan(Friday, new DateOnly(2027, 1, 22)), UI.PickDates("Trip", start: Friday));
            Assert.Equal(new DateTime(2027, 1, 15, 15, 30, 0), UI.PickDateTime("Meeting", new DateTime(2027, 1, 15, 14, 30, 0)));
        }, keys => keys.See("January 2027").Press(ConsoleKey.RightArrow).Enter().See("Trip").Enter().Press(ConsoleKey.DownArrow).Enter()
            .See("Meeting").Enter().Press(ConsoleKey.UpArrow).Enter())
        .Contains("✓ Meeting  Fri, 15 Jan 2027  15:30");

    [Fact]
    public void Names_and_the_first_day_of_the_week_can_be_changed()
    {
        string text = Picker().Names(["J", "F", "M", "A", "M", "J", "J", "A", "S", "O", "N", "D"], ["lu", "ma", "mi", "ju", "vi", "sá", "do"]).StartsOn(DayOfWeek.Sunday).WeekNumbers().ToText();
        Assert.Contains("do  lu  ma  mi  ju  vi  sá", text);
        Assert.Contains("‹ J 2027 ›", text);
        Assert.Throws<ArgumentException>(() => Picker().Names(["one"], ["two"]));
    }

    // ---------- some days ----------

    private static DateSpanPicker Trip(IInputReader? reader = null) => new DateSpanPicker("Trip", reader).Today(Monday).Start(Friday);

    [Fact]
    public void Two_Enters_choose_the_first_and_the_last_day()
    {
        DateSpanPicker trip = Trip().Press(ConsoleKey.Enter);
        Assert.False(trip.IsAnswered);
        trip.Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow);
        Shown.Is("""
            ? Trip  Fri, 15 Jan – Fri, 29 Jan 2027  15 days
                   ‹ January 2027 ›
              Mo  Tu  We  Th  Fr  Sa  Su
                               1   2   3
               4   5   6   7   8   9  10
              11  12  13  14  15──16──17─
             ─18──19──20──21──22──23──24─
             ─25──26──27──28─▐29▌ 30  31
              ←→ day   ↑↓ week   Enter last day   PgUp/PgDn month
            """, trip);
        trip.Press(ConsoleKey.Enter);
        Assert.Equal(new DateSpan(Friday, new DateOnly(2027, 1, 29)), trip.Answer);
        Assert.Equal("✓ Trip  Fri, 15 Jan – Fri, 29 Jan 2027  15 days", trip.ToText().TrimEnd());
    }

    [Fact]
    public void The_days_can_be_chosen_from_the_end_to_the_beginning_and_Backspace_goes_back()
    {
        DateSpanPicker trip = Trip().Press(ConsoleKey.Enter).Press(ConsoleKey.UpArrow).Press(ConsoleKey.Enter);
        (DateOnly from, DateOnly to) = trip.Answer;
        Assert.Equal((new DateOnly(2027, 1, 8), Friday), (from, to));
        trip = Trip().Press(ConsoleKey.Enter).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Backspace);
        Assert.Equal(Friday, trip.Day);
        Assert.Contains("Enter first day", trip.ToText());
    }

    [Fact]
    public void A_trip_has_limits()
    {
        DateSpanPicker trip = Trip().MinDays(2).MaxDays(5).Press(ConsoleKey.Enter).Press(ConsoleKey.Enter);
        Assert.Contains("✗ Please choose at least 2 days", trip.ToText());
        Assert.Contains("✗ Please choose at most 5 days", trip.Press(ConsoleKey.DownArrow).ToText());
        Assert.True(trip.Type("+4").Press(ConsoleKey.Enter).IsAnswered is false); // four days after the 22nd
        Assert.False(Trip().Disable(DayOfWeek.Friday).Press(ConsoleKey.Enter).Press(ConsoleKey.Enter).IsAnswered);
    }

    [Fact]
    public void A_trip_with_a_default_needs_one_Enter()
    {
        DateSpanPicker trip = Trip().Default(Monday, Friday);
        Assert.Equal(new DateSpan(Monday, Friday), Trip().Default(Monday, Friday).Press(ConsoleKey.Enter).Answer);
        Assert.Contains("Mon, 11 Jan – Fri, 15 Jan 2027  5 days", trip.ToText());
        trip.Press(ConsoleKey.RightArrow); // begins with new days
        Assert.Contains("Tue, 12 Jan 2027 – …", trip.ToText());
        Assert.Contains("5 days", trip.Reset().ToText());
        PipeTests.With("2027-01-20 2027-01-18\n\n", () =>
        {
            Assert.Equal(3, Trip().Ask().Days);
            Assert.Equal(5, Trip().Default(Monday, Friday).Ask().Days);
        });
    }

    [Fact]
    public void A_span_knows_its_days()
    {
        var span = new DateSpan(Monday, Friday);
        Assert.Equal(5, span.Days);
        Assert.True(span.Contains(Monday) && span.Contains(Friday));
        Assert.False(span.Contains(new DateOnly(2027, 1, 16)));
    }

    // ---------- with a time ----------

    /// <summary>Works on a screen whose clock shows this time of 1 January 2026.</summary>
    private static void At(TimeOnly time, Action work)
    {
        var screen = new MemoryScreen();
        screen.Wait((time - TimeOnly.FromDateTime(screen.Clock.GetLocalNow().DateTime)).TotalSeconds);
        Assert.Equal(new DateTime(2026, 1, 1).Add(time.ToTimeSpan()), screen.Clock.GetLocalNow().DateTime);
        screen.Run(work);
    }

    private static DateTime First(DateTimePicker picker) => picker.Press(ConsoleKey.Enter).Press(ConsoleKey.Enter).Answer;

    [Fact]
    public void The_first_moment_is_never_in_the_past()
    {
        At(new TimeOnly(23, 58, 30), () =>
        {
            Assert.Equal(new DateTime(2026, 1, 2), First(new DateTimePicker("Start").Step(15)));
            Assert.Equal(new DateTime(2026, 1, 1, 23, 58, 0), First(new DateTimePicker("Start")));
            Assert.Equal(new DateTime(2027, 1, 12), First(new DateTimePicker("Start").Today(Monday).Step(15)));
            Assert.Equal(new DateTime(2026, 1, 2, 8, 0, 0), First(new DateTimePicker("Start").Times(new TimeOnly(8, 0), new TimeOnly(17, 0))));
            Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), First(new DateTimePicker("Start").Start(new DateTime(2026, 1, 1, 9, 0, 0)).Step(15)));
            Assert.Equal(new TimeOnly(0, 0), new TimePicker("Start").Step(15).Time);
        });
    }

    [Fact]
    public void The_first_moment_of_a_night_can_be_today()
    {
        At(new TimeOnly(18, 0), () =>
        {
            Assert.Equal(new DateTime(2026, 1, 1, 18, 0, 0), First(new DateTimePicker("Start").Step(15)));
            Assert.Equal(new DateTime(2026, 1, 1, 22, 0, 0), First(new DateTimePicker("Start").Times(new TimeOnly(22, 0), new TimeOnly(6, 0))));
            Assert.Equal(new DateTime(2026, 1, 1, 20, 0, 0), First(new DateTimePicker("Start").Times(new TimeOnly(20, 0), new TimeOnly(21, 0))));
        });
    }

    [Fact]
    public void The_next_day_must_be_possible_too()
    {
        At(new TimeOnly(23, 58), () =>
        {
            Assert.Equal(new DateTime(2026, 1, 5), First(new DateTimePicker("Start").Step(15).Disable(DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday)));
            Assert.Equal(new DateTime(2026, 1, 9), First(new DateTimePicker("Start").Step(15).Range(new DateOnly(2026, 1, 9), new DateOnly(2026, 1, 12))));
            Assert.Equal(DateOnly.MaxValue, new DateTimePicker("Start").Step(15).Today(DateOnly.MaxValue).Day);
        });
    }

    private static DateTimePicker Meeting() => new DateTimePicker("Meeting").Today(Monday).Start(new DateTime(2027, 1, 15, 14, 30, 0));

    [Fact]
    public void Enter_goes_from_the_day_to_the_time()
    {
        DateTimePicker meeting = Meeting().Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter);
        Assert.False(meeting.IsAnswered);
        Assert.Contains("Sat, 16 Jan 2027  ▐14▌: 30", meeting.ToText());
        meeting.Press(ConsoleKey.UpArrow).Press(ConsoleKey.Tab).Press(ConsoleKey.RightArrow).Press(ConsoleKey.Tab);
        Assert.Contains("Sun, 17 Jan 2027  ▐15▌: 30", meeting.ToText());
        Assert.Equal(new DateTime(2027, 1, 17, 15, 30, 0), meeting.Press(ConsoleKey.Enter).Answer);
        Assert.Equal("✓ Meeting  Sun, 17 Jan 2027  15:30", meeting.ToText().TrimEnd());
    }

    [Fact]
    public void The_time_stands_beside_the_calendar() => Shown.Is("""
        ? Meeting  Fri, 15 Jan 2027  ▐14▌: 30
               ‹ January 2027 ›
          Mo  Tu  We  Th  Fr  Sa  Su        16   00
                           1   2   3        15   45
           4   5   6   7   8   9  10     ▸ ▐14▌: 30  ◂
          11  12  13  14 ▐15▌ 16  17        13   15
          18  19  20  21  22  23  24        12   00
          25  26  27  28  29  30  31
          ↑↓ change   ←→ next part   Enter take   Tab day   0-9 type
        """, Meeting().Step(15).Style(TimePickerStyles.Wheel).Press(ConsoleKey.Tab));

    [Fact]
    public void Both_parts_have_their_limits()
    {
        DateTimePicker meeting = Meeting().Times(new TimeOnly(8, 0), new TimeOnly(17, 0)).Step(30).Max(Friday).Press(ConsoleKey.Enter).Type("1810").Press(ConsoleKey.Enter);
        Assert.Contains("✗ Please choose a time from 08:00 to 17:00", meeting.ToText());
        Assert.Contains("steps of 30 minutes", meeting.Press(ConsoleKey.Tab).Press(ConsoleKey.Tab).Type("1610").ToText());
        PipeTests.With("2027-01-14 09:30\n2027-01-14T10:00\nnow\n", () =>
        {
            Assert.Equal(new DateTime(2027, 1, 14, 9, 30, 0), Meeting().Ask());
            Assert.Equal(new DateTime(2027, 1, 14, 10, 0, 0), Meeting().AmPm().Ask());
            Assert.Throws<InvalidOperationException>(() => Meeting().Ask());
        });
    }

    [Fact]
    public void A_moment_fits_every_size()
    {
        foreach (TimePickerStyle time in TimePickerStyles.All)
        {
            foreach (int width in new[] { 1, 5, 9, 14, 20, 30, 45, 60, 80 })
            {
                for (int height = 1; height <= 13; height += 2) Assert.NotEmpty(Low(Meeting().Style(time).Press(ConsoleKey.Tab), width, height));
            }
        }
    }
}
