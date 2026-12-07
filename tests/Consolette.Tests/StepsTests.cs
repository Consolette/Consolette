using Xunit;

namespace Consolette.Tests;

public sealed class StepsTests
{
    private static Steps Order() => new Steps().Add("Order", "10:41").Add("Payment", "by card").Add("Delivery").Current(1);

    [Fact]
    public void Steps_stand_on_a_line_with_the_names_below()
    {
        Shown.Is("""
                 ✓ ━━━━━━━━ ● ──────── ○
               Order     Payment   Delivery
               10:41     by card
            """, Order());
        Shown.Is("(no data)", new Steps());
    }

    [Fact]
    public void Current_failed_skipped_and_done_change_the_signs()
    {
        static string First(Steps steps) => Shown.Text(steps.Style(StepsStyles.Vertical)).Replace("\n", " ");
        Assert.Equal("● A │ ○ B │ ○ C", First(new Steps("A", "B", "C")));
        Assert.Equal("✓ A ┃ ✓ B ┃ ● C", First(new Steps("A", "B", "C").Current("C")));
        Assert.Equal("✓ A ┃ ✗ B │ ○ C", First(new Steps("A", "B", "C").Failed(1)));
        Assert.Equal("✓ A ┃ ● B │ ✗ C", First(new Steps("A", "B", "C").Current(1).Failed("C")));
        Assert.Equal("✓ A ┃ – B ┃ ● C", First(new Steps("A", "B", "C").Skipped("B").Current(2)));
        Assert.Equal("✓ A ┃ ✓ B ┃ ✓ C", First(new Steps("A", "B", "C").Done()));
        Assert.Throws<ArgumentException>(() => new Steps("A").Current("B"));
    }

    [Fact]
    public void Looks_with_another_shape()
    {
        Shown.Is("""
             ✓ Order ❯ ● Payment ❯ ○ Delivery
               10:41     by card
            """, Order().Style(StepsStyles.Arrows));
        Shown.Is("""
            ▐✓▌ Order ━━━━━━ ▐2▌ Payment ────── ▐3▌ Delivery
                10:41            by card
            """, Order().Style(StepsStyles.Numbers));
        Shown.Is("""
            ██████████████ ▓▓▓▓▓▓▓▓▓▓▓▓▓▓ ░░░░░░░░░░░░░░
            ✓ Order        ● Payment      ○ Delivery
              10:41          by card
            """, Order().Style(StepsStyles.Bar));
        Shown.Is("● ◉ ○  Payment  2/3  by card", Order().Style(StepsStyles.Dots));
        Shown.Is("""
            ╭─────────╮  ┏━━━━━━━━━━━┓  ╭────────────╮
            │ ✓ Order ┝━━┫ ● Payment ┠──┤ ○ Delivery │
            │   10:41 │  ┃   by card ┃  │            │
            ╰─────────╯  ┗━━━━━━━━━━━┛  ╰────────────╯
            """, Order().Style(StepsStyles.Boxes));
        Shown.Is("""
            [x] Order ====== [>] Payment ------ [ ] Delivery
                10:41            by card
            """, Order().Style(StepsStyles.Ascii));
    }

    [Fact]
    public void A_narrow_window_puts_the_steps_below_each_other()
    {
        const string Vertical = """
            ✓ Order
            ┃ 10:41
            ┃
            ● Payment
            │ by card
            │
            ○ Delivery
            """;
        Shown.Is(Vertical, Order(), 24);
        Shown.Is(Vertical, Order().Style(StepsStyles.Vertical));
        Shown.Is("""
            █ ✓ Order
            █   10:41
            ▓ ● Payment
            ▓   by card
            ░ ○ Delivery
            """, Order().Style(StepsStyles.Bar), 24);
        Shown.Is("""
            ▐✓▌ Order
             ┃  10:41
             ┃
            ▐2▌ Payment
             │  by card
             │
            ▐3▌ Delivery
            """, Order().Style(StepsStyles.Numbers), 24);
        Shown.Is("● ◉ ○\nPayment\n2/3", Order().Style(StepsStyles.Dots), 8);
        Shown.Is("Or\nde\nr", new Steps("Order"), 2);
    }

    [Fact]
    public void Long_names_break_in_their_column()
    {
        Shown.Is("""
                      ● ────────────────── ○
              Copy all files of    Start the service
                 the backup              again
            """, new Steps("Copy all files of the backup", "Start the service again"), 42);
        // The helper of the tests shows only the first part of a joined emoji.
        Shown.Is("""
            ┏━━━━━━━━━━━━━━┓  ╭────────╮
            ┃ ● 👩 Install ┠──┤ ○ 東京 │
            ┗━━━━━━━━━━━━━━┛  ╰────────╯
            """, new Steps("👩‍💻 Install", "東京").Style(StepsStyles.Boxes));
    }

    [Fact]
    public void No_letter_is_lost_at_any_width()
    {
        foreach (StepsStyle style in StepsStyles.All.Where(s => s.Shape != StepsShape.Dots))
        {
            for (int width = 14; width <= 120; width++)
            {
                string text = Shown.Text(new Steps().Add("Order", "10:41").Add("Payment", "by card").Add("Packing").Add("Delivery", "tomorrow").Style(style), width);
                Assert.All(["Order", "10:41", "Payment", "card", "Packing", "Delivery", "tomorrow"], word => Assert.Contains(word, text));
            }
        }
    }

    [Fact]
    public void From_a_list_with_components_as_notes()
    {
        Shown.Is("""
            ● api
            │ Load ████░░░░░░  41%
            │
            ○ db
              Load ███████░░░  78%
            """, Steps.From([("api", 41), ("db", 78)], s => s.Item1, s => new ProgressBar("Load", s.Item2)).Style(StepsStyles.Vertical), 22);
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<StepsStyle>(typeof(StepsStyles), style => Order().Style(style));
}
