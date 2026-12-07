using System.Text;
using Xunit;

namespace Consolette.Tests;

public sealed class BannerTests
{
    [Fact]
    public void Big_letters_in_half_blocks()
    {
        string text = Shown.Text(new Banner("HI"));
        Assert.Equal(5, text.Split('\n').Length);
        Assert.Matches("^[█▀▄ \\n]+$", text);
        Shown.Is("", new Banner(""));
        Shown.Is("", new Banner("  "));
    }

    [Fact]
    public void Every_letter_has_a_picture_of_its_own()
    {
        const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?-+*/=()[]<>%&#@'\"_ČĆĐŠŽčćđšžÄÖÜäöüßÉé";
        string[] big = [.. Letters.Select(c => Shown.Text(new Banner(c.ToString())))];
        for (int i = 0; i < Letters.Length; i++)
        {
            // Nothing is written in normal size: every character is in the font.
            Assert.DoesNotContain(big[i], char.IsLetterOrDigit);
            Assert.True(big[i].Length > 0, Letters[i].ToString());
        }

        Assert.Equal(Letters.Length, big.Distinct().Count());
    }

    [Fact]
    public void A_missing_character_is_shown_in_normal_size()
    {
        Assert.Contains("語", Shown.Text(new Banner("A語")));
    }

    [Fact]
    public void The_small_font_comes_before_line_breaks()
    {
        var banner = new Banner("BUILD READY");
        int big = banner.Measure(200).Height;
        Assert.Equal(5, big);
        // In one row, but with the small font.
        Assert.Equal(3, banner.Measure(60).Height);
        // Between the words.
        Assert.Equal(11, banner.Measure(36).Height);
        // Nothing fits any more: normal text.
        Shown.Is("HE\nLL\nO", new Banner("HELLO"), 2);
        for (int width = 1; width < 90; width++) Assert.True(banner.Measure(width).Width <= width, width.ToString());
    }

    [Fact]
    public void A_font_can_be_chosen_and_a_new_line_starts_a_new_row()
    {
        Assert.Equal(3, new Banner("OK").Font(BannerFonts.Small).Measure(80).Height);
        Assert.Equal(5, new Banner("OK").Font(BannerFonts.Big).Measure(80).Height);
        Assert.Equal(11, new Banner("A\nB").Measure(80).Height);
        Assert.Equal(2, BannerFonts.All.Count);
        Assert.True(BannerFonts.Big.Height > BannerFonts.Small.Height);
    }

    [Fact]
    public void Align_spacing_and_colors()
    {
        int First(Banner banner) => Shown.Text(banner).Split('\n').Min(r => r.Length - r.TrimStart().Length);
        Assert.Equal(0, First(new Banner("HI")));
        Assert.InRange(First(new Banner("HI").Align(TextAlignment.Center)), 20, 30);
        Assert.InRange(First(new Banner("HI").Align(TextAlignment.Right)), 44, 56);
        Assert.True(new Banner("HI").Spacing(BannerSpacing.Wide).Measure(80).Width > new Banner("HI").Measure(80).Width);

        UiColor red = "#ff0000", blue = "#0000ff";
        Assert.Contains("38;2;255;0;0", new Banner("HI").Color(red).ToAnsi(60));
        string two = new Banner("HI").Gradient(red, blue).ToAnsi(60);
        Assert.Contains("38;2;255;0;0", two);
        Assert.Contains("38;2;0;0;255", two);
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<BannerStyle>(typeof(BannerStyles), style => new Banner("Yes").Style(style));

    /// <summary>A font with boxes, made by hand: <c> _ / |A| / - </c>, with the hard space $ below.</summary>
    private static string Boxes(string header = "flf2a$ 3 2 9 15 1")
    {
        var font = new StringBuilder(header + "\nA font for the tests\n$ @\n$ @\n$ @@\n");
        for (char c = '!'; c <= '~'; c++) font.Append(c == '@' ? " _ #\n|@|#\n - ##\n" : $" _ @\n|{c}|@\n - @@\n");
        foreach (char c in "ÄÖÜäöüß") font.Append($" _ @\n|{c}|@\n - @@\n");
        // Letters with a number: hexadecimal, decimal, and one that is no character.
        return font.Append("0x010C  C WITH CARON\n _ @\n|Č|@\n - @@\n269\n _ @\n|č|@\n - @@\n-2 nothing\n _ @\n|?|@\n - @@\n").ToString();
    }

    [Fact]
    public void A_figlet_font_can_be_read()
    {
        BannerFont font = BannerFont.Parse(Boxes());
        Assert.Equal(3, font.Height);
        Shown.Is("""
             _  _  _  _  _
            |a||Č||č||ß||@|
             -  -  -  -  -
            """, new Banner("aČčß@").Font(font).Spacing(BannerSpacing.Wide));
        // The rules of this font let two equal signs become one.
        Shown.Is("""
             _ _
            |a|b|
             - -
            """, new Banner("ab").Font(font));
        Shown.Is("""
             _ _
            |a|b|
             - -
             _
            |c|
             -
            """, new Banner("ab c").Font(font), 6);
    }

    [Fact]
    public void A_figlet_font_comes_from_a_file()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Boxes());
            BannerFont font = BannerFont.Load(path);
            Assert.Equal(Path.GetFileNameWithoutExtension(path), font.Name);
            Assert.Contains("|x|", Shown.Text(new Banner("x").Font(font)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("flf2a$ x 2 9 0 0")]
    [InlineData("flf2a$ 3 2 9 0 0\n@\n@\n@@\n")]
    public void Other_files_are_refused(string text) => Assert.Throws<FormatException>(() => BannerFont.Parse(text));
}
