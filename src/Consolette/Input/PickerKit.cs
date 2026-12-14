namespace Consolette;

// What the pickers share: where a picture stands below the question.
public abstract partial class Prompt<TSelf, TResult>
{
    /// <summary>The columns before a picture, so that it starts below the first letter of the question. 0 in a frame, in a form and in a narrow window.</summary>
    private protected int Indent(int room, int needed) =>
        IsBare || InForm || room < needed + 2 || Look.Mark.Length == 0 || Look.Frame is not null || Look.Side is not null || Look.Line is not null || Look.Pointer is not null || Look.Filled
            ? 0 : CharacterWidth.Width(Look.Mark) + 1;

    private protected static List<Row> Moved(List<Row> rows, int columns) =>
        columns == 0 ? rows : [.. rows.Select(row => row.Count == 0 ? row : RowKit.Of(RowKit.Space(columns), default).Put(row))];

    /// <summary>A picture that starts below the first letter of the question, or without the indent when there is no room for it.</summary>
    private protected List<Row>? Below(int room, Func<int, List<Row>?> draw)
    {
        int indent = Indent(room, 1);
        return indent > 0 && draw(room - indent) is { } picture ? Moved(picture, indent) : draw(room);
    }
}
