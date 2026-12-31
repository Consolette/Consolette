using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A program in a full screen in memory that gets keys. Every look is one text.</summary>
internal static class Screen
{
    /// <summary>The picture below the dialogs of these tests.</summary>
    public static UiComponent Below => new Pane(string.Join('\n', Enumerable.Repeat("0123456789 0123456789 0123456789", 12))).Title("Below").Expand();

    /// <summary>Runs <paramref name="work"/> on the picture and returns the window at every <c>null</c> between the keys.</summary>
    public static List<string> Looks(Action<UiScreen> work, Action<UiKeys, Action<Recording>> keys, int width = 50, int height = 12)
    {
        var looks = new List<string>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Show(Below);
            work(screen);
        }), pressed => keys(pressed, look => looks.Add(look.Text)), width, height);
        return looks;
    }
}

public sealed class OverlayTests
{
    private static readonly string[] Letters = ["abcdefghijklmnop", "abcdefghijklmnop", "abcdefghijklmnop", "abcdefghijklmnop", "abcdefghijklmnop"];

    private static UiComponent Text => string.Join('\n', Letters);

    [Fact]
    public void A_part_lies_on_another_one_and_nothing_moves() => Shown.Is("""
        abcdefghijklmnop
        abcde╭───╮klmnop
        abcde│ x │klmnop
        abcde╰───╯klmnop
        abcdefghijklmnop
        """, new Overlay(Text).Show(new Pane("x")));

    [Theory]
    [InlineData(Spot.TopLeft, 0, 0)]
    [InlineData(Spot.Top, 7, 0)]
    [InlineData(Spot.TopRight, 14, 0)]
    [InlineData(Spot.Left, 0, 2)]
    [InlineData(Spot.Center, 7, 2)]
    [InlineData(Spot.Right, 14, 2)]
    [InlineData(Spot.BottomLeft, 0, 4)]
    [InlineData(Spot.Bottom, 7, 4)]
    [InlineData(Spot.BottomRight, 14, 4)]
    public void Every_place_is_where_its_name_says(Spot spot, int column, int row)
    {
        string[] rows = Shown.Text(new Overlay(Text).Show("##", spot)).Split('\n');
        int at = Array.FindIndex(rows, r => r.Contains("##"));
        // A part keeps some distance from the edge, so its shadow has room.
        Assert.InRange(at, row - 1, row + 1);
        Assert.InRange(rows[at].IndexOf("##", StringComparison.Ordinal), column - 2, column + 2);
        Assert.All(rows, r => Assert.Equal(16, r.Length));
    }

    [Fact]
    public void Half_of_a_wide_character_becomes_a_space()
    {
        // The box begins and ends in the middle of a character. What is left of the row stays in its column.
        Shown.Is("""
            語語語語語語
            語 ╭───╮語語
            語 │ x │語語
            語 ╰───╯語語
            語語語語語語
            """, new Overlay(string.Join('\n', Enumerable.Repeat("語語語語語語", 5))).Show(new Pane("x")));
        Shown.Is("""
            語語語語語語語
            語語╭───╮ 語語
            語語│ x │ 語語
            語語╰───╯ 語語
            語語語語語語語
            """, new Overlay(string.Join('\n', Enumerable.Repeat("語語語語語語語", 5))).Show(new Pane("x")));
    }

    [Theory]
    [InlineData("👩‍💻👩‍💻👩‍💻👩‍💻👩‍💻")]
    [InlineData("a語a語a語a語a語a")]
    [InlineData("ＡＢＣＤＥＦ")]
    public void A_cut_picture_never_has_half_a_character(string row)
    {
        string below = string.Join('\n', Enumerable.Repeat(row, 6));
        foreach (Spot spot in Enum.GetValues<Spot>())
        {
            foreach (OverlayStyle style in OverlayStyles.All)
            {
                for (int width = 1; width <= 14; width++)
                {
                    var part = new Overlay(below).Show("xyz", spot).Style(style);
                    int height = part.Measure(width).Height;
                    var buffer = ScreenBuffer.Create(width + 2, height + 1);
                    part.RenderComponent(buffer, 1, 0, width, height);
                    for (int y = 0; y < buffer.Height; y++)
                    {
                        for (int x = 0; x < buffer.Width; x++)
                        {
                            Cell cell = buffer.ReadCell(x, y);
                            if (cell.IsContinuation) Assert.True(x > 0 && !buffer.ReadCell(x - 1, y).IsEmpty, $"half a character at {x},{y}, {spot}, width {width}");
                            Assert.True((x > 0 && x <= width) || cell.IsEmpty, $"outside at {x},{y}, {spot}, width {width}");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void A_part_that_is_larger_makes_room_for_itself()
    {
        Shown.Is("""
            a
              ╭───────╮
              │ one   │
              │ two   │
              │ three │
              ╰───────╯

            """, new Overlay("a").Show(new Pane("one\ntwo\nthree")));
        Assert.Contains("a long", Shown.Text(new Overlay("a").Show("a long sentence that has more columns than the window"), 12));
    }

    [Fact]
    public void Several_parts_lie_on_each_other_and_the_last_one_is_on_top()
    {
        var parts = new Overlay(Text).Show("1111").Show("22");
        Assert.Contains("1221", Shown.Text(parts));
        Assert.True(parts.IsCovered);
        parts.Hide();
        Assert.Contains("1111", Shown.Text(parts));
        parts.Hide().Hide();
        Assert.False(parts.IsCovered);
        Assert.Equal(string.Join('\n', Letters), Shown.Text(parts));
    }

    [Fact]
    public void Dim_makes_only_the_part_below_quiet()
    {
        var plain = Buffer(new Overlay(Text).Show("##"));
        var dim = Buffer(new Overlay(Text).Show("##").Dim());
        Assert.NotEqual(plain.ReadCell(0, 0).Style.Foreground, dim.ReadCell(0, 0).Style.Foreground);
        Assert.Equal(plain.ReadCell(7, 2).Style, dim.ReadCell(7, 2).Style);

        static ScreenBuffer Buffer(UiComponent part)
        {
            var buffer = ScreenBuffer.Create(16, 5);
            part.RenderComponent(buffer, 0, 0, 16, 5);
            return buffer;
        }
    }

    /// <summary>A marked row or the cells of a heatmap would else be the brightest things on the page.</summary>
    [Fact]
    public void Dim_makes_what_is_painted_quiet_too()
    {
        UiColor paper = UiColor.Rgb(10, 20, 60);
        foreach (bool hasPaper in (bool[])[false, true])
        {
            UiComponent page = new Stack("", UI.Markup("<on #fac828>a</>"), UI.Markup("<#fac828>█</>"));
            if (hasPaper) page = new Place(page).Height(5).Fill(paper);
            var buffer = ScreenBuffer.Create(16, 5);
            new Overlay(page).Show("##").Dim().RenderComponent(buffer, 0, 0, 16, 5);
            UiColor quiet = buffer.ReadCell(0, 1).Style.Background;
            Assert.Equal(quiet, buffer.ReadCell(0, 2).Style.Foreground);
            Assert.True(quiet.G < 90, $"{quiet}");
            Assert.Equal(hasPaper ? paper : UiColor.None, buffer.ReadCell(9, 4).Style.Background); // the page itself keeps its color
        }
    }

    [Fact]
    public void It_fills_a_full_screen_and_stands_in_other_components()
    {
        Recording window = UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Show(new Overlay(new Pane("below").Expand()).Show(new Pane("box")));
            screen.ReadKey();
        }), keys => keys.Enter(), 21, 9).FullScreen!;
        Assert.Equal("""
            ╭───────────────────╮
            │ below             │
            │                   │
            │      ╭─────╮      │
            │      │ box │      │
            │      ╰─────╯      │
            │                   │
            │                   │
            ╰───────────────────╯
            """, window.Text);
        Assert.Contains("│ ab##ef", Shown.Text(new Pane(new Overlay("abcdef").Show("##"))));
    }

    [Fact]
    public void Every_look_is_different() =>
        Shown.Presets<OverlayStyle>(typeof(OverlayStyles), style => new Overlay(Text).Show(new Pane("x")).Style(style));

    [Fact]
    public void Wrong_values_say_what_is_wrong()
    {
        Assert.Throws<ArgumentNullException>(() => new Overlay(null!));
        Assert.Throws<ArgumentNullException>(() => new Overlay("a").Show(null!));
        Assert.Throws<ArgumentNullException>(() => new Overlay("a").Style(null!));
    }
}
