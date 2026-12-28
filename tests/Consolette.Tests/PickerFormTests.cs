using Xunit;

namespace Consolette.Tests;

/// <summary>The questions with a picture as fields of a form.</summary>
public sealed class PickerFormTests
{
    private static readonly DateOnly Monday = new(2027, 1, 11);

    private static Form Party(IInputReader? reader = null) => new Form("Party", reader)
        .Date("day", "Day", x => x.Today(Monday))
        .Time("at", "Start", x => x.Start(new TimeOnly(19, 30)).Step(15))
        .Slider("guests", "Guests", 2, 40)
        .Toggle("music", "Music", true)
        .Rating("mood", "Mood")
        .Color("color", "Color", x => x.Default("orange"));

    [Fact]
    public void Only_the_field_of_the_cursor_shows_its_picture() => Shown.Is("""
        ╭─ Party ─────────────────────────────────────────────────╮
        │ ▸ Day      Mon, 11 Jan 2027                             │
        │                  ‹ January 2027 ›                       │
        │             Mo  Tu  We  Th  Fr  Sa  Su                  │
        │                              1   2   3                  │
        │              4   5   6   7   8   9  10                  │
        │            ▐11▌ 12  13  14  15  16  17                  │
        │             18  19  20  21  22  23  24                  │
        │             25  26  27  28  29  30  31                  │
        │                                                         │
        │   Start    19:30                                        │
        │                                                         │
        │   Guests   ●───────────────────────────────────────   2 │
        │                                                         │
        │   Music    ━━●  on                                      │
        │                                                         │
        │   Mood     ☆ ☆ ☆ ☆ ☆                                    │
        │                                                         │
        │   Color    ██ orange  #ff9e3d ▼                         │
        │                                                         │
        │          [ Submit ]                                     │
        ╰─────────────────────────────────────────────────────────╯
          Tab next   Enter next field   ↑↓ week   Esc cancel
        """, Party());

    [Fact]
    public void Every_answer_has_its_type()
    {
        TestInputReader keys = PromptTests.Keys("+1\r2015\r25\rn\r4\rteal\r\r");
        string log = PromptTests.Recorded(() =>
        {
            FormAnswers party = Party(keys).Ask();
            Assert.Equal(new DateOnly(2027, 1, 12), party.Get<DateOnly>("day"));
            Assert.Equal(new TimeOnly(20, 15), party.Get<TimeOnly>("at"));
            Assert.Equal(25, party.Get<int>("guests"));
            Assert.False(party.Yes("music"));
            Assert.Equal(4, party.Number("mood"));
            Assert.Equal(UiColor.Parse("teal"), party.Get<UiColor>("color"));
        });
        Assert.StartsWith("✓ Party  Tue, 12 Jan 2027, 20:15, 25, off, ", log);
    }

    [Fact]
    public void Enter_goes_through_the_parts_of_a_field_before_it_leaves()
    {
        Form form = new Form("Trip").Dates("days", "Days", x => x.Today(Monday)).Question("start", new DateTimePicker("Start").Today(Monday).Start(new DateTime(2027, 1, 15, 9, 0, 0)))
            .Slider("price", "Price", 0.5m, 2m, x => x.Step(0.5m));
        form.Press(ConsoleKey.Enter);
        Assert.Equal(0, form.FocusedFieldIndex);
        form.Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter);
        Assert.Equal(1, form.FocusedFieldIndex);
        form.Press(ConsoleKey.Enter).Press(ConsoleKey.UpArrow);
        Assert.Equal(1, form.FocusedFieldIndex);
        form.Press(ConsoleKey.Enter).Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter).Press(ConsoleKey.Enter);
        FormAnswers trip = form.Answer!;
        Assert.Equal(new DateSpan(Monday, new DateOnly(2027, 1, 18)), trip.Get<DateSpan>("days"));
        Assert.Equal(new DateTime(2027, 1, 15, 10, 0, 0), trip.Get<DateTime>("start"));
        Assert.Equal(1m, trip.Get<decimal>("price"));
    }

    [Fact]
    public void Tab_never_stays_in_a_field()
    {
        Form form = new Form("All").Question("a", new RangeSlider("A").Range(0, 10)).Question("b", new DateTimePicker("B").Today(Monday)).Question("c", new Toggles("C").Add("x"))
            .Color("d", "D").Text("e", "E");
        // The day and its time are two stops, everything else is one.
        foreach (int field in new[] { 0, 1, 1, 2, 3, 4 })
        {
            Assert.Equal(field, form.FocusedFieldIndex);
            form.Press(ConsoleKey.Tab);
        }

        form.Press(ConsoleKey.Tab, ConsoleModifiers.Shift).Press(ConsoleKey.Tab, ConsoleModifiers.Shift);
        Assert.Equal(3, form.FocusedFieldIndex);
    }

    [Fact]
    public void A_field_that_is_wrong_keeps_the_cursor()
    {
        Form form = new Form("Trip").Date("day", "Day", x => x.Today(Monday).Disable(DayOfWeek.Monday).Start(Monday)).Rating("stars", "Stars").Press(ConsoleKey.Enter);
        Assert.Equal(0, form.FocusedFieldIndex);
        Assert.Contains("✗", form.ToText());
        form.Press(ConsoleKey.RightArrow).Press(ConsoleKey.Enter).Press(ConsoleKey.Enter);
        Assert.Equal(1, form.FocusedFieldIndex);
        Assert.Contains("✗ Please choose 1 to 5", form.ToText());
    }

    [Fact]
    public void A_picture_that_is_too_wide_for_its_column_uses_the_whole_form() => Shown.Is("""
        ╭─ Party ────────────────────────╮
        │ ▸ Delivery   Mon, 11 Jan 2027  │
        │         ‹ January 2027 ›       │
        │    Mo  Tu  We  Th  Fr  Sa  Su  │
        │                     1   2   3  │
        │     4   5   6   7   8   9  10  │
        │   ▐11▌ 12  13  14  15  16  17  │
        │    18  19  20  21  22  23  24  │
        │    25  26  27  28  29  30  31  │
        │                                │
        │   Start      19:30             │
        │                                │
        │            [ Submit ]          │
        ╰────────────────────────────────╯
          Tab next   Enter next field
        """, new Form("Party").Date("day", "Delivery", x => x.Today(Monday)).Time("at", "Start", x => x.Start(new TimeOnly(19, 30))), 36);

    [Fact]
    public void A_low_window_shows_the_field_with_its_cursor()
    {
        for (int field = 0; field < 6; field++)
        {
            for (int height = 1; height <= 24; height++)
            {
                Form form = Party();
                for (int i = 0; i < field; i++) form.Press(ConsoleKey.Tab);
                string shown = DatePickerTests.Low(form, 60, height);
                Assert.True(shown.Split('\n').Length <= height);
                if (height >= 3) Assert.Contains("▸ " + new[] { "Day", "Start", "Guests", "Music", "Mood", "Color" }[field], shown);
                if (field == 0 && height >= 5) Assert.Contains("▐11▌", shown);
            }
        }
    }
}
