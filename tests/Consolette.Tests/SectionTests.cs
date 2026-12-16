using Xunit;

namespace Consolette.Tests;

public sealed class SectionTests
{
    private static Accordion Three() => new Accordion().Add("One", "a\nb", open: true).Add("Two", "c").Add("Three", "d");

    private static ConsoleKeyInfo Key(ConsoleKey key) => new('\0', key, false, false, false);

    [Fact]
    public void The_content_is_there_only_when_it_is_open()
    {
        var section = new Section("Details", "12 files", new Pane("x")).Note("3 s");
        Shown.Is("▸ Details  3 s", section);
        Assert.False(section.IsOpen);
        Shown.Is("""
            ▾ Details  3 s
              12 files
              ╭───╮
              │ x │
              ╰───╯
            """, section.Open());
        Assert.False(section.Toggle().IsOpen);
    }

    [Fact]
    public void An_accordion_has_an_empty_row_only_after_open_content() => Shown.Is("""
        ▾ One
          a
          b

        ▸ Two
        ▸ Three
        """, Three());

    [Fact]
    public void The_keys_move_open_and_close()
    {
        Accordion all = Three();
        Assert.False(all.HandleKey(Key(ConsoleKey.UpArrow)));
        Assert.True(all.HandleKey(Key(ConsoleKey.DownArrow)));
        Assert.Equal(1, all.Current);
        Assert.True(all.HandleKey(Key(ConsoleKey.Enter)));
        Assert.Equal([true, true, false], all.Sections.Select(s => s.IsOpen));
        Assert.False(all.HandleKey(Key(ConsoleKey.RightArrow))); // it is open already
        Assert.True(all.HandleKey(Key(ConsoleKey.LeftArrow)));
        Assert.False(all.Sections[1].IsOpen);
        Assert.True(all.HandleKey(Key(ConsoleKey.End)));
        Assert.True(all.HandleKey(Key(ConsoleKey.Spacebar)));
        Assert.True(all.Sections[2].IsOpen);
        Assert.False(all.HandleKey(Key(ConsoleKey.X)));
    }

    [Fact]
    public void Only_one_closes_the_others_and_OnToggle_hears_it()
    {
        var log = new List<string>();
        Accordion all = new Accordion(new Section("One", "a").Open().OnToggle(open => log.Add($"one {open}")), new Section("Two", "b").OnToggle(open => log.Add($"two {open}"))).OnlyOne();
        all.HandleKey(Key(ConsoleKey.DownArrow));
        all.HandleKey(Key(ConsoleKey.Enter));
        Assert.Equal([false, true], all.Sections.Select(s => s.IsOpen));
        Assert.Equal(["one False", "two True"], log);
    }

    [Fact]
    public void In_a_full_screen_the_keys_work_by_themselves_wherever_it_stands()
    {
        Accordion left = Three();
        var right = new Section("Right", "hidden text");
        UI.Test(() => UI.FullScreen(() => Split.Columns("a", "b").Show("a", new Pane(new Stack("head", left))).Show("b", right)), keys => keys
            .See("▾ One").Enter().See("▸ One").Down().Enter().See("▾ Two")
            .Tab().Enter().See("hidden text")
            .Tab().Enter().See("▸ Two")
            .Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift).Enter().Look(x => Assert.DoesNotContain("hidden text", x.Text))
            .Type("q"), 50, 14);
        Assert.Equal([false, false, false], left.Sections.Select(s => s.IsOpen));
    }

    [Fact]
    public void The_program_gets_the_keys_that_no_section_uses()
    {
        var pressed = new List<ConsoleKey>();
        Accordion all = Three();
        UI.Test(() => UI.FullScreen(() => all, key =>
        {
            pressed.Add(key.Key);
            return key.Key != ConsoleKey.Q;
        }), keys => keys.Down().Type("x").Enter().Tab().Type("q"), 40, 12);
        Assert.Equal([ConsoleKey.X, ConsoleKey.Tab, ConsoleKey.Q], pressed);
        Assert.True(all.Sections[1].IsOpen);
    }

    [Fact]
    public void A_low_window_scrolls_and_says_how_much_is_hidden()
    {
        var all = new Accordion().Add("Long", string.Join('\n', Enumerable.Range(1, 30).Select(i => $"line {i}")), open: true).Add("Last", "end");
        UI.Test(() => UI.FullScreen(() => all), keys => keys
            .See("line 1").See("↓").Press(ConsoleKey.PageDown).See("↑").Look(x => Assert.DoesNotContain("line 1\n", x.Text))
            .Down().See("▸ Last").Enter().See("end")
            .Type("q"), 40, 9);
    }

    [Fact]
    public void Every_width_and_height_works()
    {
        foreach (SectionStyle style in SectionStyles.All)
        {
            for (int width = 1; width < 24; width++)
            {
                for (int height = 1; height < 12; height += 2)
                {
                    Accordion all = Three().Style(style).OpenAll();
                    UI.Test(() => UI.FullScreen(() => all), keys => keys.Down(4).Look(x => Assert.True(x.Height <= height)).Enter().Up(3).Type("q"), width, height);
                }
            }
        }
    }

    [Fact]
    public void An_empty_accordion_is_nothing()
    {
        Assert.Equal("", Shown.Text(new Accordion()));
        Assert.False(new Accordion().HandleKey(Key(ConsoleKey.Enter)));
        Shown.Is("▾ Empty", new Section("Empty").Open());
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<SectionStyle>(typeof(SectionStyles), style => Three().Style(style));
}
