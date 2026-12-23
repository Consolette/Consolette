using Xunit;

namespace Consolette.Tests;

/// <summary>Answers that come as whole lines, and pictures without colors.</summary>
public sealed class LineAnswerTests
{
    [Fact]
    public void A_name_with_a_comma_can_be_chosen()
    {
        PipeTests.With("a,b\nc, a,b\nd e,a, b,c\n", () =>
        {
            Assert.Equal(["a,b"], UI.SelectMany("X", ["a,b", "c", "d e"]));
            Assert.Equal(["a,b", "c"], UI.SelectMany("X", ["a,b", "c", "d e"]));
            Assert.Equal(["a, b", "c", "d e"], UI.SelectMany("X", ["a, b", "a", "c", "d e"]));
        });
        PipeTests.With("c,a,b\n", () => Assert.Equal(["c", "a,b", "d"], UI.Arrange("X", ["a,b", "c", "d"])));
        PipeTests.With("a,b=off,c\n", () =>
        {
            IReadOnlyDictionary<string, bool> answer = new Toggles("X").Add("a,b", true).Add("c").Ask();
            Assert.False(answer["a,b"]);
            Assert.True(answer["c"]);
        });
        PipeTests.With("a,b\n", () => Assert.Equal(["a,b"], new MultiDataGrid<string>(["a,b", "c"]).Title("X").Column("Name", x => x).Ask()));
    }

    [Fact]
    public void The_longest_name_wins()
    {
        PipeTests.With("a,b,c\n", () => Assert.Equal(["a,b,c"], UI.SelectMany("X", ["a", "b", "a,b", "a,b,c"])));
        PipeTests.With("a,b,d\n", () => Assert.Equal(["a,b", "d"], UI.SelectMany("X", ["a", "b", "a,b", "a,b,c", "d"])));
    }

    [Fact]
    public void Without_colors_a_suggestion_does_not_look_like_typed_text()
    {
        string Picture(TextBox box, bool plain) => PlainText.Draw(plain, () => string.Join("\n", ((IQuestion)box).Picture(80, 10, string.Empty, -1).Select(row => string.Concat(row.Select(part => part.Text)))), asked: true);
        Assert.Contains("alphabet", Picture(new TextBox("Name").Suggest("alphabet").Type("al"), plain: false));
        Assert.Equal("? Name  al", Picture(new TextBox("Name").Suggest("alphabet").Type("al"), plain: true).TrimEnd());
        Assert.Equal("? Name  (Ann)", Picture(new TextBox("Name").Placeholder("Ann"), plain: true).TrimEnd());
        Assert.Equal("? Name  Ann", Picture(new TextBox("Name").Placeholder("Ann"), plain: false).TrimEnd());
    }
}
