namespace Consolette;

// The headings of a Markdown text: ] and [ go to the next and the last one, o shows all of them as a list that filters while typing.
public sealed partial class Pager
{
    private UiComponent? _outline; // the list, while it is open
    private int _heading = -1;     // the one where the user has gone to, as long as no other key scrolls

    private IReadOnlyList<MarkdownPlace> Headings => (_content as Markdown)?.Headings ?? [];

    /// <summary>A title above the text moves the headings down.</summary>
    private int RowOf(MarkdownPlace heading) => heading.Row + Math.Max(0, (_text?.Rows.Count ?? 0) - ((Markdown)_content).DrawnRows);

    private bool ToHeading(char key)
    {
        IReadOnlyList<MarkdownPlace> headings = Headings;
        if (key == 'o')
        {
            _outline = _content.HeadingList(this, headings.LastOrDefault(heading => RowOf(heading) <= _top, headings[0]), heading =>
            {
                GoToHeading(RowOf(heading));
                _outline = null;
            });
            return true;
        }

        // A text that is only heard can stand on one page. There the headings are a way through it as well.
        int from = _heading >= 0 && UI.Plain ? _heading : _top;
        IEnumerable<int> rows = headings.Select(RowOf);
        GoToHeading(key == ']' ? rows.FirstOrDefault(row => row > from, from) : rows.LastOrDefault(row => row < from, 0));
        return true;
    }

    private void GoToHeading(int row) => (_top, _heading, _isReached) = (row, row, true);

    private bool? ChooseHeading(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Tab) return null; // it goes to the next part of the window
        if (!((IKeyTaker)_outline!).TakeKey(key) && key.Key == ConsoleKey.Escape) _outline = null;
        return true;
    }

    // The window does not hear of the list, or Tab would go to it and take the keys away from the text.
    private List<Row> Outline(int width, int height, UiTheme theme)
    {
        List<Row> rows = ((IQuestion)_outline!).Inside(width, height, theme);
        if (rows.Count > height) rows.RemoveRange(height, rows.Count - height);
        while (rows.Count < height) rows.Add([]);
        return rows;
    }
}
