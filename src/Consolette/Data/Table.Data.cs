namespace Consolette;

// A table for other programs: all rows as objects, and nothing that is only for the eye, such as a title, a sum or a line.
public sealed partial class Table
{
    internal override bool HasData => true;

    internal override void WriteData(DataWriter data)
    {
        List<ColumnSpec> columns;
        List<Entry> entries;
        lock (_gate) (columns, entries) = ([.. AllColumns()], [.. _rows]);
        bool[] numbers = [.. columns.Select((column, i) => column.IsRead && HasNumbers(entries, i))];
        data.Rows(columns, entries.Exists(entry => entry.Kind == RowKind.Section), Values());

        IEnumerable<(object? Group, object?[] Values)> Values()
        {
            object? group = null;
            foreach (Entry entry in entries)
            {
                if (entry.Kind == RowKind.Section) group = entry.Cells[0];
                if (entry.Kind != RowKind.Data) continue;
                var values = new object?[columns.Count];
                int column = 0;
                foreach (TableCell cell in entry.Cells)
                {
                    values[column] = !numbers[column] || cell.IsNumber ? cell : cell.Text.Length == 0 ? null : new TableCell(cell.Text).WithText(cell.Text.Trim());
                    column += cell.Columns; // the others have no value of their own
                }

                yield return (group, values);
            }
        }
    }

    /// <summary>A file with texts does not say which of them are numbers. A column has numbers when everything in it is one.</summary>
    private static bool HasNumbers(List<Entry> entries, int column)
    {
        bool any = false;
        foreach (Entry entry in entries)
        {
            if (entry.Kind != RowKind.Data || CellAt(entry.Cells, column) is not { Block: null, Text.Length: > 0 } cell) continue;
            if (!cell.IsNumber && !DataNames.IsNumber(cell.Text.Trim())) return false;
            any = true;
        }

        return any;
    }

    /// <summary>The cell that begins in a column, or null. One cell can fill several columns, so its place in the row says nothing.</summary>
    private static TableCell? CellAt(TableCell[] cells, int column)
    {
        int at = 0;
        foreach (TableCell cell in cells)
        {
            if (at == column) return cell;
            at += cell.Columns;
        }

        return null;
    }
}

public sealed partial class DataTable<T>
{
    internal override bool HasData => true;

    internal override void WriteData(DataWriter data)
    {
        (List<T> items, List<TableColumn<T>> columns) = Read(_items());
        if (_group is not null) items = [.. items.GroupBy(_group).SelectMany(group => group)];
        data.Rows([.. columns.Select(column => column.Spec)], _group is not null,
            items.Select(item => (_group?.Invoke(item), columns.ConvertAll(column => column.Value(item)).ToArray())));
    }
}
