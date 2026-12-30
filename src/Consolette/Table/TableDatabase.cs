using System.Data;

namespace Consolette;

// Tables from a database: the types of System.Data.
public sealed partial class Table
{
    /// <summary>
    /// The rows of a query: <c>Table.From(command.ExecuteReader()).Print()</c>. It reads to the end of the result; the
    /// reader stays open.
    /// </summary>
    public static Table From(IDataReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        Table table = Named(Enumerable.Range(0, reader.FieldCount).Select(reader.GetName));
        while (reader.Read())
        {
            var values = new object?[reader.FieldCount];
            for (int i = 0; i < values.Length; i++) values[i] = Known(reader.GetValue(i));
            table.Row(values);
        }

        return table;
    }

    /// <summary>All rows of a <see cref="System.Data.DataTable"/>.</summary>
    public static Table From(DataTable data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Of(data, data.Rows.Cast<DataRow>());
    }

    /// <summary>Some rows of a <see cref="System.Data.DataTable"/>, for example <c>data.Select("Age > 30")</c>.</summary>
    public static Table From(IEnumerable<DataRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        DataRow[] all = [.. rows];
        return all.Length == 0 ? new Table() : Of(all[0].Table, all);
    }

    private static Table Of(DataTable data, IEnumerable<DataRow> rows)
    {
        var table = new Table();
        table._columns.AddRange(data.Columns.Cast<DataColumn>().Select(column => new ColumnSpec { Header = column.Caption, Name = column.ColumnName }));
        foreach (DataRow row in rows)
        {
            if (row.RowState != DataRowState.Deleted) table.Row([.. row.ItemArray.Select(Known)]);
        }

        return table;
    }

    /// <summary>An empty field of a database is an empty cell.</summary>
    private static object? Known(object? value) => value is DBNull ? null : value;
}
