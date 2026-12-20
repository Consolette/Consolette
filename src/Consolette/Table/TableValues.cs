namespace Consolette;

// What can only be decided when all rows are there: the decimals of a column, and columns that nobody has named.
public sealed partial class Table
{
    private bool _settled;
    private int _used; // the columns that the rows fill

    /// <summary>
    /// Writes the numbers of every column with the same number of decimals, so that the smallest one keeps its value, and
    /// uses the formats that were set for the columns of this table.
    /// </summary>
    private void Settle()
    {
        if (_settled) return;
        _settled = true;
        _used = 0;
        bool open = false;
        foreach (Entry row in _rows)
        {
            if (row.Kind != RowKind.Data) continue;
            int columns = 0;
            foreach (TableCell cell in row.Cells)
            {
                columns += cell.Columns;
                open |= cell.IsOpen;
            }

            _used = Math.Max(_used, columns);
        }

        if (_footer is not null)
        {
            foreach (TableCell cell in _footer) open |= cell.IsOpen;
        }

        if (!open) return;
        var decimals = new int[_used];
        var largest = new double[_used];
        var mixed = new bool[_used]; // numbers beside words are not compared with each other, so each keeps its own decimals
        foreach (Entry row in _rows)
        {
            if (row.Kind != RowKind.Data) continue;
            int column = 0;
            foreach (TableCell cell in row.Cells)
            {
                decimals[column] = Math.Max(decimals[column], cell.Decimals);
                largest[column] = Math.Max(largest[column], cell.Size);
                mixed[column] |= !cell.IsNumber && (cell.Block is not null || cell.Meaning != Tone.Muted);
                column += cell.Columns;
            }
        }

        for (int i = 0; i < _used; i++)
            decimals[i] = (i < _columns.Count ? _columns[i].Decimals : null) ?? ValueFormat.Together(decimals[i], largest[i]);
        foreach (Entry row in _rows)
            if (row.Kind == RowKind.Data) Write(row.Cells);
        if (_footer is not null) Write(_footer);

        void Write(TableCell[] cells)
        {
            int column = 0;
            foreach (TableCell cell in cells)
            {
                if (cell.IsOpen) cell.Settle(column >= _used ? 0 : mixed[column] ? cell.Decimals : decimals[column], column < _columns.Count ? _columns[column].Format : null);
                column += cell.Columns;
            }
        }
    }

    /// <summary>The columns of the table. Values without a header get a column without a name, so nothing gets lost.</summary>
    private List<ColumnSpec> AllColumns()
    {
        Settle();
        if (_used <= _columns.Count) return _columns;
        List<ColumnSpec> all = [.. _columns];
        while (all.Count < _used) all.Add(new ColumnSpec());
        return all;
    }

    /// <summary>A header needs at least one name.</summary>
    private bool HasHeader => _header && _columns.Count > 0;

    /// <summary>With <see cref="UI.Plain"/> it is a table for a person, like every other one.</summary>
    private bool IsMarkdown => _style.Markdown && !UI.Plain;

    /// <summary>
    /// A row for a table in Markdown, where "|" and a line break would end the cell. There every row has the same cells: a
    /// section is a row with only a name, and behind a wide cell stand empty ones.
    /// </summary>
    private static Entry Escaped(Entry row)
    {
        if (row.Kind == RowKind.Line || (row.Kind == RowKind.Data && !Array.Exists(row.Cells, cell => cell.Columns > 1 || cell.NeedsEscape))) return row;
        var cells = new List<TableCell>();
        foreach (TableCell cell in row.Cells)
        {
            cells.Add(cell.Columns > 1 || cell.NeedsEscape ? cell.Escaped() : cell);
            for (int i = 1; i < cell.Columns; i++) cells.Add(new TableCell(string.Empty));
        }

        return new Entry { Tone = row.Tone, Cells = [.. cells] };
    }
}
