namespace Consolette;

/// <summary>A heading and the row where it stands in the last picture.</summary>
internal readonly record struct MarkdownPlace(int Row, int Level, string Text);

public sealed partial class Markdown
{
    /// <summary>The headings of the last picture. A <see cref="Pager"/> goes from one to the next.</summary>
    internal IReadOnlyList<MarkdownPlace> Headings { get; private set; } = [];

    /// <summary>The number of rows of the last picture. A title above the text is not in it.</summary>
    internal int DrawnRows { get; private set; }

    internal override UiComponent HeadingList(IKeyTaker owner, MarkdownPlace here, Action<MarkdownPlace> onAnswer)
    {
        int top = Headings.Min(heading => heading.Level);
        return new Select<MarkdownPlace> { Owner = owner }.Items(Headings, heading => RowKit.Space(2 * (heading.Level - top)) + heading.Text)
            .Default(here).ShowKeys(false).OnAnswer(onAnswer);
    }

    // The lines of the drawing go away, so the headings stand further up.
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        List<Row> rows = Layout(width, theme), said = Of(0, rows.Count);
        int from = 0, at = 0;
        Headings = [.. Headings.Select(heading =>
        {
            at += Of(from, heading.Row + 1).Count - 1;
            from = heading.Row;
            return heading with { Row = at };
        })];
        DrawnRows = said.Count;
        return said;

        List<Row> Of(int first, int end) => PlainRows.Within(PlainRows.Of(rows.GetRange(first, end - first)), width);
    }

    private void Keep(List<MarkdownPlace> headings, int rows, Row title, bool framed)
    {
        // The first heading can stand in the line of the frame. Everything else begins one row below it.
        int above = framed || (title.Count > 0 && _style.Frame is not null) ? 1 : 0;
        Headings = above == 0 ? headings : [.. headings.Select(heading => heading with { Row = heading.Row + above })];
        DrawnRows = rows + (framed ? 2 : above);
    }
}
