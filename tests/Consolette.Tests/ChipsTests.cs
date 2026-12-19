namespace Consolette.Tests;

public sealed class ChipsTests
{
    [Fact]
    public void Chips_wrap_to_the_next_row()
    {
        var chips = new Chips("Travel", "Food", "Music").Style(ChipsStyles.Framed);
        Shown.Is("""
            ╭────────╮ ╭──────╮ ╭───────╮
            │ Travel │ │ Food │ │ Music │
            ╰────────╯ ╰──────╯ ╰───────╯
            """, chips);
        Shown.Is("""
            ╭────────╮ ╭──────╮
            │ Travel │ │ Food │
            ╰────────╯ ╰──────╯
            ╭───────╮
            │ Music │
            ╰───────╯
            """, chips, 24);
    }

    [Fact]
    public void Selected_chips_have_a_sign_without_colors_too()
    {
        Shown.Is("[Travel] [x Food]", new Chips("Travel", "Food").Selected("Food").Style(ChipsStyles.Ascii));
        foreach (ChipsStyle style in ChipsStyles.All.Where(style => !style.Ascii))
            Assert.Contains("✓", new Chips("Travel", "Food").Selected("Food").Style(style).ToText(40));
    }

    [Fact]
    public void MaxRows_says_how_many_there_are_more()
    {
        Chips chips = new Chips("Travel", "Food", "Music", "Films").MaxRows(1).Style(ChipsStyles.Ascii);
        Shown.Is("[Travel] [Food] [Music] [Films]", chips, 40);
        Shown.Is("[Travel] [Food] +2 more", chips, 24);
        Shown.Is("+4 more", chips, 8);
    }

    [Fact]
    public void From_takes_text_and_tone_of_every_item()
    {
        Chips chips = Chips.From(new[] { ("api", true), ("web", false) }, s => s.Item1, s => s.Item2 ? Tone.Success : Tone.Error);
        Assert.Equal(new Chips().Add("api", Tone.Success).Add("web", Tone.Error).ToAnsi(40), chips.ToAnsi(40));
        Assert.NotEqual(new Chips("api", "web").ToAnsi(40), chips.ToAnsi(40));
    }

    [Fact]
    public void Every_width_and_every_text()
    {
        Shown.Is("(no data)", new Chips());
        Chips chips = new Chips("語言", "👩‍💻 Ann", "", "two\nrows", new string('x', 90)).Selected("語言");
        foreach (ChipsStyle style in ChipsStyles.All)
        {
            for (int width = 1; width < 100; width++)
                Assert.All(chips.Style(style).ToText(width).Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, row));
        }
    }

    [Fact]
    public void The_looks_are_different()
    {
        Shown.Presets<ChipsStyle>(typeof(ChipsStyles), style => new Chips("Travel", "Food").Style(style));
        Shown.Presets<ChipsStyle>(typeof(ChipsStyles), style => new Chips("Travel", "Food").Selected("Food").Style(style));
    }
}
