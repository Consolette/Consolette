namespace Consolette;

// How the names, the numbers and the bars share the width.
public sealed partial class BarChart
{
    /// <summary>With fewer cells there are no bars.</summary>
    private const int LeastBars = 4;

    private const int LeastName = 6;

    /// <summary>
    /// The columns of a chart. Both sides of the zero line have one scale: the value <paramref name="Full"/> is <paramref name="Cells"/> long.
    /// </summary>
    /// <param name="Name">The columns of the names.</param>
    /// <param name="Before">The columns from the names to the zero line, with the numbers there. 0 without negative values.</param>
    /// <param name="Left">The cells of the longest bar to the left.</param>
    /// <param name="Right">The cells of the longest bar to the right.</param>
    /// <param name="Number">The columns of the widest number with the space beside it, or 0 when no numbers are shown.</param>
    private readonly record struct BarRoom(int Name, int Before, int Left, int Right, int Number, double Full = 0, int Cells = 0)
    {
        public bool HasBars => Left + Right > 0;

        public double Length(double value) =>
            value == 0 || Full <= 0 || !double.IsFinite(value) ? 0 : Math.Min(Math.Abs(value) / Full * Cells, value < 0 ? Left : Right);

        /// <summary>The length as a part of the longest bar, for its color.</summary>
        public double Part(double value) => HasBars ? Length(value) / Math.Max(Left, Right) : 0;
    }

    /// <summary>
    /// Shares the width. A number is never cut: in a narrow window first the names get shorter, then the bars, and then names and
    /// numbers stand alone. Only where not even these fit, the bars say more than the numbers.
    /// </summary>
    /// <param name="before">The columns of the numbers left of the bars, with a space.</param>
    /// <param name="after">The columns of the numbers right of the bars, with a space.</param>
    private static BarRoom Share(int width, int longest, double low, double high, int before, int after)
    {
        int around = 1 + before + after + (low < 0 ? 1 : 0), number = Math.Max(before, after);
        int name = Math.Min(longest, Math.Max(1, width / 3));
        if (number > 0)
        {
            int missing = (low < 0 ? 10 : 6) - (width - name - around); // two sides need more cells before somebody can compare them
            if (missing > 0) name = Math.Max(Math.Min(name, LeastName), name - missing);
            if (width - name - around < LeastBars)
            {
                name = Math.Min(longest, width - number);
                return name >= Math.Min(longest, 2) ? new BarRoom(name, 0, 0, 0, number) : Share(width, longest, low, high, 0, 0);
            }
        }

        int cells = width - name - around;
        if (low >= 0) return new BarRoom(name, 0, 0, Math.Max(1, cells), number, high, Math.Max(1, cells));
        if (high <= 0) return new BarRoom(name, before + Math.Max(1, cells), Math.Max(1, cells), 0, number, -low, Math.Max(1, cells));

        // Every side gets at least a cell. The side with less room for its largest value gives the scale, the other one ends with its longest bar.
        cells = Math.Max(2, cells);
        int left = Math.Clamp((int)Math.Round(cells / (1 + high / -low)), 1, cells - 1), right = cells - left;
        if (left / -low < right / high) return new BarRoom(name, before + left, left, Ends(high / -low * left, right), number, -low, left);
        left = Ends(-low / high * right, left);
        return new BarRoom(name, before + left, left, right, number, high, right);

        static int Ends(double length, int room) => Math.Clamp((int)Math.Ceiling(length - 1e-9), 1, room);
    }

    /// <summary>A row without a bar: a free one, or the next part of a long name. The zero line goes on in it.</summary>
    private static Row Empty(Row name, BarRoom room, UiTheme theme) =>
        room.Left > 0 ? name.Pad(room.Name + 1 + room.Before).Put("│", theme.BorderStyle) : name;

    /// <summary>The end of a bar that fills only a part of a cell.</summary>
    private string EndsOf(BarRoom room, bool toTheLeft, UiTheme theme)
    {
        if (room.Left == 0) return _style.Ends;
        if (theme.Glyphs == ThemeGlyphs.Ascii) return string.Empty; // half a cell would look like the zero line
        // To the left there are only half cells. Both sides have the same steps, so the longer bar always is the larger value.
        return _style.Ends.Contains('▌') ? toTheLeft ? "▐" : "▌" : _style.Ends.Contains('⡇') ? toTheLeft ? "⢸" : "⡇" : string.Empty;
    }
}
