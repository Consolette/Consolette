using System.Globalization;
using Xunit;
using Calendar = Consolette.Calendar;

namespace Consolette.Tests;

public sealed class CalendarTests
{
    private static Calendar January() => new Calendar(2027, 1)
        .Mark(5, Tone.Success, "Release")
        .Mark(15, Tone.Error, "Audit")
        .Range(20, 26, Tone.Warning, "Team holiday")
        .Today(new DateOnly(2027, 1, 11));

    [Fact]
    public void A_year_and_a_month_are_enough()
    {
        Shown.Is("""
                    January 2027
             Mo  Tu  We  Th  Fr  Sa  Su
                              1   2   3
              4   5   6   7   8   9  10
             11  12  13  14  15  16  17
             18  19  20  21  22  23  24
             25  26  27  28  29  30  31
            """, new Calendar(2027, 1));
        // 28 days from Monday to Sunday: four weeks, and no empty one.
        Assert.Equal(6, new Calendar(2027, 2).Measure(80).Height);
        // 31 days from a Sunday on: six weeks.
        Assert.Equal(8, new Calendar(2027, 8).Measure(80).Height);
    }

    [Fact]
    public void Marks_can_be_seen_without_colors_and_are_listed()
    {
        Shown.Is("""
                    January 2027
             Mo  Tu  We  Th  Fr  Sa  Su
                              1   2   3
              4   5•  6   7   8   9  10
            ▐11▌ 12  13  14  15• 16  17
             18  19  20──21──22──23──24─
            ─25──26  27  28  29  30  31

             •  5        Release
             •  15       Audit
            ──  20 – 26  Team holiday
            """, January());
        Assert.DoesNotContain("Audit", Shown.Text(January().Legend(false)));
        // Marks without a text and marks of other months are not in the list.
        Assert.EndsWith("29  30  31", Shown.Text(new Calendar(2027, 1).Mark(5).Mark(new DateOnly(2027, 7, 1), Tone.Info, "Later")));
    }

    [Fact]
    public void Days_with_the_same_text_are_one_line()
    {
        var days = new[] { new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 12), new DateOnly(2027, 2, 9) };
        Assert.EndsWith(" •  5, 12  Backup", Shown.Text(new Calendar(2027, 1).Mark(days, Tone.Info, "Backup")));
        Assert.EndsWith(" •  5, 12 Jan, 9 Feb  Backup", Shown.Text(new Calendar(2027, 1).Mark(days, Tone.Info, "Backup").Months(2), 80));
    }

    [Fact]
    public void A_range_goes_through_the_end_of_the_month()
    {
        Calendar calendar = new Calendar(2027, 1).Months(2).Style(CalendarStyles.Compact)
            .Range(new DateOnly(2027, 2, 2), new DateOnly(2027, 1, 30), Tone.Info, "Move").Range(new DateOnly(2026, 12, 24), new DateOnly(2027, 1, 2), Tone.Error, "Closed");
        Shown.Is("""
            January 2027            February 2027
            Mo Tu We Th Fr Sa Su    Mo Tu We Th Fr Sa Su
                       ──1──2  3    ─1──2  3  4  5  6  7
             4  5  6  7  8  9 10     8  9 10 11 12 13 14
            11 12 13 14 15 16 17    15 16 17 18 19 20 21
            18 19 20 21 22 23 24    22 23 24 25 26 27 28
            25 26 27 28 29 30─31─

            ──  24 Dec – 2 Jan  Closed
            ──  30 Jan – 2 Feb  Move
            """, calendar);
    }

    [Fact]
    public void Months_stand_beside_each_other_as_long_as_they_fit()
    {
        Calendar calendar = new Calendar(2027, 1).Months(12);
        static int Beside(string text) => text.Split('\n')[0].Split("2027").Length - 1;
        Assert.Equal(4, Beside(Shown.Text(calendar, 160)));
        Assert.Equal(3, Beside(Shown.Text(calendar, 100)));
        Assert.Equal(2, Beside(Shown.Text(calendar, 64)));
        Assert.Equal(1, Beside(Shown.Text(calendar, 40)));
        Assert.Contains("December 2027", Shown.Text(calendar, 40));
    }

    [Fact]
    public void A_narrow_window_gets_a_simpler_calendar()
    {
        Shown.Is("""
                January 2027
            Mo Tu We Th Fr Sa Su
                         1  2  3
             4▐ 5▌ 6  7  8  9 10
            1] 12 13 14▐15▌16 17
            18 19 20━21━22━23━24━
            25━26 27 28 29 30 31

             ■  5
                Release
             ■  15
                Audit
            ━━  20 – 26
                Team holiday
            """.Replace("1] 12", "11]12"), January().Style(CalendarStyles.Heavy), 22);
        Shown.Is("""
            Jan 2027
             1  2  3
             4  5• 6
             7  8  9
            10▐11▌12
            13 14 15•
            16 17 18
            19 20─21─
            22─23─24─
            25─26 27
            28 29 30
            31
            """, January().Legend(false), 9);
        Assert.StartsWith("J\n1\n2\n3\n4\n5\n6\n7\n8\n9\n0\n1", Shown.Text(new Calendar(2027, 1), 1));
    }

    [Fact]
    public void Weeks_have_numbers_and_can_start_on_any_day()
    {
        Shown.Is("""
             January 2027
                │ Mo  Tu  We  Th  Fr  Sa  Su
            ────┼────────────────────────────
             53 │                  1   2   3
              1 │  4   5   6   7   8   9  10
              2 │ 11  12  13  14  15  16  17
              3 │ 18  19  20  21  22  23  24
              4 │ 25  26  27  28  29  30  31
            """, new Calendar(2027, 1).Style(CalendarStyles.Weeks));
        Shown.Is("""
            January 2027
               Su Mo Tu We Th Fr Sa
            53                 1  2
             1  3  4  5  6  7  8  9
             2 10 11 12 13 14 15 16
             3 17 18 19 20 21 22 23
             4 24 25 26 27 28 29 30
             5 31
            """, new Calendar(2027, 1).WeekNumbers().StartsOn(DayOfWeek.Sunday).Style(CalendarStyles.Compact));
    }

    [Fact]
    public void A_planner_shows_the_texts_in_the_days()
    {
        Shown.Is("""
            ╭──────────────────────────────────────────────────────────────╮
            │                        February 2027                         │
            ├────────┬────────┬────────┬────────┬────────┬────────┬────────┤
            │ Mon    │ Tue    │ Wed    │ Thu    │ Fri    │ Sat    │ Sun    │
            ├────────┼────────┼────────┼────────┼────────┼────────┼────────┤
            │ 1      │ 2•     │ 3      │ 4      │▐5▌     │ 6      │ 7      │
            │        │ Release│        │        │        │        │        │
            │        │ 2.0    │        │        │        │        │        │
            ├────────┼────────┼────────┼────────┼────────┼────────┼────────┤
            │ 8      │ 9      │ 10     │ 11     │ 12     │ 13     │ 14     │
            │        │        │        │ Team holiday ─────────────────────│
            ├────────┼────────┼────────┼────────┼────────┼────────┼────────┤
            │ 15     │ 16     │ 17     │ 18     │ 19     │ 20     │ 21     │
            │ Team…  │        │        │        │        │        │        │
            ├────────┼────────┼────────┼────────┼────────┼────────┼────────┤
            │ 22     │ 23     │ 24     │ 25     │ 26     │ 27     │ 28     │
            │        │        │        │        │        │        │        │
            ╰────────┴────────┴────────┴────────┴────────┴────────┴────────╯
            """, new Calendar(new DateOnly(2027, 2, 5)).Mark(2, Tone.Success, "Release 2.0").Range(11, 15, Tone.Warning, "Team holiday").Style(CalendarStyles.Planner), 64);
        // Too narrow for texts: the lines stay, the texts are in the list again.
        Assert.EndsWith(" •  2  Release", Shown.Text(new Calendar(2027, 2).Mark(2, Tone.Success, "Release").Style(CalendarStyles.Planner), 50));
    }

    [Fact]
    public void Names_come_from_the_user_or_from_a_language()
    {
        string[] months = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];
        string[] days = ["lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo"];
        Assert.StartsWith("marzo 2027\nlu ma mi ju vi sá do\n", Shown.Text(new Calendar(2027, 3).Names(months, days).Style(CalendarStyles.Compact)));
        Assert.Contains("│ lun    │ mar    │ mié    │ jue", Shown.Text(new Calendar(2027, 3).Names(months, days).Style(CalendarStyles.Planner), 64));
        Assert.Contains("│ lunes ", Shown.Text(new Calendar(2027, 3).Names(months, days).Style(CalendarStyles.Planner), 120));
        Assert.Throws<ArgumentException>(() => new Calendar(2027, 3).Names(["one"], days));
        Assert.Throws<ArgumentException>(() => new Calendar(2027, 3).Names(months, ["one"]));

        // The tests run without the data of languages, so the culture is made by hand.
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat = new DateTimeFormatInfo
        {
            FirstDayOfWeek = DayOfWeek.Sunday,
            YearMonthPattern = "yyyy. MMMM",
            ShortestDayNames = ["V", "H", "K", "Sz", "Cs", "P", "Sz"],
            MonthNames = ["január", "február", "március", "április", "május", "június", "július", "augusztus", "szeptember", "október", "november", "december", ""],
        };
        Assert.StartsWith("2027. március\nV  H  K  Sz Cs P  Sz\n    1  2", Shown.Text(new Calendar(2027, 3).Culture(culture).Style(CalendarStyles.Compact)));
        Assert.StartsWith("2027. március\nH  K  Sz Cs P  Sz V\n", Shown.Text(new Calendar(2027, 3).Culture(culture).StartsOn(DayOfWeek.Monday).Style(CalendarStyles.Compact)));
    }

    [Fact]
    public void From_takes_the_months_that_the_items_need()
    {
        var items = new[] { (Day: new DateTime(2027, 3, 9, 14, 0, 0), Name: "B"), (Day: new DateTime(2027, 1, 5), Name: "A") };
        string text = Shown.Text(Calendar.From(items, i => i.Day, i => i.Name, i => i.Name == "A" ? Tone.Success : Tone.Error), 120);
        Assert.Contains("January 2027", text);
        Assert.Contains("March 2027", text);
        Assert.EndsWith(" •  5 Jan  A\n •  9 Mar  B", text);
        Assert.Throws<ArgumentException>(() => Calendar.From(Array.Empty<DateOnly>(), d => d));
    }

    [Fact]
    public void The_first_and_the_last_month_of_all_do_not_fail()
    {
        Assert.Contains("January 1\n", Shown.Text(new Calendar(1, 1).WeekNumbers()));
        string last = Shown.Text(new Calendar(9999, 12).Months(5).WeekNumbers().Range(new DateOnly(9999, 12, 30), DateOnly.MaxValue, Tone.Info, "End"));
        Assert.Contains("December 9999", last);
        Assert.EndsWith("──  30 – 31  End", last);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Calendar(2027, 13));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Calendar(2027, 2).Mark(29));
    }

    [Fact]
    public void Long_and_wide_texts_break_beside_their_days()
    {
        string text = Shown.Text(new Calendar(2027, 1).Mark(5, Tone.Info, "東京 Tokyo and a long way back home"), 30);
        Assert.EndsWith("""
             •  5  東京 Tokyo and a long
                   way back home
            """, text);
    }

    [Fact]
    public void Every_look_is_different()
    {
        // A planner needs 64 columns.
        List<string> looks = [.. CalendarStyles.All.Select(style => Shown.Cells(January().Style(style), 64))];
        Assert.Equal(CalendarStyles.All.Count, looks.Distinct().Count());
        Assert.Matches("^[ -~\n]+$", Shown.Text(January().Style(CalendarStyles.Ascii)));
    }
}
