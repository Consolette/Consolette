using Consolette.Rendering;

namespace Consolette;

// Lines that the user can move, with the mouse or with Tab and the arrows.
public sealed partial class Split
{
    private const int Head = 3; // an area that always has so few rows or columns is a head, a foot or a row of signs, and keeps them

    private SplitSizes? _sizes;

    /// <summary>
    /// The user can move the lines between the areas in a window: with the mouse, or with Tab and the arrows. Two clicks or Enter bring the sizes of the
    /// program back. <see cref="SplitArea.Min"/> holds, and an area with a <see cref="SplitArea.Size"/> of up to 3 keeps it.
    /// </summary>
    public Split Movable(bool on = true)
    {
        _sizes = on ? _sizes ?? new SplitSizes() : null;
        return Redrawn();
    }

    /// <summary>The same, but it begins with the <see cref="Sizes"/> of the last time. Null: with the ones of the program.</summary>
    public Split Movable(IReadOnlyDictionary<string, int>? sizes)
    {
        Movable();
        if (sizes is not null) _sizes!.Take(sizes);
        return Redrawn();
    }

    /// <summary>The areas whose lines the user has moved, with their sizes. Keep them for the next time: <c>.Movable(sizes)</c>.</summary>
    public IReadOnlyDictionary<string, int> Sizes => _sizes?.Given ?? [];

    /// <summary>The places of all areas, and what stands between them when the user can move it.</summary>
    private sealed class Plan : List<Place>
    {
        public List<Line>? Lines { get; init; }
    }

    /// <summary>What stands between two areas: a line, the frames of both, or empty space.</summary>
    private readonly record struct Line(SplitBorder.Part[] Parts, int Before, bool IsUpright, int X, int Y, int Width, int Height);

    /// <summary>The smallest size that the user can give to an area.</summary>
    private int LeastOf(SplitArea part, bool sideBySide)
    {
        if (part.Least > 0) return part.Least;
        int least = sideBySide ? Readable : _style.Boxes ? 3 : 1;
        return part.Fixed > 0 ? Math.Min(least, part.Fixed) : least;
    }

    /// <summary>What the areas want with the sizes that the user has given to some of them.</summary>
    private List<Areas.Want> Wanted(List<SplitArea> parts, bool sideBySide, int space, Dictionary<string, int> given)
    {
        double weights = 0, cells = 0;
        foreach (SplitArea part in parts)
        {
            bool isGiven = given.TryGetValue(part.Name, out int size);
            if (part.Fixed == 0 && isGiven) (weights, cells) = (weights + part.Weight, cells + size);
            space -= part.Fixed == 0 ? LeastOf(part, sideBySide) : isGiven ? size : part.Fixed;
        }

        // The given sizes share what these areas would have together. A fixed one leaves enough for all the others in a smaller window.
        return parts.ConvertAll(part => !given.TryGetValue(part.Name, out int size) ? new Areas.Want(part.Fixed, part.Weight, part.Least)
            : part.Fixed == 0 ? new Areas.Want(0, size * weights / cells, part.Least)
            : new Areas.Want(Math.Min(size, Math.Max(part.Fixed, size + space)), 0, 0));
    }

    /// <summary>Notes what stands between these areas, which begin at this place. The lines are so long.</summary>
    private void AddLines(List<Line> lines, List<SplitArea> parts, int[] sizes, bool sideBySide, int x, int y, int length)
    {
        int between = Between(sideBySide), wide = _style.Boxes ? 2 : between, at = sideBySide ? x : y;
        SplitBorder.Part[]? all = null;
        for (int i = 0; i < parts.Count - 1; i++)
        {
            at += sizes[i];
            if (wide > 0 && !IsHead(parts[i]) && !IsHead(parts[i + 1]))
            {
                all ??= [.. parts.Select((part, j) => new SplitBorder.Part(part.Name, sizes[j], LeastOf(part, sideBySide), part.Fixed == 0))];
                int from = at - (_style.Boxes ? 1 : 0);
                lines.Add(sideBySide ? new Line(all, i, true, from, y, wide, length) : new Line(all, i, false, x, from, length, wide));
            }

            at += between;
        }

        static bool IsHead(SplitArea part) => part.Fixed is > 0 and <= Head;
    }

    /// <summary>Makes the lines parts of the window, from the top to the bottom. The one with the keys is strong, and every other one has a small grip.</summary>
    private void DrawBorders(ScreenBuffer buffer, SplitSizes sizes, List<Line> lines, UiTheme theme)
    {
        foreach (Line line in lines.OrderBy(line => line.Y).ThenBy(line => line.X))
        {
            SplitBorder border = sizes.Behind(line.Parts[line.Before].Name);
            border.Stand(line.Parts, line.Before, line.IsUpright);
            UiScreen.Meet(border);
            int length = line.IsUpright ? line.Height : line.Width, wide = line.IsUpright ? line.Width : line.Height;
            int grip = length < 5 ? 1 : 3, first = (length - grip) / 2;
            for (int i = 0; i < length; i++)
            {
                if (!border.IsActive && (i < first || i >= first + grip)) continue;
                for (int j = 0; j < wide; j++)
                {
                    if (!_style.Boxes && j != (wide - 1) / 2) continue; // in empty space one line is enough
                    if (line.IsUpright) Strengthen(buffer, line.X + j, line.Y + i, true, border.IsActive, theme);
                    else Strengthen(buffer, line.X + i, line.Y + j, false, border.IsActive, theme);
                }
            }

            if (border.IsActive && HasLines) // the signs at both ends reach it with a strong arm
            {
                Strengthen(buffer, line.IsUpright ? line.X : line.X - 1, line.IsUpright ? line.Y - 1 : line.Y, line.IsUpright, true, theme, 1);
                Strengthen(buffer, line.IsUpright ? line.X : line.X + line.Width, line.IsUpright ? line.Y + line.Height : line.Y, line.IsUpright, true, theme, -1);
            }

            if (!UiScreen.IsForMouse) continue;
            LinkTarget? plain = LinkTarget.To(border, ClickMap.Nothing, null);
            for (int y = line.Y; y < line.Y + line.Height; y++)
            {
                for (int x = line.X; x < line.X + line.Width; x++)
                {
                    UiStyle style = buffer.ReadCell(x, y).Style;
                    LinkTarget? link = ClickMap.LinkOf(style);
                    if (link is not { Part: not null }) buffer.SetStyle(x, y, style.WithTarget(link is null ? plain : LinkTarget.To(border, ClickMap.Nothing, link)));
                }
            }
        }
    }

    /// <summary>A stronger line at this place, or a piece of the grip. The letters of a title stay, and so does every line that begins there.</summary>
    /// <param name="end">1 for the sign before the line and -1 for the one behind it. Only its arm to the line gets stronger.</param>
    private void Strengthen(ScreenBuffer buffer, int x, int y, bool isUpright, bool isActive, UiTheme theme, int end = 0)
    {
        Cell cell = buffer.ReadCell(x, y);
        char sign = cell.Rune.Value is > 0 and <= char.MaxValue ? (char)cell.Rune.Value : ' ';
        if (sign == ' ' && (HasLines || _style.Boxes)) return; // beside a title
        bool isStraight = sign is ' ' or '╌' or '╎' or '┈' or '┊';
        var (up, right, below, left) = BoxLines.Arms(sign) ?? default;
        if (!isStraight && (up, right, below, left) == default) return;
        if (end != 0 && (isUpright ? end > 0 ? below : up : end > 0 ? right : left) == 0) return;
        isStraight |= isUpright ? (right, left) == default : (up, below) == default;
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        char strong;
        if (isActive)
        {
            LineKind kind = _style.Lines == LineKind.Heavy ? LineKind.Double : LineKind.Heavy; // it has to be another one also without colors
            strong = ascii ? '#' : isStraight && end == 0 ? isUpright ? BoxLines.Vertical(kind) : BoxLines.Horizontal(kind)
                : isUpright ? BoxLines.Joint(Arm(up, end <= 0, kind), Arm(right, false, kind), Arm(below, end >= 0, kind), Arm(left, false, kind))
                : BoxLines.Joint(Arm(up, false, kind), Arm(right, end >= 0, kind), Arm(below, false, kind), Arm(left, end <= 0, kind));
        }
        else if (isStraight) strong = ascii ? isUpright ? ':' : '=' : isUpright ? '┋' : '┉';
        else return;

        UiStyle style = end != 0 ? cell.Style : isActive ? theme.AccentStyle.Bold(false) : sign == ' ' ? theme.BorderStyle : cell.Style;
        buffer.WriteCell(x, y, strong, sign == ' ' && cell.Style.Background.Kind != ColorKind.None ? style.On(cell.Style.Background) : style);

        // No sign has thick and double arms, so beside a double line a thick one becomes thin.
        static LineKind Arm(int weight, bool isStrong, LineKind strong) => weight == 0 ? LineKind.None : isStrong ? strong
            : weight == 3 ? LineKind.Double : weight == 2 && strong == LineKind.Heavy ? LineKind.Heavy : LineKind.Light;
    }
}
