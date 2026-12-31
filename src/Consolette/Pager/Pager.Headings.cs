namespace Consolette;

// The headings of a Markdown text: ] and [ go to the next and the last one, o shows all of them as a list that filters while typing.
public sealed partial class Pager
{
    private UiComponent? _outline; // the list, while it is open

    private IReadOnlyList<MarkdownPlace> Headings => (_content as Markdown)?.Headings ?? [];

    /// <summary>A title above the text moves the headings down.</summary>
    private int RowOf(MarkdownPlace heading) => heading.Row + Math.Max(0, (_text?.Rows.Count ?? 0) - ((Markdown)_content).DrawnRows);

    private bool ToHeading(char key)
    {
        IReadOnlyList<MarkdownPlace> headings = Headings;
        if (key == 'o')
        {
            _outline = _content.HeadingList(headings.LastOrDefault(heading => RowOf(heading) <= _top, headings[0]), heading =>
            {
                _top = RowOf(heading);
                _outline = null;
            });
            return true;
        }

        IEnumerable<int> rows = headings.Select(RowOf);
        _top = key == ']' ? rows.FirstOrDefault(row => row > _top, _top) : rows.LastOrDefault(row => row < _top, 0);
        return true;
    }

    private bool ChooseHeading(ConsoleKeyInfo key)
    {
        if (!((IKeyTaker)_outline!).TakeKey(key) && key.Key == ConsoleKey.Escape) _outline = null;
        return true;
    }

    private List<Row> Outline(int width, int height)
    {
        List<Row> rows = _outline!.Fill(width, height);
        if (rows.Count > height) rows.RemoveRange(height, rows.Count - height);
        while (rows.Count < height) rows.Add([]);
        return rows;
    }
}
