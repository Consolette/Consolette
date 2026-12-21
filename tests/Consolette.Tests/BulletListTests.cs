namespace Consolette.Tests;

public sealed class BulletListTests
{
    private static BulletList Nested() => new BulletList()
        .Add("Fruit", fruit => fruit.Add("Apple").Add("Pear", pear => pear.Add("Conference")))
        .Add("Tea", done: true)
        .Add("Bread");

    [Fact]
    public void Every_level_has_its_mark() => Shown.Is("""
        • Fruit
          ◦ Apple
          ◦ Pear
            ▪ Conference
        ✓ Tea
        • Bread
        """, Nested());

    [Fact]
    public void Numbers_keep_their_check_marks_and_stand_on_the_right_side()
    {
        Shown.Is("""
            1. Fruit
               a. Apple
               b. Pear
                  i. Conference
            2. ✓ Tea
            3. Bread
            """, Nested().Style(BulletListStyles.Numbers));
        string shown = Shown.Text(new BulletList("a", "b", "c").Style(BulletListStyles.Numbers).Start(8));
        Assert.Equal(" 8. a\n 9. b\n10. c", shown);
    }

    [Fact]
    public void An_outline_has_the_numbers_of_all_levels() => Shown.Is("""
        1 Fruit
          1.1 Apple
          1.2 Pear
              1.2.1 Conference
        2 ✓ Tea
        3 Bread
        """, Nested().Style(BulletListStyles.Outline));

    [Fact]
    public void Lines_end_at_the_last_item() => Shown.Is("""
        ├ Fruit
        │ ├ Apple
        │ ╰ Pear
        │   ╰ Conference
        ├ ✓ Tea
        ╰ Bread
        """, Nested().Style(BulletListStyles.Lines));

    [Fact]
    public void Ascii_is_the_way_of_Markdown() => Shown.Is("""
        - Fruit
          * Apple
          * Pear
            + Conference
        - [x] Tea
        - Bread
        """, Nested().Style(BulletListStyles.Ascii));

    [Theory]
    [InlineData("a)", 1, "a)")]
    [InlineData("A.", 26, "Z.")]
    [InlineData("a", 28, "ab")]
    [InlineData("I.", 1994, "MCMXCIV.")]
    [InlineData("(i)", 4, "(iv)")]
    [InlineData("I.", 4000, "4000.")]
    [InlineData("a.", 0, "0.")]
    [InlineData("Step 1:", 12, "Step 12:")]
    [InlineData("#1", 3, "#3")]
    [InlineData("Tea", 3, "Tea")]
    [InlineData("", 3, "")]
    public void A_mark_counts(string mark, int number, string expected) => Shown.Is((expected + " x").Trim(), new BulletList("x").Marks(mark).Start(number));

    [Fact]
    public void A_list_in_a_list_can_have_its_own_look() => Shown.Is("""
        • Steps
          1) Open
          2) Close
        • End
        """, new BulletList().Add("Steps", steps => steps.Add("Open").Add("Close").Marks("•", "1)")).Add("End"));

    [Fact]
    public void Long_texts_and_components_stay_behind_the_mark()
    {
        Shown.Is("""
            • A text with
              more words
            • ╭───────╮
              │ inside │
              ╰───────╯
            """.Replace("───────", "────────"), new BulletList("A text with more words", new Pane("inside")), 14);
        Shown.Is("Day 1: Go\n\nDay 2: Rest", new BulletList("Go", "Rest").Mark(day => $"Day {day}:").Gap());
    }

    [Fact]
    public void From_takes_any_value_and_the_items_below()
    {
        Shown.Is("• 1.5\n• 20", BulletList.From([1.5, 20]));
        var folders = new Dictionary<string, string[]> { ["src"] = ["a.cs", "lib"], ["lib"] = ["src"] };
        Shown.Is("""
            • SRC
              ◦ A.CS
              ◦ LIB
                ▪ ↺ SRC
            """, BulletList.From(["src"], x => x.ToUpperInvariant(), x => folders.GetValueOrDefault(x))); // never without an end
        Shown.Is("✓ 2\n○ 3", BulletList.From([2, 3], done: x => x % 2 == 0));
        Shown.Is("• 2 of 5", BulletList.From([2], x => UI.Line($"{x}").Muted(" of 5")));
    }

    [Fact]
    public void A_list_without_items_says_so()
    {
        Shown.Is("(no data)", new BulletList());
        Shown.Is("• Fruit", new BulletList().Add("Fruit", _ => { }));
        Shown.Is("•", new BulletList(""));
    }

    [Fact]
    public void One_line_of_code_prints_a_list()
    {
        Assert.Equal("• Milk\n• Bread\n", UI.Capture(() => UI.List("Milk", "Bread")));
        Assert.Equal("• 1 kg\n• 2 kg\n", UI.Capture(() => UI.List([1, 2], x => $"{x} kg")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(11)]
    [InlineData(200)]
    public void It_fits_every_width(int width)
    {
        foreach (BulletListStyle style in BulletListStyles.All)
        {
            BulletList list = Nested().Add("語語 👩‍💻 and a verylongwordthatdoesnotfit", inside => inside.Add("語", done: false)).Style(style);
            Assert.All(Shown.Text(list, width).Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, $"{width}: {row}"));
        }
    }

    [Fact]
    public void Plain_words_have_dashes_and_numbers()
    {
        UI.Plain = true;
        try
        {
            Assert.Equal("- Fruit\n  - Apple\n  - Pear\n    - Conference\n- [x] Tea\n- Bread", Nested().Style(BulletListStyles.Lines).ToText());
            Assert.StartsWith("1. Fruit\n   a. Apple", Nested().Style(BulletListStyles.Numbers).ToText());
            Assert.Contains("[x] Tea\n[ ] Bread", Nested().Style(BulletListStyles.Checks).ToText());
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<BulletListStyle>(typeof(BulletListStyles), style => Nested().Style(style));
}
