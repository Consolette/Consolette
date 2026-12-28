using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Rule, Callout, Badge, KeyValueList, StatCard and Sparkline: the whole text a reader sees.</summary>
public sealed class SmallComponentTests
{
    private const string Long = "The certificate of shop.example.com ends in 5 days.";

    [Fact]
    public void Rule_is_as_wide_as_the_window()
    {
        Shown.Is("── Build ───────────", new Rule("Build"), 20);
        Shown.Is("────────────────────", new Rule(), 20);
        Shown.Is("────── Build ───────", new Rule("Build").Style(RuleStyles.Centered), 20);
        Shown.Is("─────────── Build ──", new Rule("Build").Style(RuleStyles.Right), 20);
        Shown.Is("══ Build ══", new Rule("Build").Style(RuleStyles.Double).Width(11), 20);
        Shown.Is("--[ Build ]---------", new Rule("Build").Style(RuleStyles.Ascii), 20);
        Shown.Is("── A title that… ──", new Rule("A title that is long"), 19);
        Shown.Is("───", new Rule("Build"), 3);
    }

    [Fact]
    public void Callout_keeps_its_bar_beside_every_line()
    {
        Shown.Is("""
            ┃ ! Warning
            ┃ The certificate of
            ┃ shop.example.com ends in
            ┃ 5 days.
            """, Callout.Warning(Long), 26);
        Shown.Is("┃ ✓ Done", Callout.Success());
        Shown.Is("""
            i The certificate of
              shop.example.com ends in
              5 days.
            """, Callout.Info(Long).Style(CalloutStyles.Quiet), 26);
        Shown.Is("""
            +- ! Disk ------+
            | Almost full.  |
            | Delete logs.  |
            +---------------+
            """, Callout.Warning("Almost full.").Add("Delete logs. ").Title("Disk").Style(CalloutStyles.Ascii));
        Shown.Is("""
            ── ✗ Error ──
            No answer
            ─────────────
            """, Callout.Error("No answer").Style(CalloutStyles.Lines));
    }

    [Fact]
    public void Badges_wrap_between_badges()
    {
        Badge badges = new Badge("build", "passing", Tone.Success).Add("bugs", "2", Tone.Error).Style(BadgeStyles.Bracket);
        Shown.Is("[build: passing] [bugs: 2]", badges);
        Shown.Is("[build: passing]\n[bugs: 2]", badges, 20);
        Shown.Is("[build: p…\n[bugs: 2]", badges, 10);
        Shown.Is("", new Badge());
        Shown.Is("<a> <b>", Badge.From(["a", "b"], t => t).Style(BadgeStyles.Ascii));
    }

    [Fact]
    public void KeyValueList_shows_objects_and_dictionaries()
    {
        var server = new { Name = "api-1", Cpu = 41.5, Online = true, Since = new DateTime(2026, 12, 1), Note = (string?)null };
        Shown.Is("""
            Name ····· api-1
            Cpu ······ 41.5
            Online ··· yes
            Since ···· 2026-12-01
            Note ····· -
            """, KeyValueList.From(server));
        Shown.Is("a: 1\nb: 2", KeyValueList.From(new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }).Style(KeyValueListStyles.Colon));
        Shown.Is("(no data)", new KeyValueList());
    }

    [Fact]
    public void KeyValueList_breaks_long_values_and_moves_them_below_in_a_narrow_window()
    {
        KeyValueList list = new KeyValueList().Add("Name", "shop").Add("Certificate", Long).Style(KeyValueListStyles.Right);
        Shown.Is("""
                   Name │ shop
            Certificate │ The certificate of
                        │ shop.example.com ends in 5
                        │ days.
            """, list, 40);
        Shown.Is("""
            Name
              shop
            Certificate
              The certificate of
              shop.example.com
              ends in 5 days.
            """, list, 20);
        Shown.Is("""
            ╭─ A ───╮
            │ b   1 │
            ╰───────╯
            """, new KeyValueList().Add("b", 1).Title("A").Style(KeyValueListStyles.Boxed));
        Shown.Is("a    1\n──────\nbb   2", new KeyValueList().Add("a", 1).Add("bb", 2).Style(KeyValueListStyles.Lines));
    }

    [Fact]
    public void StatCard_shows_value_change_and_trend()
    {
        Shown.Is("""
            ╭─ Orders ─────────╮
            │ 1,420  ▲ 6.8%    │
            │ ▁▅█              │
            │ this week        │
            ╰──────────────────╯
            """, new StatCard("Orders", 1420).Change(6.8).Trend(1, 2, 3).Note("this week"));
        Shown.Is("Errors\n3  ▼ 40%", new StatCard("Errors", 3).Change(-40).Style(StatCardStyles.Plain));
        Shown.Is("Same\n3  0%", new StatCard("Same", 3).Change(0).Style(StatCardStyles.Plain));
        Shown.Is("""
            ╭─ Revenue… ──╮
            │ € 18,204    │
            │ ▲ 2%        │
            ╰─────────────╯
            """, new StatCard("Revenue this year", "€ 18,204").Change(2), 15);
    }

    [Fact]
    public void StatCard_never_cuts_a_number()
    {
        Shown.Is("""
            ╭─ Sales ─────────╮  ╭─ Users ─────────╮
            │ 1,000,000       │  │ 1,234           │
            │ ▼ 12.5%         │  ╰─────────────────╯
            ╰─────────────────╯
            """, new Columns(new StatCard("Sales", 1_000_000).Change(-12.5), new StatCard("Users", 1234)), 40);
        // Cards whose numbers do not fit side by side stand below each other.
        Shown.Is("""
            ╭─ Sales ──────────╮
            │ 1,234,567,890.12 │
            ╰──────────────────╯

            ╭─ Users ──────────╮
            │ 1,234,567,890.12 │
            ╰──────────────────╯
            """, new Columns(new StatCard("Sales", 1_234_567_890.12m), new StatCard("Users", 1_234_567_890.12m)), 40);
        Shown.Is("A\n5\n▲ 7%", new StatCard("A", 5).Change(7).Style(StatCardStyles.Plain), 5);
        Shown.Is("A\n5", new StatCard("A", 5).Change(-1234.5).Style(StatCardStyles.Plain), 5);
        Shown.Is("A\n1.2M", new StatCard("A", 1_234_567).Style(StatCardStyles.Plain), 5);
    }

    [Fact]
    public void Cards_of_different_widths_keep_their_numbers_side_by_side()
    {
        var cards = new Columns(new StatCard("Sales", 1_234_567_890.12m).Note("a long note below the card that wants much room"), new StatCard("Users", 12).Note("another long note that wants much room too"));
        for (int width = 40; width < 100; width++) Assert.Contains("1,234,567,890.12 ", Shown.Text(cards, width));
        Assert.Equal(2, Shown.Text(cards, 42).Split('\n')[0].Count(c => c == '╭'));
    }

    [Fact]
    public void StatCard_writes_a_unit_behind_the_value()
    {
        Shown.Is("CPU\n41%  ▲ 2%", new StatCard("CPU", 41.0).Unit("%").Change(2).Style(StatCardStyles.Plain));
        Shown.Is("Disk\n12.5 GB", new StatCard("Disk", 12.5m).Unit(" GB").Style(StatCardStyles.Plain));
    }

    [Fact]
    public void StatCard_colors_say_what_is_good()
    {
        UiTheme theme = UiThemes.Aurora;
        using var scope = ThemeManager.Use(theme);
        static bool Has(StatCard card, UiStyle style)
        {
            var buffer = ScreenBuffer.Create(40, 5);
            card.RenderComponent(buffer, 0, 0, 40, 5);
            return Enumerable.Range(0, 40).Any(x => buffer.ReadCell(x, 1) is var cell && cell.Rune.Value == '%' && cell.Style == style);
        }

        Assert.True(Has(new StatCard("Orders", 1).Change(5), theme.SuccessStyle));
        Assert.True(Has(new StatCard("Orders", 1).Change(-5), theme.ErrorStyle));
        Assert.True(Has(new StatCard("Errors", 1).Change(-5, downIsGood: true), theme.SuccessStyle));
    }

    [Fact]
    public void Sparkline_scales_to_its_values()
    {
        Shown.Is("▁▅█", new Sparkline(1, 2, 3));
        Shown.Is("▄▄▄", new Sparkline(7, 7, 7));
        Shown.Is("▁ █", new Sparkline(1, double.NaN, 3));
        Shown.Is("(no data)", new Sparkline());
        Shown.Is("CPU ▁▅█ 3 (1 to 3)", new Sparkline(1, 2, 3).Label("CPU").ShowNumbers());
        Shown.Is("_=#", new Sparkline(1, 2, 3).Style(SparklineStyles.Ascii));
        // 100 values in 10 columns: averages, from the lowest to the highest.
        string text = Shown.Text(new Sparkline(Enumerable.Range(0, 100).Select(i => (double)i)), 10);
        Assert.Equal(10, text.Length);
        Assert.Equal(('▁', '█'), (text[0], text[^1]));
    }

    [Fact]
    public void Sparkline_can_be_three_rows_high()
    {
        Shown.Is("""
              █
             ▅█
            ▁██
            """, new Sparkline(1, 2, 3).Style(SparklineStyles.Tall));
    }
}
