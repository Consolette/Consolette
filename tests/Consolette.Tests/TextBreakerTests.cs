namespace Consolette.Tests;

/// <summary>Breaking text into rows with places in the text instead of a string for every word.</summary>
public class TextBreakerTests
{
    private static readonly UiStyle Red = UiStyle.Plain.Color("#c80000");

    [Fact]
    public void A_row_in_one_style_is_one_piece()
    {
        var rows = TextLayout.Wrap([new TextSegment("one two  three four", UiStyle.Plain)], 10);
        Assert.Equal(["one two", "three four"], rows.Select(row => Assert.Single(row).Text));
    }

    [Fact]
    public void A_text_that_fits_stays_the_same_string()
    {
        const string Text = "one two three";
        Assert.Same(Text, Assert.Single(Assert.Single(TextLayout.Wrap([new TextSegment(Text, UiStyle.Plain)], 40))).Text);
    }

    [Fact]
    public void A_word_in_two_styles_stays_together()
    {
        var rows = TextLayout.Wrap([new TextSegment("ab cd", UiStyle.Plain), new TextSegment("ef gh", Red)], 6);
        Assert.Equal([["ab"], ["cd", "ef"], ["gh"]], rows.Select(row => row.Select(part => part.Text).ToArray()));
        Assert.Equal(Red, rows[1][1].Style);
    }

    [Fact]
    public void Random_texts_lose_no_word_and_no_row_is_too_wide()
    {
        var random = new Random(5);
        string[] words = ["a", "to", "word", "longer-word", "日本語", "👩‍💻", "e\u0301t\u0301", "https://example.com/a/b", "\t", "\n", "\r\n", " ", "   "];
        for (int round = 0; round < 3000; round++)
        {
            TextSegment[] runs = [.. Enumerable.Range(0, random.Next(1, 6)).Select(_ => new TextSegment(
                string.Join(random.Next(2) == 0 ? " " : "", Enumerable.Range(0, random.Next(8)).Select(_ => words[random.Next(words.Length)])), random.Next(2) == 0 ? Red : UiStyle.Plain))];
            int width = random.Next(2, 30);
            var rows = TextLayout.Wrap(runs, width);
            Assert.All(rows, row => Assert.InRange(TextLayout.WidthOf(row), 0, width));
            Assert.Equal(Letters(string.Concat(runs.Select(run => run.Text))), Letters(string.Concat(rows.SelectMany(row => row).Select(part => part.Text))));
        }

        static string Letters(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
    }
}
