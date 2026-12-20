
namespace Consolette;

/// <summary>A piece of text in one style, on one row.</summary>
internal readonly record struct TextSegment(string Text, UiStyle Style);

/// <summary>
/// The one place that breaks text into rows. <c>UI.Line</c>, <c>Pane</c> and <c>Confirm</c> use it
/// for measuring and for drawing, so the two can never disagree.
/// </summary>
internal static class TextLayout
{
    /// <summary>
    /// Breaks the runs into rows of at most <paramref name="width"/> columns. Rows break between words;
    /// a word that is wider than a row is broken inside. Runs that touch without a space are one word.
    /// "\n" starts a new row, and spaces at the start of a line stay.
    /// </summary>
    public static List<List<TextSegment>> Wrap(IEnumerable<TextSegment> runs, int width)
    {
        var breaker = new TextBreaker(Math.Max(1, width));
        foreach (TextSegment run in runs) breaker.Add(run);
        return breaker.Finish();
    }

    /// <summary>The columns of a row.</summary>
    public static int WidthOf(List<TextSegment> row)
    {
        int width = 0;
        foreach (TextSegment part in row) width += CharacterWidth.Width(part.Text);
        return width;
    }

    /// <summary>The size of wrapped rows.</summary>
    public static (int Width, int Height) SizeOf(List<List<TextSegment>> rows) => (rows.Max(WidthOf), rows.Count);

    /// <summary>Draws wrapped rows, at most <paramref name="height"/> of them, and returns the rows used.</summary>
    public static int Draw(Rendering.ScreenBuffer buffer, int x, int y, List<List<TextSegment>> rows, int height)
    {
        int used = Math.Max(0, Math.Min(rows.Count, height));
        for (int i = 0; i < used; i++)
        {
            int column = x;
            foreach (TextSegment segment in rows[i])
            {
                buffer.WriteText(column, y + i, segment.Text, segment.Style);
                column += CharacterWidth.Width(segment.Text);
            }
        }

        return used;
    }
}
