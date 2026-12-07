using Xunit;

namespace Consolette.Tests;

public sealed class QuoteTests
{
    private static Quote Kay() => new("Simple things should be simple, complex things should be possible.", "Alan Kay");

    [Fact]
    public void The_rows_are_about_equally_long()
    {
        Shown.Is("""
            ▌ Simple things should be simple,
            ▌ complex things should be possible.
            ▌ — Alan Kay
            """, Kay());
        Shown.Is("▌ Short", new Quote("Short"));
    }

    [Fact]
    public void Looks_with_another_shape()
    {
        Shown.Is("""
            “Simple things should be simple,
             complex things should be possible.”
                              — Alan Kay, a talk
            """, Kay().Source("a talk").Style(QuoteStyles.Marks));
        Shown.Is("""
            ▄▀ ▄▀  Simple things should be simple,
            ██ ██  complex things should be possible.
                   — Alan Kay
            """, Kay().Style(QuoteStyles.BigMarks));
        Shown.Is("""
            ╭────────────────────────────────────╮
            │ Simple things should be simple,    │
            │ complex things should be possible. │
            ╰───────────────────────── Alan Kay ─╯
            """, Kay().Style(QuoteStyles.Boxed));
        Shown.Is("""
            ──────────────────────────────────
            Simple things should be simple,
            complex things should be possible.
            ────────────────────── Alan Kay ──
            """, Kay().Style(QuoteStyles.Lines));
        Shown.Is("""
               Simple things should be simple,
              complex things should be possible.
                            ─────
                           Alan Kay
            """, Kay().Style(QuoteStyles.Centered), 38);
        Shown.Is("""
            > Simple things should be simple,
            > complex things should be possible.
            > -- Alan Kay
            """, Kay().Style(QuoteStyles.Ascii));
    }

    [Fact]
    public void Narrow_windows_and_other_components()
    {
        Shown.Is("Short\n— Me", new Quote("Short", "Me"), 7);
        Shown.Is("""
            ▌ Speed ··· good
            ▌ Help ···· 東京
            ▌ — Ann
            """, new Quote(new KeyValueList().Add("Speed", "good").Add("Help", "東京"), "Ann"));
        foreach (QuoteStyle style in QuoteStyles.All)
        {
            for (int width = 1; width < 50; width++) Assert.True(Kay().Style(style).Measure(width).Width <= width);
        }
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<QuoteStyle>(typeof(QuoteStyles), style => Kay().Style(style));
}

public sealed class KeyHelpTests
{
    private static KeyHelp Keys() => new(("↑↓", "move"), ("Enter", "choose"), ("Space", "mark"), ("Esc", "back"));

    [Fact]
    public void Shortens_itself_step_by_step()
    {
        Shown.Is("↑↓ move   Enter choose   Space mark   Esc back", Keys());
        // First the gaps, then the last keys.
        Shown.Is("↑↓ move  Enter choose  Space mark  Esc back", Keys(), 43);
        Shown.Is("↑↓ move  Enter choose  Space mark …", Keys(), 42);
        Shown.Is("↑↓ move  Enter choose …", Keys(), 30);
        Shown.Is("↑↓ move …", Keys(), 9);
        Shown.Is("↑↓ mo…", Keys(), 6);
        Shown.Is("", new KeyHelp());
    }

    [Fact]
    public void Show_all_uses_rows_and_columns()
    {
        Shown.Is("↑↓ move   Enter choose   Space mark   Esc back", Keys().ShowAll());
        Shown.Is("""
            ↑↓    move     Space mark
            Enter choose   Esc   back
            """, Keys().ShowAll(), 40);
        Shown.Is("""
            ↑↓    move
            Enter choose
            Space mark
            Esc   back
            """, Keys().ShowAll(), 20);
    }

    [Fact]
    public void Other_looks()
    {
        Shown.Is("▐↑↓▌ move   ▐Enter▌ choose   ▐Space▌ mark   ▐Esc▌ back", Keys().Style(KeyHelpStyles.Caps));
        Shown.Is("<^v> move | <Enter> choose ...", Keys().Style(KeyHelpStyles.Ascii), 36);
        // The band goes over the whole width.
        Assert.Equal(60, Keys().Style(KeyHelpStyles.Band).Measure(60).Width);
        Shown.Is("a Ann   b 東京", KeyHelp.From([("a", "Ann"), ("b", "東京")], k => k.Item1, k => k.Item2));
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<KeyHelpStyle>(typeof(KeyHelpStyles), style => Keys().Style(style));
}
