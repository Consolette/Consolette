using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>What a <see cref="TimeCounter"/> counts and how it looks. <see cref="TimeWorkTests"/> has the calls that run work.</summary>
public sealed class TimeCounterTests
{
    /// <summary>Its clock moves only when a test says so.</summary>
    private readonly MemoryScreen _hand = new();

    private TimeCounter Up(string? label = "Build", double seconds = 0) => new TimeCounter(label, _hand.Clock).At(TimeSpan.FromSeconds(seconds));

    private TimeCounter Down(double total, double passed = 0, string? label = "Break") => Up(label, passed).Down(TimeSpan.FromSeconds(total));

    // ------------------------------------------------------------------ what it counts

    [Fact]
    public void It_counts_from_the_moment_in_which_it_is_made()
    {
        var time = new TimeCounter("Build", _hand.Clock);
        _hand.Wait(3.2);
        Shown.Is("▸ Build  3.2 s", time);
        Assert.Equal(TimeSpan.FromSeconds(3.2), time.Elapsed);
        Assert.Null(time.Left);
        Assert.Equal(WorkState.Running, time.State);
        time.Stop();
        _hand.Wait(5);
        Shown.Is("✓ Build  3.2 s", time);
        Assert.Equal(WorkState.Done, time.State);
    }

    [Fact]
    public void A_pause_does_not_count()
    {
        TimeCounter time = Up();
        _hand.Wait(2);
        time.Pause();
        _hand.Wait(60);
        time.Pause();
        Shown.Is("‖ Build  2.0 s", time);
        Assert.Equal(WorkState.Paused, time.State);
        time.Start();
        _hand.Wait(1);
        time.Start();
        _hand.Wait(1);
        Assert.Equal(TimeSpan.FromSeconds(4), time.Elapsed);
        time.Stop();
        time.Start();
        _hand.Wait(1);
        Assert.Equal(TimeSpan.FromSeconds(5), time.Elapsed);
    }

    [Fact]
    public void Restart_begins_again_without_the_laps()
    {
        TimeCounter time = Up().Lap("One");
        _hand.Wait(4);
        time.Stop().Restart();
        Assert.Empty(time.Laps);
        _hand.Wait(1);
        Shown.Is("▸ Build  1.0 s", time);
    }

    [Fact]
    public void A_countdown_ends_at_zero()
    {
        TimeCounter time = Down(300);
        Shown.Is("▸ Break  5:00 left", time);
        _hand.Wait(0.5);
        Shown.Is("▸ Break  5:00 left", time); // rounded up, so it never says a second too little
        _hand.Wait(298.6);
        Shown.Is("▸ Break  0:01 left", time);
        Assert.False(time.IsOver);
        _hand.Wait(100);
        Shown.Is("✓ Break  time is up", time);
        Assert.True(time.IsOver);
        Assert.Equal(TimeSpan.Zero, time.Left);
        Assert.Equal(TimeSpan.FromMinutes(5), time.Elapsed);
        Assert.Equal(WorkState.Done, time.State);
    }

    [Fact]
    public void Laps_have_the_time_since_the_one_before()
    {
        TimeCounter time = Up();
        _hand.Wait(1.25);
        time.Lap("Restore\nthe packages 語");
        _hand.Wait(12);
        time.Lap($"<b>Compile</>");
        _hand.Wait(70);
        time.Lap().Stop();
        Shown.Is("""
            ✓ Build  1:23 min
              Restore the packages 語     1.3 s
              Compile                      12 s
              3.                       1:10 min
            """, time);
        Assert.Equal([TimeSpan.FromSeconds(1.25), TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(70)], time.Laps.Select(lap => lap.Time));
        Assert.Equal("Compile", time.Laps[1].Name);
        // A time from somewhere else may lie before the last lap.
        time.At(TimeSpan.Zero).Lap();
        Assert.Equal(TimeSpan.Zero, time.Laps[3].Time);
    }

    [Fact]
    public void Extreme_times_do_not_break_it()
    {
        Shown.Is("✓ Build  0 ms", Up().Stop());
        Shown.Is("✓ Build  34 ms", Up(seconds: 0.034).Stop());
        Shown.Is("▸ Build  2:05:10 h", Up(seconds: 7510));
        Shown.Is("▸ Build  4 days 4 h", Up(seconds: 100 * 3600 + 5));
        Shown.Is("▸ Build  1000000 days 0 h", Up().At(TimeSpan.MaxValue));
        Shown.Is("▸ Build  0.0 s", Up().At(TimeSpan.MinValue));
        Shown.Is("✓ Build  time is up", Up().Down(TimeSpan.Zero));
        Shown.Is("✓ Build  time is up", Up().Down(TimeSpan.MinValue));
        Shown.Is("▸ Build  1000000 days 0 h left", Up().Down(TimeSpan.MaxValue));
        foreach (TimeCounterStyle style in TimeCounterStyles.All)
        {
            foreach (TimeSpan time in (TimeSpan[])[TimeSpan.MinValue, TimeSpan.Zero, TimeSpan.FromHours(99.9999), TimeSpan.FromDays(40), TimeSpan.MaxValue])
            {
                Assert.NotEmpty(Shown.Text(Up().At(time).Style(style)));
                Assert.NotEmpty(Shown.Text(Up().Down(time).Style(style)));
            }
        }
    }

    [Fact]
    public void Missing_things_are_said_at_once()
    {
        Assert.Throws<ArgumentNullException>(() => Up().Style(null!));
        Assert.Throws<ArgumentNullException>(() => Up().OnEnd(null!));
        Assert.Throws<ArgumentNullException>(() => new StatCard("Up", (TimeCounter)null!));
        Shown.Is("3.0 s", new TimeCounter(null, _hand.Clock).At(TimeSpan.FromSeconds(3)));
        Shown.Is("3.0 s", Up(seconds: 3).Label(null!));
    }

    // ------------------------------------------------------------------ the end of a countdown

    [Fact]
    public void The_end_is_told_once_and_without_a_picture()
    {
        int ends = 0;
        TimeCounter time = Down(10).OnEnd(() => ends++);
        _hand.Wait(9.9);
        Assert.Equal(0, ends);
        _hand.Wait(0.2);
        Assert.Equal(1, ends);
        _hand.Wait(60);
        Assert.Equal(1, ends);
        time.Restart();
        _hand.Wait(11);
        Assert.Equal(2, ends);
    }

    [Fact]
    public void A_pause_and_another_time_move_the_end()
    {
        int ends = 0;
        TimeCounter time = Down(10).OnEnd(() => ends++);
        _hand.Wait(5);
        time.Pause();
        _hand.Wait(60);
        Assert.Equal(0, ends);
        time.Start();
        _hand.Wait(4);
        time.Down(TimeSpan.FromSeconds(20));
        _hand.Wait(10);
        Assert.Equal(0, ends);
        _hand.Wait(2);
        Assert.Equal(1, ends);
        time.Restart().Stop();
        _hand.Wait(60);
        Assert.Equal(1, ends);
        // Counting up has no end.
        Up().OnEnd(() => ends++);
        _hand.Wait(60);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void The_call_at_the_end_may_use_the_counter()
    {
        TimeCounter time = Down(2);
        int ends = 0;
        time.OnEnd(() =>
        {
            ends++;
            Assert.True(time.IsOver);
            if (ends < 3) time.Restart();
        });
        _hand.Wait(20);
        Assert.Equal(3, ends);
    }

    [Fact]
    public void A_very_long_countdown_has_a_clock_too()
    {
        int ends = 0;
        TimeCounter time = Up().Down(TimeSpan.FromDays(100)).OnEnd(() => ends++); // a clock of .NET ends after 49 days
        Assert.Equal(TimeSpan.FromDays(100), time.Left);
        time.At(TimeSpan.FromDays(100) - TimeSpan.FromSeconds(1));
        _hand.Wait(2);
        Assert.Equal(1, ends);
    }

    // ------------------------------------------------------------------ how it looks

    [Fact]
    public void The_looks_are_different()
    {
        Shown.Presets<TimeCounterStyle>(typeof(TimeCounterStyles), style => Up(seconds: 83).Style(style));
        Shown.Presets<TimeCounterStyle>(typeof(TimeCounterStyles), style => Down(300, 100).Style(style));
        Shown.Presets<TimeCounterStyle>(typeof(TimeCounterStyles), style => Up(seconds: 83).Pause().Lap("One").Style(style));
    }

    [Fact]
    public void A_bar_empties_in_a_countdown_and_fills_once_in_a_minute()
    {
        Shown.Is("Break  ━━━━━━━━━━━━━━━━━━━━──────────  3:20", Down(300, 100).Style(TimeCounterStyles.Bar));
        Shown.Is("Break  ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━  5:00", Down(300).Style(TimeCounterStyles.Bar));
        Shown.Is("Break  ━─────────────────────────────  0:01", Down(300, 299.5).Style(TimeCounterStyles.Bar));
        Shown.Is("✓ Break  ──────────────────────────────  0:00", Down(300, 300).Style(TimeCounterStyles.Bar));
        Shown.Is("Build  ──────────────────────────────  0:00", Up().Style(TimeCounterStyles.Bar));
        Shown.Is("Build  ━━━━━━━━━━━━──────────────────  1:23", Up(seconds: 83).Style(TimeCounterStyles.Bar));
        Shown.Is("Break  [####################----------]  3:20", Down(300, 100).Style(TimeCounterStyles.Ascii));
        Shown.Is("Restore th…  ━━━━━━━━━─  1:58:20", Down(7200, 100, "Restore the packages").Style(TimeCounterStyles.Bar), 32);
    }

    [Fact]
    public void Digits_have_their_own_places()
    {
        Shown.Is("""
            Break
            ▄█▀▀█▄     ▄█▀▀█▄  ▄█▀▀█▄
            ▀▀  ██  ██ ▀▀  ██  ██ ▄██
              ▀▀█▄       ▄█▀   ██▄▀██
            ▄▄  ██  ██ ▄█▀     ██▀ ██
            ▀█▄▄█▀     ██▄▄▄▄  ▀█▄▄█▀
            """, Down(300, 100).Style(TimeCounterStyles.Digits));
        // Less room: smaller digits, and then a text.
        Shown.Is("""
            Break
            ▄▄▄    ▄▄▄   ▄▄
             ▄▄▀ ▀  ▄▄▀ █ ▀█
            ▄▄▄▀ ▀ █▄▄▄ ▀█▄▀
            """, Down(300, 100).Style(TimeCounterStyles.Digits), 20);
        Shown.Is("▸ Break\n  3:20 left", Down(300, 100).Style(TimeCounterStyles.Digits), 14);
        Shown.Is("""
            Break
            ⠾⠉⣷  ⣤ ⠾⠉⣷  ⣾⢉⣷
            ⣀⠉⣷  ⣤ ⣠⠞⠁  ⣿⠎⣿
            ⠙⠒⠋    ⠛⠒⠒  ⠙⠒⠋
            """, Down(300, 100).Style(TimeCounterStyles.Dots));
        // Every kind of letters has a place for the colon, and "0:59.3" has a point.
        foreach (BannerStyle letters in BannerStyles.All)
            Assert.True(Shown.Text(Down(300, 100).Style(TimeCounterStyles.Digits with { Letters = letters }).Tenths(), 100).Split('\n').Length > 3, letters.Shape.ToString());
        // All of them are as wide as the widest one.
        int[] widths = [.. Enumerable.Range(0, 10).Select(i => Up(null, 60 * i).Style(TimeCounterStyles.Digits).Measure(60).Width)];
        Assert.Single(widths.Distinct());
    }

    [Fact]
    public void Boxes_have_the_parts_that_the_whole_time_needs()
    {
        Shown.Is("""
            Break
            ╭────╮ ╭────╮
            │ 03 │:│ 20 │
            ╰────╯ ╰────╯
             min    sec
            """, Down(300, 100).Style(TimeCounterStyles.Boxes));
        Shown.Is("""
            ╭────╮ ╭────╮ ╭────╮ ╭────╮
            │ 02 │:│ 00 │:│ 00 │:│ 05 │
            ╰────╯ ╰────╯ ╰────╯ ╰────╯
             days  hours   min    sec
            """, Down(3 * 86400, 86395, label: null).Style(TimeCounterStyles.Boxes));
    }

    [Fact]
    public void A_ring_has_the_time_in_its_middle()
    {
        Shown.Is("""
              ⢀⣤⣶⡿⠿⠒⠶⢤⣀
             ⣴⡿⠋⠁     ⠈⠳⡄
            ⣼⡿⠁         ⢹⡄
            ⣿⡇   3:20    ⡇
            ⢻⣷⡀        ⢀⣸⠃
             ⠻⣷⣄⡀    ⢀⣠⣾⠗
              ⠈⠛⠿⣷⣶⣶⣾⠿⠛⠁
                Break
            """, Down(300, 100).Style(TimeCounterStyles.Ring));
        // Too long for the middle: below the ring.
        string[] rows = Shown.Text(Up(seconds: 100 * 3600 + 5).Style(TimeCounterStyles.Ring)).Split('\n');
        Assert.Equal(("  4 days 4 h", "    Build"), (rows[7], rows[8]));
        Shown.Is("▸ Break\n  3:20 left", Down(300, 100).Style(TimeCounterStyles.Ring), 13);
    }

    [Fact]
    public void A_card_and_a_pill_show_name_and_time()
    {
        Shown.Is("""
            ╭─ ‖ Backup ───────╮
            │ 3:12:36          │
            │ ━━━━━━━━━━────── │
            ╰──────────────────╯
            """, Up("Backup", 11556).Pause().Style(TimeCounterStyles.Card));
        Shown.Is(" Build  1:23", Up(seconds: 83).Style(TimeCounterStyles.Pill));
        Shown.Is(" 1:23", Up(null, 83).Style(TimeCounterStyles.Pill));
    }

    [Fact]
    public void Tenths_can_be_seen_all_the_time()
    {
        Shown.Is("▸ Build  1:23.4 min", Up(seconds: 83.45).Tenths());
        Shown.Is("▸ Build  42.7 s", Up(seconds: 42.78).Tenths());
        Shown.Is("▸ Break  3:19.9 left", Down(300, 100.12).Tenths());
        CultureInfo before = UI.Culture;
        try
        {
            UI.Culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            UI.Culture.NumberFormat.NumberDecimalSeparator = ",";
            Shown.Is("▸ Build  1:23,4 min", Up(seconds: 83.45).Tenths());
        }
        finally
        {
            UI.Culture = before;
        }
    }

    [Fact]
    public void The_color_says_that_the_end_is_near()
    {
        string Color(TimeCounter time) => time.ToAnsi(40);
        Assert.NotEqual(Color(Down(300, 238).Label("x")), Color(Down(300, 241).Label("x")));
        UiTheme theme = ThemeManager.Current;
        Assert.Contains(Tone.Warning.Color(theme), Colors(Down(300, 241)));
        Assert.DoesNotContain(Tone.Warning.Color(theme), Colors(Down(300, 238)));
        Assert.Contains(Tone.Error.Color(theme), Colors(Down(300, 241).Tone(Tone.Error)));
        Assert.Contains(Tone.Success.Color(theme), Colors(Down(300, 300).Tone(Tone.Error)));

        static List<UiColor?> Colors(TimeCounter time) => [.. time.RowsFor(40).SelectMany(row => row).Select(part => part.Style.Foreground)];
    }

    [Fact]
    public void Every_width_works()
    {
        foreach (TimeCounterStyle style in TimeCounterStyles.All)
        {
            foreach (TimeCounter time in (TimeCounter[])[Up(), Down(7200, 100, "Restore 語言 packages"), Up(null, 400_000), Up("One", 75).Lap("語言").Lap(), Down(5, 5, "Averyveryverylongwordwithoutaspace").Tenths()])
            {
                time.Style(style);
                for (int width = 1; width <= 200; width += width < 60 ? 1 : 35)
                {
                    var rows = time.RowsFor(width);
                    Assert.NotEmpty(rows);
                    Assert.All(rows, row => Assert.True(row.Columns() <= width, $"{style.Shape} at {width}: {row.Columns()}"));
                }
            }
        }
    }

    [Fact]
    public void A_part_of_a_time_is_never_shown_as_the_time()
    {
        Shown.Is("▸ Break\n  1:58:20", Down(7200, 100), 10);
        Shown.Is("1:23", Up(null, 83), 5);
        Shown.Is("1:…", Down(7200, 100), 3);
    }

    [Fact]
    public void Ascii_has_only_ascii()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        foreach (TimeCounterStyle style in TimeCounterStyles.All)
            foreach (TimeCounter time in (TimeCounter[])[Up(seconds: 83), Down(300, 100).Pause(), Down(5, 5).Lap()])
                Assert.DoesNotContain(Shown.Text(time.Style(style)), c => c > 126);
        Shown.Is("= Break  [####################----------]  3:20", Down(300, 100).Pause().Style(TimeCounterStyles.Ring));
    }

    [Fact]
    public void A_light_theme_has_its_own_colors()
    {
        string dark = Shown.Cells(Up(seconds: 83).Style(TimeCounterStyles.Pill));
        using var scope = ThemeManager.Use(UiThemes.Paper);
        foreach (TimeCounterStyle style in TimeCounterStyles.All)
        {
            Shown.Presets<TimeCounterStyle>(typeof(TimeCounterStyles), look => Up(seconds: 83).Style(look));
            Assert.NotEmpty(Shown.Text(Up(seconds: 83).Style(style)));
        }

        Assert.NotEqual(dark, Shown.Cells(Up(seconds: 83).Style(TimeCounterStyles.Pill)));
    }

    [Fact]
    public void Plain_text_says_it_in_words()
    {
        bool before = UI.Plain;
        try
        {
            UI.Plain = true;
            foreach (TimeCounterStyle style in TimeCounterStyles.All)
            {
                Shown.Is("Build: 3 s", Up(seconds: 3.7).Style(style));
                Shown.Is("Build: 1:23 min, paused", Up(seconds: 83).Pause().Style(style));
                Shown.Is("Break: 3:20 left", Down(300, 100).Style(style));
                Shown.Is("Break: time is up", Down(300, 300).Style(style));
                Shown.Is("Build: 3.7 s\nRestore: 3.7 s", Up(seconds: 3.7).Lap("Restore").Stop().Style(style));
                Shown.Is("3 s", Up(null, 3).Style(style));
            }

            Shown.Is("Break: 3:20", new StatCard("Break", Down(300, 100)));
        }
        finally
        {
            UI.Plain = before;
        }
    }

    // ------------------------------------------------------------------ inside other components

    [Fact]
    public void It_works_inside_other_components()
    {
        Shown.Is("""
            ╭─ Work ─────────╮
            │ ▸ Build  3.0 s │
            ╰────────────────╯
            """, new Pane(Up(seconds: 3)).Title("Work"), 40);
        Shown.Is("""
            ╭─ Up ─────────────╮
            │ 1:23             │
            │ since the start  │
            ╰──────────────────╯
            """, new StatCard("Up", Up(seconds: 83)).Note("since the start"), 40);
        Shown.Is("""
            ╭─ Up ─────────────╮
            │ 1:23 min         │
            ╰──────────────────╯
            """, new StatCard("Up", Up(seconds: 83).Stop()), 40);
        string table = Shown.Text(new Table("Task", "Time").Row("Build", Up(null, 3)).Row("Break", Down(300, 100, null)), 40);
        Assert.Contains("3.0 s", table);
        Assert.Contains("3:20 left", table);
    }

    [Fact]
    public void A_card_reads_the_time_at_every_picture()
    {
        TimeCounter time = Up();
        var card = new StatCard("Up", time).Change(2);
        Assert.Contains("0:00", Shown.Text(card));
        _hand.Wait(65);
        Assert.Contains("1:05", Shown.Text(card));
    }
}
