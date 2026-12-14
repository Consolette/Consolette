using Xunit;

namespace Consolette.Tests;

/// <summary>A color, chosen from real colors.</summary>
public sealed class ColorPickerTests
{
    private static ColorPicker Label(IInputReader? reader = null) => new ColorPicker("Label", reader).Default("orange");

    [Fact]
    public void The_colors_are_seen_with_their_name() => Shown.Is("""
        ? Label  ██ orange  #ff9e3d
          ▐Names▌ Theme  Hues
           ██ ██ ██ ██ ██ ██ ██[██]██ ██
           ██ ██ ██ ██ ██ ██ ██ ██ ██ ██
           ██ ██ ██ ██ ██ ██ ██ ██ ██
          arrows move   Enter take   Tab next page
        """, Label());

    [Fact]
    public void The_colors_are_real()
    {
        string ansi = Label().ToAnsi();
        foreach (string name in new[] { "orange", "teal", "navy", "violet" })
        {
            UiColor color = UiColor.Parse(name);
            Assert.Contains($"38;2;{color.R};{color.G};{color.B}m", ansi);
        }

        Assert.Equal("✓ Label  ██ orange  #ff9e3d", Label().Press(ConsoleKey.Enter).ToText().TrimEnd());
    }

    [Fact]
    public void Arrows_go_through_the_picture()
    {
        ColorPicker label = Label();
        label.ToText(60); // ten colors in a row
        Assert.Equal(UiColor.Parse("amber"), label.Press(ConsoleKey.RightArrow).Color);
        Assert.Equal(UiColor.Parse("blue"), label.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.DownArrow).Color);
        Assert.Equal(UiColor.Parse("yellow"), label.Press(ConsoleKey.Home).Color);
        Assert.Equal(UiColor.Parse("olive"), label.Press(ConsoleKey.DownArrow).Press(ConsoleKey.End).Color); // a shorter row
        Assert.Equal(UiColor.Parse("olive"), label.Press(ConsoleKey.DownArrow).Press(ConsoleKey.RightArrow).Color); // the end
    }

    [Fact]
    public void A_name_or_a_hex_value_can_be_typed()
    {
        Assert.Equal(UiColor.Parse("pink"), Label().Type("pi").Color);
        Assert.Equal(UiColor.Parse("#12ab90"), Label().Type("#12ab90").Press(ConsoleKey.Enter).Answer);
        Assert.Equal(UiColor.Parse("#12ab90"), Label().Type("12ab90").Press(ConsoleKey.Enter).Answer);
        ColorPicker wrong = Label().Type("nope").Press(ConsoleKey.Enter);
        Assert.False(wrong.IsAnswered);
        Assert.Contains("✗ Please type a name like \"orange\"", wrong.ToText(80));
        Assert.DoesNotContain("✗", wrong.Press(ConsoleKey.RightArrow).ToText());
        Assert.Contains("██ #12ab90  near teal", new ColorPicker("Label").Default("#12ab90").ToText());
    }

    [Fact]
    public void Tab_goes_to_the_next_page_and_stays_near_the_color()
    {
        ColorPicker label = Label().Press(ConsoleKey.Tab).Press(ConsoleKey.Tab);
        Assert.Contains("▐Hues▌", label.ToText());
        Assert.True(label.Color.R > label.Color.G && label.Color.G > label.Color.B, label.Color.ToString()); // still something like orange
        Assert.Contains("▐Names▌", label.Press(ConsoleKey.Tab).ToText());
        Assert.Contains("▐Hues▌", label.Press(ConsoleKey.Tab, ConsoleModifiers.Shift).ToText());
    }

    [Fact]
    public void Your_own_colors_have_your_names()
    {
        ColorPicker brand = new ColorPicker("Brand").Palette("Brand", [("sea", "#0f766e"), ("sun", "#f59e0b")]);
        Assert.Equal("#0f766e", brand.Color.ToString());
        Assert.DoesNotContain("Brand▌", brand.ToText()); // one page needs no name
        Assert.Equal("✓ Brand  ██ sun  #f59e0b", brand.Type("su").Press(ConsoleKey.Enter).ToText().TrimEnd());
        Assert.Contains("▐Names▌", new ColorPicker("A").Palette("Empty").ToText()); // nothing to choose from: the usual pages
    }

    [Fact]
    public void There_are_different_looks_and_every_size_works()
    {
        Shown.Presets<ColorPickerStyle>(typeof(ColorPickerStyles), style => Label().Style(style));
        foreach (ColorPickerStyle style in ColorPickerStyles.All)
        {
            foreach (ColorPicker picker in new[] { Label().Style(style), Label().Style(style).Press(ConsoleKey.PageUp), new ColorPicker("One").Palette("A", "red").Style(style) })
            {
                for (int width = 1; width <= 90; width += 6)
                {
                    for (int height = 1; height <= 12; height++) Assert.NotEmpty(DatePickerTests.Low(picker, width, height));
                }
            }
        }
    }

    [Fact]
    public void It_asks_with_keys_and_in_a_pipe()
    {
        string log = PromptTests.Recorded(() => Assert.Equal(UiColor.Parse("teal"), Label(PromptTests.Keys("teal\r")).Ask()));
        Assert.Equal("✓ Label  ██ teal  " + UiColor.Parse("teal") + "\n", log);
        PipeTests.With("navy\n#123456\n\n", () =>
        {
            Assert.Equal(UiColor.Parse("navy"), new ColorPicker("A").Ask());
            Assert.Equal(UiColor.Parse("#123456"), new ColorPicker("A").Ask());
            Assert.Equal(UiColor.Parse("orange"), Label().Ask());
        });
        PipeTests.With("nope\n", () => Assert.Throws<InvalidOperationException>(() => Label().Ask()));
        UI.Test(() => Assert.Equal(UiColor.Parse("amber"), UI.PickColor("Label", "orange")), keys => keys.See("orange").Press(ConsoleKey.RightArrow).Enter()).Contains("amber");
    }
}
