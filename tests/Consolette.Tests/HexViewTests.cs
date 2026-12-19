namespace Consolette.Tests;

public sealed class HexViewTests
{
    private static readonly byte[] Hello = "Hello\0\r\n"u8.ToArray();

    private static byte[] Bytes(int count) => [.. Enumerable.Range(0, count).Select(i => (byte)i)];

    [Fact]
    public void Numbers_text_and_names() => Shown.Is("""
        0000  48 65 6C 6C 6F 00 0D 0A │ Hello···

        ■ 0000 – 0004  word
        """, new HexView(Hello).Mark(0, 5, "word"));

    [Fact]
    public void A_narrow_window_has_fewer_bytes_in_a_row()
    {
        Shown.Is("""
            0000  48 65 6C 6C │ Hell
            0004  6F 00 0D 0A │ o···
            """, new HexView(Hello), 30);
        Shown.Is("""
            48 65 6C 6C │ Hell
            6F 00 0D 0A │ o···
            """, new HexView(Hello), 20);
        Shown.Is("48\n65\n6C\n6C\n6F\n00\n0D\n0A", new HexView(Hello), 4);
    }

    [Fact]
    public void Equal_rows_are_one_but_a_mark_is_always_seen() => Shown.Is("""
        0000  00 00 00 00 00 00 00 00 │ ········
              … 4 more rows like this
        0028  00 00 00 00 00 00 00 00 │ ········
        0030  00 00 00 00 00 00 00 00 │ ········
              … 9 more rows like this

        ■ 0028  here
        """, new HexView(new byte[128]).Mark(40, 1, "here"), 40);

    [Fact]
    public void Find_marks_every_place_once() => Shown.Is("""
        0100  61 62 61 62 61 78 │ ababax

        ■ 2 times  pair
        """, new HexView("ababax"u8.ToArray()).Start(0x100).Find("ab"u8, "pair"), 40);

    [Fact]
    public void Addresses_grow_with_the_data()
    {
        Assert.StartsWith("0000FFFF  48", new HexView(Hello).Start(0xFFFF).ToText(60));
        Assert.StartsWith("0000000100000000  48", new HexView(Hello).Start(0x1_0000_0000).ToText(60));
    }

    [Fact]
    public void MaxRows_says_how_much_there_is_more() =>
        Assert.EndsWith("… 1,992 more bytes", new HexView(Bytes(2000)).MaxRows(1).ToText(40).TrimEnd());

    [Fact]
    public void Strange_marks_and_every_width()
    {
        Shown.Is("(no data)", new HexView(Array.Empty<byte>()).Mark(0, 4, "nothing"));
        HexView view = new HexView(Bytes(300)).Mark(-5, 7, "before").Mark(290, 100, "after").Mark(3, 0, "none").Mark(900, 1, "far");
        Assert.DoesNotContain("none", view.ToText(80));
        foreach (HexStyle style in HexStyles.All)
        {
            for (int width = 1; width < 90; width++)
                Assert.All(view.Style(style).ToText(width).Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, row));
        }
    }

    [Fact]
    public void A_file_and_one_line_of_code()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, Hello);
            Assert.Equal(new HexView(Hello).ToText(60), HexView.FromFile(path).ToText(60));
        }
        finally
        {
            File.Delete(path);
        }

        var screen = new MemoryScreen(60, 5);
        screen.Run(() => UI.Hex(Hello));
        Film.Shows("0000  48 65 6C 6C 6F 00 0D 0A │ Hello···", screen);
    }

    [Fact]
    public void The_looks_are_different() => Shown.Presets<HexStyle>(typeof(HexStyles), style => new HexView("BM\0\0\0\0London, Leeds"u8.ToArray()).Style(style));
}
