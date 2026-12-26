using Consolette.Rendering;

namespace Consolette;

// What a grid needs from a table: the picture of a few rows, and where they stand in it.
public sealed partial class Table
{
    private int _zebraStart; // 1 when the row before the first visible one is a light one

    /// <summary>Where the parts of a table stand: the line of the header, the lines of the rows, and the columns.</summary>
    /// <param name="Head">The line of the header, or -1.</param>
    /// <param name="Rows">The first line of every row.</param>
    /// <param name="Left">Where the text of every column begins.</param>
    /// <param name="Widths">The width of every column.</param>
    /// <param name="Side">The columns that the frame takes at each side.</param>
    internal sealed record Places(int Head, List<int> Rows, int[] Left, int[] Widths, int Side);

    /// <summary>
    /// The rows of the picture and where everything stands in it. The table never turns into a list, and
    /// <paramref name="firstRow"/> is the number of its first row, so that the stripes move with the rows.
    /// </summary>
    internal (List<Row> Lines, int Width, Places Places) DrawPart(int width, int firstRow)
    {
        (_keepColumns, _zebraStart) = (true, firstRow % 2);
        Plan plan = Arrange(Math.Max(1, width));
        var picture = ScreenBuffer.Create(Math.Max(1, plan.Width), plan.Height);
        plan.Paint(picture, 0, 0);
        return (RowKit.FromBuffer(picture), picture.Width, plan.Places());
    }

    /// <summary>The columns and rows of this table as a grid. Headings and sums between the rows are left out.</summary>
    internal DataGrid<TableCell[]> ToGrid()
    {
        List<ColumnSpec> columns;
        var rows = new List<TableCell[]>();
        var tones = new Dictionary<TableCell[], Tone>(); // an array is only equal to itself
        List<Entry> entries;
        lock (_gate) (columns, entries) = (AllColumns(), [.. _rows]);
        foreach (Entry entry in entries)
        {
            if (entry.Kind != RowKind.Data) continue;
            var cells = new TableCell[columns.Count];
            Array.Fill(cells, new TableCell(string.Empty));
            for (int column = 0, i = 0; i < entry.Cells.Length && column < cells.Length; column += entry.Cells[i++].Columns)
            {
                TableCell cell = entry.Cells[i];
                cells[column] = cell.Columns == 1 ? cell : new TableCell((object?)cell.Block ?? cell.Text);
            }

            rows.Add(cells);
            if (entry.Tone != Tone.Default) tones[cells] = entry.Tone;
        }

        var grid = new DataGrid<TableCell[]>(_title ?? string.Empty, rows);
        for (int i = 0; i < columns.Count; i++)
        {
            int column = i;
            grid.AddColumn(new TableColumn<TableCell[]>(columns[i], cells => cells[column]));
        }

        foreach (Tone tone in tones.Values.Distinct()) grid.RowTone(cells => tones.TryGetValue(cells, out Tone own) && own == tone, tone);
        return grid.Style(_style);
    }

    // The header of a table stays when a pager moves the rows. The narrow form, a list, has no header.
    internal override int HeadRows(int width) =>
        HasHeader && !_style.Cards && Arrange(Math.Max(1, width)) is { IsList: false } plan ? plan.Places().Rows.FirstOrDefault() : 0;

    // In a pager a wide table moves sideways instead of breaking its texts.
    internal override bool IsWide => !_expand && !_columns.Exists(column => column.Share > 0);
}
