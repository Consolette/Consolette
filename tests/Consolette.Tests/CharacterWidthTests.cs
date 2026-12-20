
namespace Consolette.Tests;

public class CharacterWidthTests
{
    [Theory]
    [InlineData("日", 2)]   // CJK: 2 columns per char, 日本 = 4 total
    [InlineData("本", 2)]
    [InlineData("a", 1)]
    [InlineData("Ж", 1)]
    public void Single_rune_widths(string s, int expected)
    {
        foreach (var rune in s.EnumerateRunes())
            Assert.Equal(expected, CharacterWidth.Width(rune));
    }

    [Fact]
    public void Japanese_two_characters_use_four_columns()
    {
        var runes = "日本".EnumerateRunes().ToArray();
        int total = 0;
        foreach (var r in runes) total += CharacterWidth.Width(r);
        Assert.Equal(4, total);
    }

    [Fact]
    public void Combining_accent_has_zero_width()
    {
        // 'e' + U+0301 combining acute
        var runes = "e\u0301".EnumerateRunes().ToArray();
        Assert.Equal(1, CharacterWidth.Width(runes[0]));
        Assert.Equal(0, CharacterWidth.Width(runes[1]));

        // As a cluster: width 1, two runes.
        int w = CharacterWidth.ClusterWidth(runes, out int count);
        Assert.Equal(1, w);
        Assert.Equal(2, count);
    }

    [Fact]
    public void Woman_technologist_emoji_is_two_columns()
    {
        // 👩‍💻 = U+1F469 U+200D U+1F4BB (ZWJ sequence)
        var runes = "\U0001F469\u200D\U0001F4BB".EnumerateRunes().ToArray();
        int w = CharacterWidth.ClusterWidth(runes, out int count);
        Assert.Equal(2, w);
        Assert.Equal(3, count);
    }

    [Fact]
    public void Plain_emoji_is_two_columns()
    {
        var runes = "\U0001F600".EnumerateRunes().ToArray();
        Assert.Equal(2, CharacterWidth.ClusterWidth(runes, out _));
    }

    [Fact]
    public void Regional_indicator_flags_are_two_columns()
    {
        // 🇭🇷 = two regional indicators, one cluster
        var runes = "\U0001F1ED\U0001F1F7".EnumerateRunes().ToArray();
        int w = CharacterWidth.ClusterWidth(runes, out _);
        Assert.Equal(2, w);
    }

    [Fact]
    public void Empty_string_has_zero_width()
    {
        Assert.Equal(0, CharacterWidth.ClusterWidth([], out int count));
        Assert.Equal(0, count);
    }

    /// <summary>One sign of every part of the table in Unicode, and the narrow signs between them.</summary>
    [Theory]
    [InlineData("ᄀ⌚⏩⏰☔♈⚓⚡⚪⚽⛄⛔⛪⛲⛵⛺⛽✅✊✨❌❓❗➕➰➿⬛⭐⭕", 2)]
    [InlineData("⺀あ㉐䷀一ꀀꥠ가豈︐︰﹨！￠𖿠𛀀🀄🃏🆎🆑🈁🌀🌭🌷🍾🎠🏏🏠🏴🏸👀👂📿🕋🕐🕺🖕🖤🗻🚀🛌🛐🛕🛫🛴🟠🤌🤼🥇🩰𠀀", 2)]
    [InlineData("🖥🛠🗑🌡🏷🕵🖨🛡✓✗⚠ℹ☎❤↺→─█⣿☰", 1)]
    public void Every_sign_has_its_width(string signs, int width)
    {
        foreach (System.Text.Rune sign in signs.EnumerateRunes()) Assert.True(CharacterWidth.Width(sign) == width, $"{sign} U+{sign.Value:X4}");
    }

    [Theory]
    [InlineData("می\u200cخواهم", 7)] // the sign between two letters that do not join
    [InlineData("\u200c", 0)]
    [InlineData("\u200d", 0)]
    [InlineData("🏴\U000E0067\U000E0062\U000E0065\U000E006E\U000E0067\U000E007F", 2)] // the flag of England
    [InlineData("👩‍💻", 2)]
    [InlineData("𑀓\U00011038", 1)] // a mark behind the first plane
    public void Signs_without_a_picture_take_no_column(string text, int width)
    {
        Assert.Equal(width, CharacterWidth.Width(text));
        var buffer = Rendering.ScreenBuffer.Create();
        buffer.WriteText(0, 0, text, default);
        buffer.WriteText(width, 0, "|", default);
        if (width > 0) Assert.Equal(text + "|", Rendering.ScreenText.Plain(buffer));
    }

    /// <summary>What is measured is what is drawn, whatever a character is made of.</summary>
    [Theory]
    [InlineData("स्त्री")]
    [InlineData("क्षि")]
    [InlineData("กำ")]
    [InlineData("ᄀ가")]
    [InlineData("각")]
    [InlineData("e\u0301")]
    [InlineData("🇭🇷")]
    [InlineData("1️⃣")]
    public void A_character_is_as_wide_as_the_place_it_takes(string text)
    {
        var buffer = Rendering.ScreenBuffer.Create();
        buffer.WriteText(0, 0, text + "|", default);
        Assert.Equal('|', buffer.ReadCell(CharacterWidth.Width(text), 0).Rune.Value);
        Assert.Equal(CharacterWidth.Width(text) + 1, buffer.Width);
    }
}
