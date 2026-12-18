namespace Consolette;

public sealed partial record PaneStyle
{
    /// <summary>
    /// A frame that is drawn with your own characters, exactly as it will look: <c>PaneStyle.From("◆═◆", "║ ║", "◆═◆")</c>. A blank is
    /// a line that is not there: <c>PaneStyle.From("   ", "▌  ", "   ")</c> has only the left side.
    /// </summary>
    public static PaneStyle From(string top, string middle, string bottom)
    {
        foreach (string row in (string[])[top, middle, bottom])
        {
            if (row is not { Length: 3 } || row.Any(c => CharacterWidth.Width(c.ToString()) != 1))
                throw new ArgumentException($"A frame needs three rows with three characters, each one column wide, for example (\"╭─╮\", \"│ │\", \"╰─╯\"). \"{row}\" is not such a row.");
        }

        PaneSides sides = PaneSides.None;
        if (!string.IsNullOrWhiteSpace(top)) sides |= PaneSides.Top;
        if (!string.IsNullOrWhiteSpace(bottom)) sides |= PaneSides.Bottom;
        if (HasSide(0)) sides |= PaneSides.Left;
        if (HasSide(2)) sides |= PaneSides.Right;
        return new PaneStyle
        {
            TopLeft = top[0],
            Horizontal = top[1],
            TopRight = top[2],
            Vertical = middle[0],
            Right = middle[2],
            BottomLeft = bottom[0],
            Bottom = bottom[1],
            BottomRight = bottom[2],
            Sides = sides,
            Ascii = System.Text.Ascii.IsValid(top + middle + bottom),
        };

        // A side without a line can still have corners, but a line above that goes to the edge is no side.
        bool HasSide(int at) => middle[at] != ' ' || (top[at] != ' ' && top[1] == ' ') || (bottom[at] != ' ' && bottom[1] == ' ');
    }
}
