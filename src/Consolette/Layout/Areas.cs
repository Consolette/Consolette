namespace Consolette;

/// <summary>Shares space between areas and puts rows into an area. Grid, Split, Stack and Columns use it.</summary>
internal static class Areas
{
    /// <summary>
    /// True while something is drawn that can become as high as it needs, for example a printed component. A window or a live
    /// picture has only its rows: there areas keep their places, whatever stands in them.
    /// </summary>
    [ThreadStatic]
    internal static bool HeightIsFree;

    /// <summary>
    /// True while something is drawn as high as what stands beside it. A frame grows with its neighbours, but a chart keeps its own
    /// height: beside a table of 60 rows it would become 60 rows high.
    /// </summary>
    [ThreadStatic]
    internal static bool HeightIsOfNeighbours;

    /// <summary>A component as high as its neighbours.</summary>
    public static List<Row> AsHighAsOthers(UiComponent cell, int width, int height)
    {
        bool outside = HeightIsOfNeighbours;
        HeightIsOfNeighbours = !cell.WantsHeight;
        try
        {
            return cell.Fill(width, height);
        }
        finally
        {
            HeightIsOfNeighbours = outside;
        }
    }

    /// <summary>Moves the rows as one block to the middle or to the right of the width.</summary>
    public static List<Row> Across(List<Row> rows, int width, TextAlignment alignment)
    {
        int free = width - RowKit.Widest(rows);
        int left = alignment switch { TextAlignment.Right => free, TextAlignment.Center => free / 2, _ => 0 };
        return left < 1 ? rows : [.. rows.Select(row => new Row().Put(RowKit.Space(left), default).Put(row))];
    }

    /// <summary>Fills the rows up to the height: Center puts them into the middle, Right to the end.</summary>
    public static List<Row> Down(List<Row> rows, int height, TextAlignment alignment)
    {
        int free = height - rows.Count;
        if (free < 1) return rows;
        int above = alignment switch { TextAlignment.Right => free, TextAlignment.Center => free / 2, _ => 0 };
        return [.. Empty(above), .. rows, .. Empty(free - above)];
    }

    private static IEnumerable<Row> Empty(int count) => Enumerable.Range(0, count).Select(_ => new Row());

    /// <summary>Cuts what does not fit and says so: how many rows are missing, or "…" when there is only one row.</summary>
    public static void Limit(List<Row> rows, int width, int height, UiTheme theme)
    {
        if (height < 1 || rows.Count <= height) return;
        int missing = rows.Count - height + 1;
        Row first = rows[0];
        rows.RemoveRange(height - 1, missing);
        string note = Said($"… {missing} more rows");
        if (height == 1) rows.Add(new Row().Put(first.Cut(Math.Max(1, width - 2))).Put(width > 2 ? " …" : "", theme.MutedStyle));
        else rows.Add(RowKit.Of(note.Length <= width ? note : "…", theme.MutedStyle));
    }

    /// <summary>What one area wants: a fixed size, or a share of the rest and a smallest size.</summary>
    public readonly record struct Want(int Fixed, double Share, int Least);

    /// <summary>
    /// Shares the space. Fixed sizes come first, the others share the rest and never get less than their smallest
    /// size as long as there is room. The sum is never more than <paramref name="space"/>.
    /// </summary>
    public static int[] Divide(IReadOnlyList<Want> wants, int space)
    {
        var sizes = new int[wants.Count];
        space = Math.Max(0, space);
        int free = space;
        for (int i = 0; i < sizes.Length; i++)
        {
            if (wants[i].Fixed <= 0) continue;
            // Every area behind this one keeps at least one row or column.
            sizes[i] = Math.Clamp(wants[i].Fixed, 0, Math.Max(0, free - (sizes.Length - 1 - i)));
            free -= sizes[i];
        }

        var open = new List<int>();
        for (int i = 0; i < sizes.Length; i++)
        {
            if (wants[i].Fixed <= 0) open.Add(i);
        }

        // An area whose share is smaller than its smallest size gets that size, then the others share again.
        while (open.Count > 0)
        {
            double all = open.Sum(i => Math.Max(0.0001, wants[i].Share));
            int small = open.FindIndex(i => wants[i].Least > 0 && free * Math.Max(0.0001, wants[i].Share) / all < wants[i].Least);
            if (small < 0) break;
            int area = open[small];
            sizes[area] = Math.Clamp(wants[area].Least, 0, Math.Max(0, free - (open.Count - 1)));
            free -= sizes[area];
            open.RemoveAt(small);
        }

        double total = open.Sum(i => Math.Max(0.0001, wants[i].Share)), sum = 0;
        int given = 0;
        foreach (int i in open)
        {
            sum += Math.Max(0.0001, wants[i].Share);
            int until = (int)Math.Round(free * sum / total, MidpointRounding.AwayFromZero);
            sizes[i] = until - given;
            given = until;
        }

        return sizes;
    }
}
