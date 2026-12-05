using Consolette.Rendering;

namespace Consolette;

/// <summary>Keeps a component inside the rectangle that it got.</summary>
internal static class Region
{
    /// <summary>
    /// Runs <paramref name="draw"/> on a buffer that is exactly as big as the rectangle and copies the
    /// cells. For components that take their width from the buffer.
    /// </summary>
    public static int Draw(ScreenBuffer buffer, int x, int y, int width, int height, Func<ScreenBuffer, int> draw)
    {
        width = Math.Min(width, buffer.Width - x);
        height = Math.Min(height, buffer.Height - y);
        if (width < 1 || height < 1) return 0;
        if (x == 0 && y == 0 && width == buffer.Width && height == buffer.Height) return Math.Min(draw(buffer), height);

        var part = ScreenBuffer.Create(width, height);
        int rows = Math.Min(draw(part), height);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < width; column++)
            {
                Cell cell = part.ReadCell(column, row);
                if (!cell.IsEmpty) buffer.WriteCell(x + column, y + row, cell.Rune, cell.Style, cell.IsContinuation);
            }
        }

        return rows;
    }
}
