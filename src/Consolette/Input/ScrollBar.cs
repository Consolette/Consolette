namespace Consolette;

/// <summary>A thin bar at the right side of rows that scroll. It shows which part of them is visible.</summary>
internal static class ScrollBar
{
    /// <summary>Adds the bar at this column.</summary>
    /// <param name="top">The number of the first visible row.</param>
    /// <param name="visible">How many of them are visible.</param>
    /// <param name="all">How many there are.</param>
    public static void Add(List<Row> rows, UiTheme theme, int column, int top, int visible, int all)
    {
        int size = Math.Max(1, (int)Math.Round(rows.Count * (double)visible / all));
        int hidden = Math.Max(1, all - visible);
        int start = (int)Math.Round((rows.Count - size) * (double)top / hidden);
        for (int i = 0; i < rows.Count; i++)
        {
            bool thumb = i >= start && i < start + size;
            rows[i].Pad(column).Put(thumb ? "┃" : "│", thumb ? theme.MutedStyle : theme.BorderStyle);
        }
    }
}
