using Xunit;

namespace Consolette.Tests;

/// <summary>Some stars for an opinion.</summary>
public sealed class RatingTests
{
    private static Rating Stars(IInputReader? reader = null) => new Rating("How was it?", reader).Words("bad", "poor", "okay", "good", "great");

    [Fact]
    public void Stars_have_a_word()
    {
        Shown.Is("""
            ? How was it?  ★ ★ ★ ★ ☆  good
              ←→ choose   Enter take   1-5 type
            """, Stars().Type("4"));
        Assert.Equal("✓ How was it?  ★ ★ ★ ★ ☆  good", Stars().Type("4").Press(ConsoleKey.Enter).ToText().TrimEnd());
    }

    [Fact]
    public void Keys_choose_the_stars()
    {
        Rating stars = Stars();
        Assert.Equal(0, stars.Value);
        Assert.Equal(1, stars.Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(1, stars.Press(ConsoleKey.LeftArrow).Value); // not back to nothing
        Assert.Equal(5, stars.Press(ConsoleKey.End).Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(1, stars.Press(ConsoleKey.Home).Value);
        Assert.Equal(3, stars.Type("3").Value);
        Assert.Equal(3, stars.Type("9").Value); // there are only five
        Assert.Equal(0, stars.Reset().Value);
    }

    [Fact]
    public void Nobody_gives_stars_by_accident()
    {
        Rating stars = Stars().Press(ConsoleKey.Enter);
        Assert.False(stars.IsAnswered);
        Assert.Contains("✗ Please choose 1 to 5", stars.ToText());
        Assert.DoesNotContain("✗", stars.Type("2").ToText());
        Assert.Equal(0, Stars().Optional().Press(ConsoleKey.Enter).Answer);
        Assert.Equal(0, Stars().Optional().Type("3").Press(ConsoleKey.Home).Press(ConsoleKey.LeftArrow).Type("0").Press(ConsoleKey.Enter).Answer);
    }

    [Fact]
    public void Ten_points_are_typed_with_two_digits()
    {
        Rating points = new Rating("Points").Max(10);
        Assert.Equal(1, points.Type("1").Value);
        Assert.Equal(10, points.Type("0").Value);
        Assert.Equal(7, points.Type("7").Value);
        Assert.Equal(10, new Rating("Points").Max(10).Default(50).Value);
    }

    [Fact]
    public void The_most_points_can_come_after_the_default()
    {
        Rating points = new Rating("Points").Default(8);
        Assert.Equal(5, points.Value);
        Assert.Equal(3, points.Max(3).Value);
        Assert.Equal(8, points.Max(10).Value); // nothing is taken away for good
        Assert.Equal(9, points.Press(ConsoleKey.RightArrow).Value);
        Assert.Equal(8, points.Reset().Value);
    }

    /// <summary>A form takes the value of the object first, and what the program sets comes after it.</summary>
    [Fact]
    public void A_form_does_not_take_points_away()
    {
        var visit = new Visit { Town = "Leeds", Points = 8 };
        UI.Test(() => new Form<Visit>(visit).Text(v => v.Town).Rating(v => v.Points, x => x.Max(10)).Ask(), keys => keys.See("★ ★ ★ ★ ★ ★ ★ ★ ☆ ☆").Enter().Enter());
        Assert.Equal(8, visit.Points);
    }

    private sealed class Visit
    {
        public string Town { get; set; } = string.Empty;

        public int Points { get; set; }
    }

    [Fact]
    public void There_are_different_looks_and_every_size_works()
    {
        Shown.Presets<RatingStyle>(typeof(RatingStyles), style => Stars().Default(4).Style(style));
        foreach (RatingStyle style in RatingStyles.All)
        {
            // Every number of points looks different without colors.
            Assert.Equal(6, Enumerable.Range(0, 6).Select(points => new Rating("A").Default(points).Style(style).ToText()).Distinct().Count());
            foreach (int most in new[] { 1, 5, 10, 100 })
            {
                for (int width = 1; width <= 70; width += 3)
                {
                    for (int height = 1; height <= 8; height++) Assert.NotEmpty(DatePickerTests.Low(new Rating("How was it?").Max(most).Default(most).Style(style), width, height));
                }
            }
        }
    }

    [Fact]
    public void It_asks_with_keys_and_in_a_pipe()
    {
        string log = PromptTests.Recorded(() => Assert.Equal(5, Stars(PromptTests.Keys("5\r")).Ask()));
        Assert.Equal("✓ How was it?  ★ ★ ★ ★ ★  great\n", log);
        PipeTests.With("3\ngreat\n\n", () =>
        {
            Assert.Equal(3, Stars().Ask());
            Assert.Equal(5, Stars().Ask());
            Assert.Equal(2, Stars().Default(2).Ask());
        });
        foreach (string wrong in new[] { "6\n", "nice\n", "0\n" }) PipeTests.With(wrong, () => Assert.Throws<InvalidOperationException>(() => Stars().Ask()));
        UI.Test(() => Assert.Equal(4, UI.Rate("How was it?")), keys => keys.See("☆ ☆ ☆ ☆ ☆").Type("4").Enter()).Contains("★ ★ ★ ★ ☆");
    }
}
