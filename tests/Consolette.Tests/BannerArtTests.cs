using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The pictures of the letters in the looks that have letters or forms of their own.</summary>
public sealed class BannerArtTests
{
    [Fact]
    public void Thin_letters()
    {
        Is("ABCDEFGHIJKLM", """
            ╭─╮ ┌─╮ ╭─╴ ┌─╮ ┌─╴ ┌─╴ ╭─╴ ╷ ╷ ╷   ╷ ╷ ╷ ╷   ╭┬╮
            ├─┤ ├─┤ │   │ │ ├─  ├─  │╶┐ ├─┤ │   │ ├┬╯ │   │││
            ╵ ╵ └─╯ ╰─╴ └─╯ └─╴ ╵   ╰─╯ ╵ ╵ ╵ ╰─╯ ╵╰╴ └─╴ ╵╵╵
            """);
        Is("NOPQRSTUVWXYZ", """
            ╭╮╷ ╭─╮ ┌─╮ ╭─╮ ┌─╮ ╭─╴ ╶┬╴ ╷ ╷ ╷ ╷ ╷╷╷ ╲ ╱ ╷ ╷ ╶─┐
            │││ │ │ ├─╯ │ │ ├┬╯ ╰─╮  │  │ │ │╭╯ │││  ╳  ╰┬╯  ╱
            ╵╰╯ ╰─╯ ╵   ╰─┼ ╵╰╴ ╶─╯  ╵  ╰─╯ ╰╯  ╰┴╯ ╱ ╲  ╵  └─╴
            """);
        Is("0123456789", """
            ╭─╮ ╶┐  ╶─╮ ╶─╮ ╷ ╷ ┌─╴ ╭─╴ ╶─┐ ╭─╮ ╭─╮
            │╱│  │  ╭─╯ ╶─┤ ╰─┤ ╰─╮ ├─╮   │ ├─┤ ╰─┤
            ╰─╯ ╶┴╴ ╰─╴ ╶─╯   ╵ ╶─╯ ╰─╯   ╵ ╰─╯ ╶─╯
            """);
        Is(".,:;!?-_+=/\\|", """
                    │ ╶─╮         ╷       ╱ ╲   │
                · · ╵  ╭╯ ╶╴     ╶┼╴ ══  ╱   ╲  │
            · , · , ·  ·     ───  ╵     ╱     ╲ │
            """);
        Is("()[]{}<>'\"*#%", """
            ╭ ╮ ┌╴ ╶┐  ╭ ╮      ╵ ╵╵   ╷ ╷ o ╱
            │ │ │   │ ╶┤ ├╴ ╱ ╲      * ┼─┼  ╱
            ╰ ╯ └╴ ╶┘  ╰ ╯  ╲ ╱        ┼─┼ ╱ o
            """);
        Is("&@$€^~`°•·«»…", """
            ╭╮  ╭─╮ ╭┼╴ ╭─╴ ╱╲   ╲ °
            ├┼╴ │╭┤ ╰┼╮ ┼─     ~     • · « »
            ╰╯  ╰┴╯ ╶┼╯ ╰─╴                  ···
            """);
        Is("–—ßĐŁØÆŒ", """
                    ╭─╮ ┌─╮ ╷   ╭─╱ ╭─┬─╴ ╭─┬─╴
            ── ──── │╶┤ ┼╴│ ┼╴  │╱│ ├─┼─  │ ├─
                    ╵╶╯ └─╯ └─╴ ╱─╯ ╵ └─╴ ╰─┴─╴
            """);
        Is("→←✓♥★", """

            ──→ ←──   ╱ ♥ ★
                    ╲╱
            """);
        Is("ÇÉŮŽ", """
                 ´   °   ˇ
            ╭─╴ ┌─╴ ╷ ╷ ╶─┐
            │   ├─  │ │  ╱
            ╰─╴ └─╴ ╰─╯ └─╴
            """);

        static void Is(string text, string expected) => Shown.Is(expected, new Banner(text).Style(BannerStyles.Thin), 100);
    }

    [Fact]
    public void Depth_letters()
    {
        Is("ABCDEFGHIJ", """
             ████╗ █████╗  █████╗█████╗ ██████╗██████╗ █████╗██╗ ██╗██╗    ██╗
            ██╔═██╗██╔═██╗██╔═══╝██╔═██╗██╔═══╝██╔═══╝██╔═══╝██║ ██║██║    ██║
            ██████║█████╔╝██║    ██║ ██║████╗  ████╗  ██║███╗██████║██║    ██║
            ██╔═██║██╔═██╗██║    ██║ ██║██╔═╝  ██╔═╝  ██║╚██║██╔═██║██║██╗ ██║
            ██║ ██║█████╔╝╚█████╗█████╔╝██████╗██║    ╚█████║██║ ██║██║╚████╔╝
            ╚═╝ ╚═╝╚════╝  ╚════╝╚════╝ ╚═════╝╚═╝     ╚════╝╚═╝ ╚═╝╚═╝ ╚═══╝
            """);
        Is("KLMNOPQRS", """
            ██╗ ██╗██╗    ███╗ ███╗███╗ ██╗ ████╗ █████╗  ████╗  █████╗  █████╗
            ██║██╔╝██║    ████████║████╗██║██╔═██╗██╔═██╗██╔═██╗ ██╔═██╗██╔═══╝
            ████╔╝ ██║    ██╔██╔██║██╔████║██║ ██║█████╔╝██║ ██║ █████╔╝╚████╗
            ██╔██╗ ██║    ██║╚═╝██║██║╚███║██║ ██║██╔══╝ ██║███║ ██╔██║  ╚══██╗
            ██║╚██╗██████╗██║   ██║██║ ╚██║╚████╔╝██║    ╚██████╗██║╚██╗█████╔╝
            ╚═╝ ╚═╝╚═════╝╚═╝   ╚═╝╚═╝  ╚═╝ ╚═══╝ ╚═╝     ╚═════╝╚═╝ ╚═╝╚════╝
            """);
        Is("TUVWXYZ", """
            ██████╗██╗ ██╗██╗ ██╗██╗   ██╗██╗ ██╗██╗ ██╗██████╗
            ╚═██╔═╝██║ ██║██║ ██║██║   ██║╚████╔╝██║ ██║╚══██╔╝
              ██║  ██║ ██║██║ ██║██║██╗██║ ╚██╔╝ ╚████╔╝  ██╔╝
              ██║  ██║ ██║╚████╔╝████████║ ████╗  ╚██╔╝  ██╔╝
              ██║  ╚████╔╝ ╚██╔╝ ███╔═███║██╔═██╗  ██║  ██████╗
              ╚═╝   ╚═══╝   ╚═╝  ╚══╝ ╚══╝╚═╝ ╚═╝  ╚═╝  ╚═════╝
            """);
        Is("0123456789", """
             ████╗  ██╗ █████╗ █████╗ ██╗ ██╗██████╗ ████╗ ██████╗ ████╗  ████╗
            ██╔███╗███║ ╚═══██╗╚═══██╗██║ ██║██╔═══╝██╔══╝ ╚═══██║██╔═██╗██╔═██╗
            ██████║╚██║  ████╔╝ ████╔╝██████║█████╗ █████╗    ██╔╝╚████╔╝╚█████║
            ███╔██║ ██║ ██╔══╝  ╚══██╗╚═══██║╚═══██╗██╔═██╗  ██╔╝ ██╔═██╗ ╚══██║
            ╚████╔╝████╗██████╗█████╔╝    ██║█████╔╝╚████╔╝  ██║  ╚████╔╝ ████╔╝
             ╚═══╝ ╚═══╝╚═════╝╚════╝     ╚═╝╚════╝  ╚═══╝   ╚═╝   ╚═══╝  ╚═══╝
            """);
        Is(".,:;!?-_+=/\\|", """
                            ██╗██████╗                                    ██╗██╗    ██╗
                    ██╗  ██╗██║╚═════██╗                  ██╗  ██████╗    ██║██║    ██║
                    ╚═╝  ╚═╝██║  ████╔═╝██████╗         ██████╗╚═════╝  ██╔═╝╚═██╗  ██║
                 ██╗██╗  ██╗╚═╝  ╚═══╝  ╚═════╝         ╚═██╔═╝██████╗██╔═╝    ╚═██╗██║
            ██╗██╔═╝╚═╝██╔═╝██╗  ██╗           ████████╗  ╚═╝  ╚═════╝██║        ██║██║
            ╚═╝╚═╝     ╚═╝  ╚═╝  ╚═╝           ╚═══════╝              ╚═╝        ╚═╝╚═╝
            """);
        Is("ÇÉŮŽ", """
                      ██╗   ██╗  ██╗ ██╗
                    ██╔═╝ ██╔═██╗╚═██╔═╝
                    ╚═╝   ╚═╝ ╚═╝  ╚═╝
             █████╗██████╗██╗ ██╗██████╗
            ██╔═══╝██╔═══╝██║ ██║╚══██╔╝
            ██║    ████╗  ██║ ██║  ██╔╝
            ██║    ██╔═╝  ██║ ██║ ██╔╝
            ╚█████╗██████╗╚████╔╝██████╗
             ╚════╝╚═════╝ ╚═══╝ ╚═════╝
            """);

        static void Is(string text, string expected) => Shown.Is(expected, new Banner(text).Style(BannerStyles.Depth), 100);
    }

    [Fact]
    public void Slant_letters()
    {
        Is("ABCDEFGHIJ", """
                ▄▟▀▀█▙ ▟█▀▀█▙ ▄▟▀▀█▙ ▟█▀▀█▙ ▟█▀▀▀▀▘▟█▀▀▀▀▘▄▟▀▀█▙ ▟█▘ ▟█▘▟█▘    ▟█▘
               ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘ ▝▀▘▟█▘ ▟█▘▟█▘    ▟█▘    ▟█▘    ▟█▘ ▟█▘▟█▘    ▟█▘
              ▟█▀▀██▘▟█▀▀█▙ ▟█▘    ▟█▘ ▟█▘▟█▀▀▀▘ ▟█▀▀▀▘ ▟█▘▝██▘▟█▀▀██▘▟█▘    ▟█▘
             ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘ ▄▄ ▟█▘ ▟█▘▟█▘    ▟█▘    ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘▄▄  ▟█▘
            ▟█▘ ▟█▘▟█▙▄▟▀▘▝█▙▄▟▀▘▟█▙▄▟▀▘▟█▙▄▄▄ ▟█▘    ▝█▙▄▟▀▘▟█▘ ▟█▘▟█▘▝█▙▄▟▀▘
            """);
        Is("KLMNOPQR", """
                ▟█▘ ▟█▘▟█▘    ▟█▙  ▄▟█▘▟█▙  ▟█▘▄▟▀▀█▙ ▟█▀▀█▙ ▄▟▀▀█▙  ▟█▀▀█▙
               ▟█▘▄▟▀▘▟█▘    ▟██▙▄▟██▘▟██▙ ▟█▘▟█▘ ▟█▘▟█▘ ▟█▘▟█▘ ▟█▘ ▟█▘ ▟█▘
              ▟███▘  ▟█▘    ▟█▘▝▀▘▟█▘▟█▀█▙▟█▘▟█▘ ▟█▘▟█▙▄▟▀▘▟█▘ ▟█▘ ▟█▙▄▟▀▘
             ▟█▘▝█▙ ▟█▘    ▟█▘   ▟█▘▟█▘▝███▘▟█▘ ▟█▘▟█▘    ▟█▘▄▟█▘ ▟█▘▝█▙
            ▟█▘ ▟█▘▟█▙▄▄▄ ▟█▘   ▟█▘▟█▘ ▝██▘▝█▙▄▟▀▘▟█▘    ▝█▙▄▝█▙ ▟█▘ ▟█▘
            """);
        Is("STUVWXYZ", """
                ▄▟▀▀█▙ ▝▀██▀▀▘▟█▘ ▟█▘▟█▘ ▟█▘▟█▘   ▟█▘▟█▘ ▟█▘▟█▘ ▟█▘▝▀▀▀██▘
               ▟█▙      ▟█▘  ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘   ▟█▘▝█▙▄▟▀▘▟█▘ ▟█▘   ▄▟▀▘
               ▝▀▀█▙   ▟█▘  ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘▄▄ ▟█▘  ▟█▘  ▝█▙▄▟▀▘ ▄▟▀▘
             ▄▄  ▟█▘  ▟█▘  ▟█▘ ▟█▘▝█▙▄▟▀▘▟██▀▀███▘▄▟▀▀█▙   ▟█▘  ▟█▀▘
            ▝█▙▄▟▀▘  ▟█▘  ▝█▙▄▟▀▘  ▟█▘  ▟█▀▘ ▝██▘▟█▘ ▟█▘  ▟█▘  ▟█▙▄▄▄
            """);
        Is("abcdefghij", """
               ▄▟▀▀█▙ ▟█▀▀█▙ ▄▟▀▀█▙ ▟█▀▀█▙ ▟█▀▀▀▀▘▟█▀▀▀▀▘▄▟▀▀▀▘ ▟█▘ ▟█▘▟█▘    ▟█▘
              ▟█▙▄▟█▘▟█▙▄▟▀▘▟█▘    ▟█▘ ▟█▘▟█▙▄▄  ▟█▙▄▄  ▟█▘▄▄▄ ▟█▙▄▟█▘▟█▘    ▟█▘
             ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘ ▄▄ ▟█▘ ▟█▘▟█▘    ▟█▘    ▟█▘ ▟█▘▟█▘ ▟█▘▟█▘▄▄  ▟█▘
            ▟█▘ ▟█▘▟█▙▄▟▀▘▝█▙▄▟▀▘▟█▙▄▟▀▘▟█▙▄▄▄ ▟█▘    ▝█▙▄▟▀▘▟█▘ ▟█▘▟█▘▝█▙▄▟▀▘
            """);
        Is("0123456789", """
                ▄▟▀▀█▙ ▄▟█▘ ▄▟▀▀█▙ ▄▟▀▀█▙    ▄▟█▘ ▟█▀▀▀▀▘▄▟▀▀█▙ ▝▀▀▀██▘▄▟▀▀█▙ ▄▟▀▀█▙
               ▟█▘▄▟█▘▝██▘ ▝▀▘ ▟█▘▝▀▘ ▟█▘ ▄▟▀██▘ ▟█▘    ▟█▘       ▄▟▀▘▟█▘ ▟█▘▟█▘ ▟█▘
              ▟█▙▝██▘ ▟█▘   ▄▟▀▘   ▝▀█▙ ▟█▘ ▟█▘ ▝▀▀▀█▙ ▟█▀▀█▙   ▄▟▀▘ ▄▟▀▀█▙ ▝█▙▄▟█▘
             ▟█▀▘▟█▘ ▟█▘ ▄▟▀▘   ▄▄  ▟█▘▝▀▀▀██▀▘▄▄  ▟█▘▟█▘ ▟█▘  ▟█▘  ▟█▘ ▟█▘    ▟█▘
            ▝█▙▄▟▀▘▄▟█▙ ▟█▙▄▄▄ ▝█▙▄▟▀▘    ▟█▘ ▝█▙▄▟▀▘▝█▙▄▟▀▘  ▟█▘  ▝█▙▄▟▀▘▝█▙▄▟▀▘
            """);
        Is(".,:;!?-_+=/\\|", """
                            ▗█▛▗▄▛▀▜█▖                             ▗▄▛▗█▖    ▗█▛
                     ▗█▛▗█▛▗█▛ ▀▀ ▗█▛              ▗█▛  ▗▄▄▄▄▖   ▗▄▛▀ ▜█▖   ▗█▛
                          ▗█▛  ▗▄▛▀  ▀▀▀▀        ▀▜█▛▀▀        ▗▄▛▀   ▜█▖  ▗█▛
                          ▀▀   ▀▀                 ▀▀   ▀▀▀▀▀ ▗▄▛▀     ▜█▖ ▗█▛
            ▗█▛▗█▛▗█▛▗█▛▗█▛  ▗█▛       ▗▄▄▄▄▄▖             ▗▄▛▀       ▜█▖▗█▛
               ▀     ▀
            """);
        Is("ÇÉŮŽ", """
                          ▄▟▀▘  ▄▝▀▙   ▝▙▄▝▘
                ▄▟▀▀█▙ ▄▄▄▄▄▄ ▄▄  ▄▄ ▄▄▄▄▄▄
               ▟█▘ ▝▀▘▟█▘    ▟█▘ ▟█▘   ▄▟▀▘
              ▟█▘    ▟█▀▀▀▘ ▟█▘ ▟█▘ ▄▟▀▘
             ▟█▘ ▄▄ ▟█▘    ▟█▘ ▟█▘▟█▀▘
            ▝█▙▄▟▀▘▟█▙▄▄▄ ▝█▙▄▟▀▘▟█▙▄▄▄
            """);

        static void Is(string text, string expected) => Shown.Is(expected, new Banner(text).Style(BannerStyles.Slant), 100);
    }

    [Fact]
    public void Small_letters_begin_with_their_bar()
    {
        Shown.Is("""
            ▄▀▀▀ ▄▀▀▄ █▄ █ ▄▀▀▀ ▄▀▀▄ █    █▀▀▀ ▀▀█▀▀ ▀▀█▀▀ █▀▀▀
            █    █  █ █ ▀█  ▀▀▄ █  █ █    █▀▀    █     █   █▀▀
             ▀▀▀  ▀▀  ▀  ▀ ▀▀▀   ▀▀  ▀▀▀▀ ▀▀▀▀   ▀     ▀   ▀▀▀▀
            """, new Banner("Consolette").Font(BannerFonts.Small));
        // A mark needs only one more row.
        Shown.Is("""
             ▀▄▀                         ▄▀
            ▄▄▄▄  ▄▄  ▄▄▄▄ ▄  ▄▄        ▄▄▄▄
             ▄▄▀ █  █ █▄▄  █ █▄▄█       █▄▄
            █▄▄▄ ▀▄▄▀ █    █ █  █ ▄▀    █▄▄▄
            """, new Banner("Žofia, é").Font(BannerFonts.Small));
    }

    [Fact]
    public void Every_sign_has_a_picture_in_every_look()
    {
        const string Signs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,:;!?-+*/=()[]<>%&#@'\"_\\{}$€^~`°•·«»…–—ßĐŁØÆŒ→←✓♥★ČĆŠŽÄÖÜÉ";
        foreach (BannerStyle look in BannerStyles.All)
        {
            string[] drawn = [.. Signs.Select(c => Shown.Text(new Banner(c.ToString()).Style(look)))];
            for (int i = 0; i < Signs.Length; i++) Assert.True(drawn[i].Trim().Length > 0, $"{Signs[i]} in {look}");
            Assert.True(Signs.Length == drawn.Distinct().Count(), $"{look}: {string.Join(" ", Signs.GroupBy(c => drawn[Signs.IndexOf(c)]).Where(g => g.Count() > 1).Select(g => string.Concat(g)))}");
        }
    }

    [Fact]
    public void Small_letters_are_shown_as_capitals_when_a_look_has_only_these()
    {
        foreach (BannerStyle look in new[] { BannerStyles.Thin, BannerStyles.Depth })
            Assert.Equal(Shown.Text(new Banner("ŽOFIA").Style(look)), Shown.Text(new Banner("Žofia").Style(look)));
    }

    [Fact]
    public void A_sign_without_a_picture_stays_readable()
    {
        foreach (BannerStyle look in BannerStyles.All) Assert.Contains("語", Shown.Text(new Banner("A語B").Style(look)));
    }

    [Fact]
    public void Every_look_fits_at_every_width()
    {
        foreach (BannerStyle look in BannerStyles.All)
        {
            var banner = new Banner("Everything is ready, Zoë 語").Style(look);
            for (int width = 1; width <= 200; width++)
            {
                foreach (string text in new[] { Shown.Text(banner, width), banner.ToText(width) })
                    Assert.All(text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, $"{look} at {width}: {row}"));
            }
        }
    }

    [Fact]
    public void A_shadow_falls_where_the_style_says()
    {
        Is(1, 1, """
            ██      ██
            ██░     ██░
            ██░     ██░
            ██░     ██░
            ██▄▄▄▄  ██░
             ░░░░░░  ░░
            """);
        Is(-1, 1, """
             ██      ██
            ░██     ░██
            ░██     ░██
            ░██     ░██
            ░██▄▄▄▄ ░██
            ░░░░░░  ░░
            """);
        Is(1, -1, """
             ░░      ░░
            ██░     ██░
            ██░     ██░
            ██░     ██░
            ██░░░░░ ██░
            ██▄▄▄▄  ██
            """);
        Is(2, 2, """
            ██░     ██░
            ██░░    ██░░
            ██░░    ██░░
            ██░░    ██░░
            ██▄▄▄▄░ ██░░
              ░░░░░░  ░░
            """);
        Is(0, 0, """
            ██     ██
            ██     ██
            ██     ██
            ██     ██
            ██▄▄▄▄ ██
            """);

        static void Is(int right, int down, string expected) =>
            Assert.Equal(expected.Replace("\r\n", "\n"), string.Join('\n', new Banner("LI").Style(BannerStyles.Shadow with { ShadowRight = right, ShadowDown = down }).ToText(40).Split('\n').Select(r => r.TrimEnd())).TrimEnd('\n'));
    }

    [Fact]
    public void With_colors_half_a_character_can_be_a_shadow()
    {
        var banner = new Banner("T").Color("#ff0000").Style(BannerStyles.Shadow);
        // The upper half is a letter, the lower one its shadow: a color of its own behind the character.
        Assert.Matches(@"38;2;255;0;0[;\d]*;48;2;(?!255;0;0)\d+;\d+;\d+m▀", banner.ToAnsi(40));
        Assert.DoesNotContain("░", banner.ToAnsi(40));
        // The shadow follows a gradient: it is not the same everywhere.
        string flowing = new Banner("TEST").Gradient("#ff0000", "#0000ff").Style(BannerStyles.Raised).ToAnsi(60);
        Assert.True(System.Text.RegularExpressions.Regex.Matches(flowing, @"48;2;\d+;\d+;\d+").Select(m => m.Value).Distinct().Count() > 2);
        // Too much is cut to four.
        Assert.Equal(new Banner("LI").Style(BannerStyles.Shadow with { ShadowRight = 4 }).Measure(60), new Banner("LI").Style(BannerStyles.Shadow with { ShadowRight = 90 }).Measure(60));
    }

    // ------------------------------------------------------------------ movement

    private static MemoryScreen Play(Action<MemoryScreen> work, int width = 60, int height = 20)
    {
        var screen = new MemoryScreen(width, height);
        screen.Run(() => work(screen));
        return screen;
    }

    [Fact]
    public void Letters_appear_one_after_the_other_and_stay()
    {
        var banner = new Banner("LIL").Style(BannerStyles.Thin);
        string whole = Shown.Text(banner);
        MemoryScreen screen = Play(s =>
        {
            Task plays = banner.PlayAsync(BannerMove.Write, TimeSpan.FromSeconds(2));
            s.Wait(0.8);
            Assert.False(plays.IsCompleted);
            Assert.StartsWith("╷", s.Text);
            Assert.NotEqual(whole, s.Text);
            s.Wait(1.5);
            plays.GetAwaiter().GetResult();
            UI.Say("after");
        });
        Film.Shows(whole + "\nafter", screen);
        Film.IsGivenBack(screen);
    }

    [Theory]
    [InlineData(BannerMove.Light)]
    [InlineData(BannerMove.Write)]
    [InlineData(BannerMove.Flow)]
    public void Every_movement_changes_the_picture_and_ends_with_the_finished_one(BannerMove move)
    {
        foreach (BannerStyle look in BannerStyles.All.Where(l => l.Shape != BannerShape.Ascii))
        {
            Banner banner = new Banner("Hi").Style(look).Gradient();
            Assert.NotEqual(Shown.Cells(banner), Shown.Cells(banner.At(move, 0.4)));
            Assert.Equal(Shown.Cells(banner), Shown.Cells(banner.At(move, 1)));
            Assert.Equal(Shown.Cells(banner), Shown.Cells(banner.At(move, 7)));
            Assert.Equal(Shown.Cells(banner.At(move, 0)), Shown.Cells(banner.At(move, -7)));
            Assert.Equal(banner.Measure(60), banner.At(move, 0).Measure(60));
        }
    }

    [Fact]
    public void Somebody_who_ends_it_early_gets_the_whole_picture()
    {
        var banner = new Banner("LIL").Style(BannerStyles.Thin);
        MemoryScreen screen = Play(s =>
        {
            using var stop = new CancellationTokenSource();
            Task plays = banner.PlayAsync(BannerMove.Write, TimeSpan.FromMinutes(1), stop.Token);
            s.Wait(1);
            stop.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(() => plays.GetAwaiter().GetResult());
            Assert.ThrowsAny<OperationCanceledException>(() => banner.PlayAsync(cancellationToken: stop.Token).GetAwaiter().GetResult());
        });
        Film.Shows(Shown.Text(banner), screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_pipe_gets_the_finished_picture_at_once()
    {
        var banner = new Banner("LIL").Style(BannerStyles.Thin);
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => banner.Play(BannerMove.Write, TimeSpan.FromHours(3)));
        Film.Shows(Shown.Text(banner), pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    [Fact]
    public void No_time_means_no_movement() =>
        Film.Shows(Shown.Text(new Banner("LIL")), Play(_ => new Banner("LIL").Play(time: TimeSpan.Zero)));

    [Fact]
    public void A_film_shows_the_movement()
    {
        Consolette.Film film = UI.Film(() => new Banner("LIL").Style(BannerStyles.Thin).Play(BannerMove.Write));
        Assert.True(film.Length > TimeSpan.FromSeconds(1));
        Assert.NotEqual(film.At(0.5).Text, film.At(9).Text);
    }
}
