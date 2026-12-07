using Xunit;

namespace Consolette.Tests;

public sealed class TimelineTests
{
    private static Timeline Deploy() => new Timeline()
        .Add("9:12", "Build started")
        .Add("10:14", "Tests passed", "334 tests", Tone.Success)
        .Add("10:20", "Deploy failed", "No answer from db-2", Tone.Error);

    [Fact]
    public void Entries_stand_on_a_line()
    {
        Shown.Is("""
             9:12  ● Build started
                   │
            10:14  ● Tests passed
                   │ 334 tests
                   │
            10:20  ● Deploy failed
                     No answer from db-2
            """, Deploy());
        Shown.Is("(no data)", new Timeline());
        Shown.Is("● One entry", new Timeline().Add("One entry"));
        Shown.Is("09:00  ● A", new Timeline().Add(new TimeOnly(9, 0), "A"));
    }

    [Fact]
    public void Looks_with_another_shape()
    {
        Shown.Is("""
             9:12 ▎ Build started
            10:14 ▎ Tests passed  334 tests
            10:20 ▎ Deploy failed
                  ▎ No answer from db-2
            """, Deploy().Style(TimelineStyles.Compact), 36);
        Shown.Is("""
             9:12  ╔═ Build started
                   ║
            10:14  ╠═ Tests passed
                   ║  334 tests
                   ║
            10:20  ╚═ Deploy failed
                      No answer from db-2
            """, Deploy().Style(TimelineStyles.Double));
        Shown.Is("""
                  Build started  9:12   ●
                                        │
                                        ●  10:14  Tests passed
                                        │         334 tests
                                        │
                  Deploy failed  10:20  ●
            No answer from db-2
            """, Deploy().Style(TimelineStyles.Sides));
        Shown.Is("""
              ╭─ 9:12 ────────╮
            ●─┤ Build started │
            │ ╰───────────────╯
            │ ╭─ 10:14 ──────╮
            ●─┤ Tests passed │
            │ │ 334 tests    │
            │ ╰──────────────╯
            │ ╭─ 10:20 ─────────────╮
            ●─┤ Deploy failed       │
              │ No answer from db-2 │
              ╰─────────────────────╯
            """, Deploy().Style(TimelineStyles.Cards));
        Shown.Is("""
             9:12  Build started
            10:14  Tests passed
                   334 tests
            10:20  Deploy failed
                   No answer from db-2
            """, Deploy().Style(TimelineStyles.Quiet));
    }

    [Fact]
    public void From_left_to_right_when_it_fits()
    {
        Shown.Is("""
            9:12             10:14            10:20
            ●────────────────●────────────────●
            Build started    Tests passed     Deploy failed
                             334 tests        No answer from
                                              db-2
            """, Deploy().Horizontal(), 52);
        Assert.Equal(Shown.Text(Deploy(), 30), Shown.Text(Deploy().Horizontal(), 30));
        Assert.Contains("╔════════════════╦════════════════╗", Shown.Text(Deploy().Horizontal().Style(TimelineStyles.Double), 52));
    }

    [Fact]
    public void A_narrow_window_moves_the_time_above_the_title()
    {
        Shown.Is("""
            ● 9:12
            │ Build started
            │
            ● 10:14
            │ Tests passed
            │ 334 tests
            │
            ● 10:20
              Deploy failed
              No answer from
              db-2
            """, Deploy(), 17);
        Shown.Is("9:12\nBuil\nd", new Timeline().Add("9:12", "Build"), 4);
    }

    [Fact]
    public void From_a_list_shows_the_shortest_times_that_are_clear()
    {
        var day = new DateTime(2027, 1, 5);
        Shown.Is("09:00 ▎ A\n10:30 ▎ B", Timeline.From([day.AddHours(9), day.AddHours(10.5)], t => t, t => t.Hour == 9 ? "A" : "B").Style(TimelineStyles.Compact));
        Shown.Is("2027-01-05 ▎ A\n2027-01-06 ▎ A", Timeline.From([day, day.AddDays(1)], t => t, _ => "A").Style(TimelineStyles.Compact));
        Shown.Is("""
            2027-01-05 09:00 ▎ A
            2027-01-06 10:00 ▎ A
            """, Timeline.From([day.AddHours(9), day.AddHours(34)], t => t, _ => "A").Style(TimelineStyles.Compact));
        Shown.Is("(no data)", Timeline.From(Array.Empty<string>(), t => t, t => t));
    }

    [Fact]
    public void Details_can_be_any_component_and_wide_characters_fit()
    {
        // The helper of the tests shows only the first part of a joined emoji.
        Shown.Is("""
            朝  ● 👩 starts
                │ Name ··· 東京
                │ Load ··· 41
                │
            夜  ● Done
            """, new Timeline().Add("朝", "👩‍💻 starts", new KeyValueList().Add("Name", "東京").Add("Load", 41)).Add("夜", UI.Line("Do").Success("ne")));
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<TimelineStyle>(typeof(TimelineStyles), style => Deploy().Style(style));
}
