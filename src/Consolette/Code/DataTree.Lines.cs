namespace Consolette;

// One line at a time, for a window in which every group can be opened and closed. The lines look the same as the printed ones. What stands in
// front of them, the lines of the levels and the sign of a group, belongs to the window.
internal sealed partial class DataRows
{
    /// <summary>A node: a value, a closed group, or the head of an open one whose values stand in lines of their own.</summary>
    /// <param name="node">The node.</param>
    /// <param name="shape">How the data is written down.</param>
    /// <param name="isOpen">True when the values stand below it.</param>
    /// <param name="isLast">True when no other one of the same group follows.</param>
    /// <param name="column">The column of the values in this group, see <see cref="ColumnIn"/>.</param>
    public List<Row> Line(DataNode node, DataShape shape, bool isOpen, bool isLast, int column)
    {
        bool top = node.Above is null;
        if (top && node.Children is { Count: 0 } && !node.Folded && !node.Endless && !json) _rows.Add(Empty(node));
        else if (shape == DataShape.Braces) InBraces(node, isOpen, top || isLast, top);
        else if (shape == DataShape.Paths) Long([], RowKit.Of(PathTo(node), theme.MutedStyle).Put(node.Step, _paint[CodePart.Property]).Put(top ? string.Empty : " = ", _paint[CodePart.Sign]).Put(Inline(node, Endless)!));
        else if (top) Add([], [], node.Children is { Count: > 0 } || node.Folded ? Label(node, node.IsList || node.Folded) : Inline(node, Endless)!);
        else if (shape == DataShape.Outline) InOutline(node, isOpen, column);
        else InTree(node, isOpen, column);
        return _rows;
    }

    /// <summary>Room for everything: what stands in one line was measured before.</summary>
    private const int Endless = 1_000_000;

    /// <summary>"Order  no values".</summary>
    public Row Empty(DataNode node) => Part(node.Type, CodePart.Type).Put("  " + (node.IsList ? Said("no items") : Said("no values")), theme.MutedStyle);

    /// <summary>The line for what was left out of a group.</summary>
    public Row MoreOf(DataNode node, DataShape shape) => shape == DataShape.Paths && node.Above is not null ? RowKit.Of(node.Path + " ", theme.MutedStyle).Put(More(node)) : More(node);

    /// <summary>The last line of a group with braces.</summary>
    public Row EndOf(DataNode node, bool isLast) => Part(node.IsList ? "]" : "}", CodePart.Sign).Put(json && !isLast ? "," : string.Empty, _paint[CodePart.Sign]);

    /// <summary>The column where the values of a group stand.</summary>
    public int ColumnIn(DataNode group) => Column(group, 0);

    /// <summary>
    /// True when an open group stands in one line here. A closed group or something that was left out needs a line of its own, or nobody could
    /// open it.
    /// </summary>
    public bool FitsInLine(DataNode node, DataShape shape, bool isLast, int column)
    {
        if (shape == DataShape.Paths || node.Children is not { Count: > 0 }) return false;
        int before = shape == DataShape.Braces ? node.Above is null ? 0 : InlineName(node).Columns() + (json && !isLast ? 1 : 0)
            : node.Above is null ? width : shape == DataShape.Outline && node.IsItem ? 2 : Behind(node, column);
        return Inline(node, width - before) is not null && !HidesSomething(node);
    }

    private static bool HidesSomething(DataNode node)
    {
        if (node.Endless || node.Children is { } children && node.Count > children.Count) return true;
        foreach (DataNode child in node.Children ?? [])
        {
            if (child.Folded || HidesSomething(child)) return true;
        }

        return false;
    }

    private void InBraces(DataNode node, bool isOpen, bool isLast, bool top)
    {
        Row name = top ? [] : InlineName(node), comma = json && !isLast ? Part(",", CodePart.Sign) : [];
        if (isOpen)
        {
            if (!json && node.Type.Length > 0) name.Put(node.Type + " ", _paint[CodePart.Type]);
            Long([], name.Put(node.IsList ? "[" : "{", _paint[CodePart.Sign]));
            return;
        }

        Row value = Inline(node, Endless)!.Put(comma);
        if (json || name.Columns() + value.Columns() <= width) Long([], name.Put(value));
        else Add([], name, value);
    }

    private void InTree(DataNode node, bool isOpen, int column)
    {
        Row name = Name(node);
        if (!isOpen && !node.Folded)
        {
            Add([], name, Inline(node, Endless)!, null, Behind(node, column));
            return;
        }

        Row label = node.Folded || node.IsList || node.Type != node.Name ? Label(node, node.IsList) : [];
        if (label.Count > 0) name.Put(RowKit.Space(Math.Max(2, column - name.Columns())), default).Put(label);
        _rows.Add(name.Cut(width));
    }

    private void InOutline(DataNode node, bool isOpen, int column)
    {
        Row first = node.IsItem ? RowKit.Of("• ", theme.AccentStyle.Bold(false)) : [], next = node.IsItem ? RowKit.Of("  ", default) : [], name = node.IsItem ? [] : Name(node);
        if (!isOpen && !node.Folded)
        {
            Row value = node.Part == CodePart.String && node.Children is null ? Part(Bare(node.Text), CodePart.String) : Inline(node, Endless)!;
            Add(first, name, value, next, node.IsItem ? 0 : Behind(node, column));
            return;
        }

        // An item has no name, so its line says how much is in it.
        if (node.IsItem) first.Put(Label(node, size: true));
        else first.Put(name).Put(node.Folded ? "  " : string.Empty, default).Put(node.Folded ? Label(node, size: true) : []);
        _rows.Add(first.Cut(width));
    }

    /// <summary>The way to the group of a node, with the point behind it.</summary>
    private static string PathTo(DataNode node) => node.Above is { Above: not null } above ? above.Path + DataNode.Point(node.Step) : string.Empty;

    // ------------------------------------------------------------------ in words

    /// <summary>A line for UI.Plain: "customer: closed, 3 values".</summary>
    public List<Row> InWords(DataNode node, DataShape shape, bool isOpen)
    {
        Row name = node.Above is null ? [] : shape == DataShape.Paths ? RowKit.Of(node.Path, _paint[CodePart.Property]) : Name(node);
        Row value = node.Folded ? RowKit.Of(Said("closed") + (node.Endless ? string.Empty : ", "), theme.MutedStyle).Put(SizeOf(node))
            : isOpen ? Label(node, size: true) : Inline(node, Endless)!;
        return TextLayout.Wrap(PlainLooks.Pair(name, value), width);
    }
}
