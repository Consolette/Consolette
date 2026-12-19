namespace Consolette;

/// <summary>Draws the standing looks of a <see cref="Histogram"/> into the rows above the axis.</summary>
internal sealed class HistogramPicture(ChartCanvas canvas, HistogramSteps steps, int cell, int rows, double high, UiTheme theme)
{
    private int Count => steps.Counts.Length;

    /// <summary>The color of a step. <paramref name="part"/> is how full it is, from 0 to 1.</summary>
    public static UiStyle Paint(ChartPaint paint, UiTheme theme, int index, double part) => new ChartItem(string.Empty, 0, null, Tone.Default).Paint(paint, theme, index, part, part);

    private double HeightOf(int step) => steps.Counts[step] / high * rows;

    /// <summary>Bars that touch each other, exact to an eighth of a row.</summary>
    public void Bars(string levels, char glyph, ChartPaint paint)
    {
        for (int i = 0; i < Count; i++)
        {
            double height = HeightOf(i);
            if (height > 0) height = Math.Max(height, 0.125);
            for (int y = 1; y <= rows && height > y - 1; y++)
            {
                double fill = Math.Min(1, height - (y - 1));
                char sign = levels.Length == 0 ? glyph : levels[Math.Clamp((int)Math.Round(fill * 8) - 1, 0, 7)];
                if (levels.Length == 0 && y > 1 && fill < 0.5) break;
                UiStyle style = Paint(paint, theme, i, paint == ChartPaint.Gradient ? (y - 1.0) / Math.Max(1, rows - 1) : 1);
                for (int x = 0; x < cell; x++) canvas.Draw(i * cell + x, y, sign, style);
            }
        }
    }

    /// <summary>Only the line around all bars, like stairs.</summary>
    public void Outline(ChartPaint paint)
    {
        int before = 0;
        for (int i = 0; i <= Count; i++)
        {
            int height = i < Count && steps.Counts[i] > 0 ? Math.Max(1, (int)Math.Round(HeightOf(i))) : 0;
            int column = i * cell;
            UiStyle style = Paint(paint, theme, i, 1);
            if (height != before)
            {
                (int low, int top) = (Math.Min(height, before), Math.Max(height, before));
                for (int y = Math.Max(1, low); y < top; y++) canvas.Draw(column, y, '│', style);
                if (low > 0) canvas.Draw(column, low, height < before ? '╰' : '╯', style);
                canvas.Draw(column, top, height > before ? '╭' : '╮', style);
            }
            else if (height > 0) canvas.Draw(column, height, '─', style);

            for (int x = 1; x < cell && height > 0; x++) canvas.Draw(column + x, height, '─', style);
            before = height;
        }
    }

    /// <summary>A pile of marks: one for every value, or one for some of them when there are too many.</summary>
    public void Dots(char glyph, ChartPaint paint, bool scaled)
    {
        int across = scaled ? Math.Max(1, cell / 2) : 1;
        for (int i = 0; i < Count; i++)
        {
            if (steps.Counts[i] == 0) continue;
            int marks = scaled ? Math.Max(1, (int)Math.Round(HeightOf(i) * across)) : steps.Counts[i];
            int first = i * cell + (scaled ? 0 : (cell - 1) / 2);
            for (int k = 0; k < marks; k++) canvas.Draw(first + k % across * 2, 1 + k / across, glyph, Paint(paint, theme, i, (k / across - 1.0) / Math.Max(1, rows - 1)));
        }
    }

    /// <summary>A smooth hill of fine dots.</summary>
    public void Curve(double[] values, ChartPaint paint)
    {
        int columns = canvas.Width * 2;
        double from = steps.Edge(0), to = steps.Edge(Count), size = (to - from) / columns;
        var found = new double[columns];
        foreach (double value in values) found[Math.Clamp((int)((value - from) / size), 0, columns - 1)]++;

        // Every value counts for its neighbors too, the less the farther they are away.
        double wide = Math.Max(1.2, columns / (double)Count * 0.7);
        int reach = (int)(wide * 3);
        var hill = new double[columns];
        double top = 0;
        for (int x = 0; x < columns; x++)
        {
            for (int k = Math.Max(0, x - reach); k <= Math.Min(columns - 1, x + reach); k++) hill[x] += found[k] * Math.Exp(-0.5 * (k - x) * (k - x) / (wide * wide));
            top = Math.Max(top, hill[x]);
        }

        var dots = new DotCanvas(canvas.Width, rows);
        double full = steps.Counts.Max() / high * rows * 4;
        for (int x = 0; x < columns; x++)
        {
            int height = (int)Math.Round(hill[x] / top * full);
            for (int y = 0; y < height; y++) dots.Set(x, y);
        }

        for (int y = 0; y < rows; y++)
            for (int x = 0; x < canvas.Width; x++)
                if (dots.Glyph(x, y) is var glyph and not '\0') canvas.Draw(x, y + 1, glyph, Paint(paint, theme, x, (double)y / Math.Max(1, rows - 1)));
    }

    /// <summary>Bars that grow up and down from the middle.</summary>
    public void Mirror(ChartPaint paint, bool ascii)
    {
        double most = steps.Counts.Max(), middle = rows / 2.0;
        for (int i = 0; i < Count; i++)
        {
            double part = steps.Counts[i] / most;
            if (part == 0) continue;
            double half = Math.Max(0.5, part * middle);
            UiStyle style = Paint(paint, theme, i, part);
            for (int y = 0; y < rows; y++)
            {
                // Every row has two halves, so the edge is exact to half a row.
                bool low = Math.Abs(y + 0.25 - middle) < half, up = Math.Abs(y + 0.75 - middle) < half;
                if (!low && !up) continue;
                char glyph = low && up || ascii ? '█' : up ? '▀' : '▄';
                for (int x = 0; x < cell; x++) canvas.Draw(i * cell + x, y + 1, glyph, style);
            }
        }
    }

    /// <summary>One row: the more values, the brighter.</summary>
    public void Strip(bool ascii)
    {
        double most = steps.Counts.Max();
        for (int i = 0; i < Count; i++)
        {
            double part = steps.Counts[i] / most;
            for (int x = 0; x < cell; x++)
            {
                if (ascii) canvas.Draw(i * cell + x, 1, " .:-=+*#%@"[(int)Math.Ceiling(part * 9)], theme.AccentStyle);
                else canvas.Draw(i * cell + x, 1, part == 0 ? ' ' : "░▒▓█"[Math.Min(3, (int)(part * 4))], theme.Gradient.At(part));
            }
        }
    }
}
