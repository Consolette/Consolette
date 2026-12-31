namespace Consolette.Tests;

public class DiffViewTests
{
    private const string Before = "a\nb\nc\nd\nprice = 10\nf\ng\nh\ni\nj";
    private const string After = "a\nb\nc\nd\nprice = 12\nf\ng\nh\ni\nj";

    [Fact]
    public void Shows_the_change_with_three_lines_around_it() => Shown.Is("""
        config  +1 -1
        1   a
        2   b
        3   c
        4   d
        5 - price = 10
        5 + price = 12
        6   f
        7   g
        8   h
          … 2 lines
        """, DiffView.Of(Before, After).Title("config"));

    [Fact]
    public void Context_says_how_many_lines_stay()
    {
        Shown.Is("""
              … 4 lines
            5 - price = 10
            5 + price = 12
              … 5 lines
            """, DiffView.Of(Before, After).Context(0));
        Assert.Equal(11, DiffView.Of(Before, After).Full().Measure(60).Height);
    }

    [Fact]
    public void Side_by_side_needs_room()
    {
        DiffView view = DiffView.Of("one\ntwo", "one\n2").Style(DiffStyles.SideBySide);
        Shown.Is("""
            1   one                  │ 1   one
            2 - two                  │ 2 + 2
            """, view, 80);
        Shown.Is("""
            1 │   one
            2 │ - two
            2 │ + 2
            """, view, 30);
    }

    [Fact]
    public void Words_of_a_sentence_stand_in_one_line() => Shown.Is("1  It starts at [-four-]{+five+}.", DiffView.Of("It starts at four.", "It starts at five.").Style(DiffStyles.Words));

    [Fact]
    public void Only_the_changed_word_is_marked()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        DiffView view = DiffView.Of("price = 10", "price = 12").Style(DiffStyles.Signs);
        var buffer = Rendering.ScreenBuffer.Create(30, 2);
        view.RenderComponent(buffer, 0, 0, 30, 2);
        Assert.Equal(default, buffer.ReadCell(2, 0).Style.Background);
        Assert.NotEqual(default, buffer.ReadCell(10, 0).Style.Background);
        Assert.NotEqual(buffer.ReadCell(10, 0).Style.Background, buffer.ReadCell(10, 1).Style.Background);
    }

    [Theory]
    [InlineData("a\nb", "a\nb", "No changes")]
    [InlineData("", "", "No changes")]
    [InlineData("a\r\nb", "a\nb", "Only the line ends are different.")]
    public void Without_changes_it_says_so(string before, string after, string expected) => Shown.Is(expected, DiffView.Of(before, after));

    [Fact]
    public void One_side_can_be_empty()
    {
        Shown.Is("1 + a\n2 + b", DiffView.Of("", "a\nb"));
        Shown.Is("1 - a\n2 - b", DiffView.Of("a\nb", ""));
    }

    [Fact]
    public void Reads_a_patch_with_two_files() => Shown.Is("""
        src/Cart.cs
           … 10 lines  Total
        11   {
        12 -     return 1;
        12 +     // tax
        13 +     return 2;
        14   }

        old.txt (deleted)
         1 - bye
        """, DiffView.FromPatch("""
        diff --git a/src/Cart.cs b/src/Cart.cs
        index 1..2 100644
        --- a/src/Cart.cs
        +++ b/src/Cart.cs
        @@ -11,3 +11,4 @@ Total
         {
        -    return 1;
        +    // tax
        +    return 2;
         }
        --- a/old.txt
        +++ /dev/null
        @@ -1 +0,0 @@
        -bye
        \ No newline at end of file
        """));

    [Fact]
    public void Lines_that_look_like_a_header_are_text_inside_of_a_part()
    {
        DiffView view = DiffView.FromPatch("--- a/x.sql\n+++ b/x.sql\n@@ -1,2 +1,1 @@\n--- old comment\n select 1");
        Assert.Equal((0, 1), (view.Added, view.Removed));
        Assert.Contains("- -- old comment", Shown.Text(view));
    }

    /// <summary>The background of a changed line went as far as the longest head, and the window then cut every changed line with three dots.</summary>
    [Fact]
    public void A_long_head_cuts_only_itself()
    {
        const string Patch = "--- a/Cart.cs\n+++ b/Cart.cs\n@@ -7,3 +7,3 @@ public sealed class Cart(Database database)\n {\n-    Count = 1;\n+    Count = 2;\n }";
        foreach (DiffView view in new[] { DiffView.FromPatch(Patch).Language("Cart.cs"), DiffView.FromPatch(Patch).Style(DiffStyles.Unified) })
        {
            Shown.Is("""
                Cart.cs
                  … 6 lines  public sealed class…
                7   {
                8 -     Count = 1;
                8 +     Count = 2;
                9   }
                """, view, 34);
        }

        string wide = DiffView.FromPatch(Patch).Language("Cart.cs").ToAnsi(34); // the background still goes on to the end of the window
        Assert.Contains(new string(' ', 34 - "8 -     Count = 1;".Length), wide);
    }

    [Fact]
    public void A_text_that_is_no_patch_has_no_changes() => Shown.Is("No changes", DiffView.FromPatch("hello\nworld"));

    [Fact]
    public void Every_look_is_different() => Shown.Presets<DiffStyle>(typeof(DiffStyles), style => DiffView.Of("one two\nx", "one 2\nx").Style(style));
}
