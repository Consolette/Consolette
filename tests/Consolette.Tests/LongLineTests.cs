using System.Text;
using Xunit;

namespace Consolette.Tests;

/// <summary>Code with one very long line, such as a file that a program has made small.</summary>
public class LongLineTests
{
    private static readonly string Long = "[" + string.Join(",", Enumerable.Range(0, 30_000)) + "]";

    [Fact]
    public void A_long_line_of_code_is_broken_fast()
    {
        string text = string.Empty;
        Speed.AssertFast(1000, () => text = new CodeBlock(Long, "json").Style(CodeStyles.Plain).ToText(80));
        string all = string.Concat(text.Split('\n').Select(row => row.Replace("↪", "", StringComparison.Ordinal).Trim()));
        Assert.Contains(Long, all, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_line_that_has_changed_is_shown_fast() => Speed.AssertFast(2000, () => DiffView.Of(Long, Long + "x").Language("json").ToText(80));

    [Fact]
    public void Pieces_of_a_row_are_the_same_as_the_row()
    {
        var random = new Random(5);
        string[] signs = ["a", " ", "語", "👩‍👩‍👧", "é", "-", "é", ","];
        for (int round = 0; round < 300; round++)
        {
            var row = new List<TextSegment>();
            for (int i = random.Next(1, 6); i > 0; i--)
                row.Add(new(string.Concat(Enumerable.Range(0, random.Next(0, 9)).Select(_ => signs[random.Next(signs.Length)])), UiStyle.Plain.Color(UiColor.Rgb((byte)i, 0, 0))));
            string text = string.Concat(row.Select(part => part.Text));
            int width = random.Next(2, 12), total = CharacterWidth.Width(text);
            var cutter = new RowCutter(row);
            var all = new StringBuilder();
            for (int from = 0; from < total;)
            {
                List<TextSegment> part = cutter.Take(from, from + width);
                Assert.Equal(row.Take(from, from + width), part);
                int columns = part.Sum(one => CharacterWidth.Width(one.Text));
                Assert.InRange(columns, width - 1 < total - from ? width - 1 : total - from, width);
                foreach (var one in part) all.Append(one.Text);
                from += columns;
            }

            Assert.Equal(text, all.ToString());
        }
    }
}
