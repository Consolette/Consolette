using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>
/// What the columns of a grid need: their widths, the decimals of their numbers and their sides. It looks at some rows from everywhere in the data, and at
/// every row that is shown. It only grows, so nothing jumps while the rows move or change.
/// </summary>
/// <param name="columns">The columns.</param>
/// <param name="before">For every column what it needed before, or null for a new one.</param>
internal sealed class GridNeeds<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(List<TableColumn<T>> columns, GridNeeds<T>.Need?[]? before = null)
{
    private const int WidestColumn = 80, WidestPicture = 20, Enough = 400;

    /// <summary>What one column needs.</summary>
    internal sealed class Need(int width)
    {
        private int _decimals;
        private double _largest;

        /// <summary>The widest cell until now, or the name of the column.</summary>
        public int Width { get; private set; } = width;

        public bool HasNumbers { get; private set; }

        public bool HasOthers { get; private set; }

        /// <summary>True for texts. They can be shortened.</summary>
        public bool IsText { get; private set; }

        /// <summary>So many decimals for all numbers, enough for the one that needs most of them.</summary>
        public int Decimals => ValueFormat.Together(_decimals, _largest);

        /// <summary>What kind of values the column has.</summary>
        public void Know(TableCell cell, object? value)
        {
            if (cell.IsNumber) HasNumbers = true;
            else if (cell.Block is not null || cell.Text != "–") HasOthers = true;
            IsText |= value is string or StyledLine or TableCell { IsNumber: false };
        }

        /// <summary>One more number.</summary>
        public void Count(int decimals, double size) => (_decimals, _largest) = (Math.Max(_decimals, decimals), Math.Max(_largest, size));

        /// <summary>Writes a number with the decimals of the column, and makes room for the cell.</summary>
        public void Fit(TableCell cell, ColumnSpec spec)
        {
            cell.Settle(Decimals, spec.Format);
            Width = Math.Max(Width, cell.InOneRow().Natural(cell.Block is null or StyledLine ? WidestColumn : WidestPicture));
        }
    }

    // Two more columns for the arrow of the order.
    private readonly Need[] _needs = [.. columns.Select((column, c) => before?[c] ?? new Need(CharacterWidth.Width(column.Spec.Header.PlainText) + 2))];
    private Grown<T>? _known; // the rows of the last look

    public Need this[int column] => _needs[column];

    /// <summary>Numbers stand at the right side, as long as nothing else is among them.</summary>
    public TextAlignment SideOf(int column) =>
        columns[column].Spec.Alignment ?? (_needs[column] is { HasNumbers: true, HasOthers: false } ? TextAlignment.Right : TextAlignment.Left);

    /// <summary>The widths that the columns want for these rows.</summary>
    public int[] Widths(Grown<T> items)
    {
        Learn(items);
        var widths = new int[columns.Count];
        for (int c = 0; c < widths.Length; c++)
        {
            ColumnSpec spec = columns[c].Spec;
            widths[c] = spec.Width > 0 ? spec.Width : Math.Clamp(_needs[c].Width, Math.Min(spec.Least, spec.Most), Math.Min(spec.Most, Math.Max(WidestColumn, spec.Least)));
        }

        return widths;
    }

    /// <summary>The cells of some rows. A component in a cell shows its first line.</summary>
    public TableCell[][] Cells(Grown<T> items, ReadOnlySpan<int> rows)
    {
        Learn(items);
        var cells = new TableCell[rows.Length][];
        for (int i = 0; i < cells.Length; i++)
        {
            T item = items[rows[i]];
            cells[i] = [.. columns.Select(column => DataTable<T>.Cell(column, item))];
        }

        for (int c = 0; c < columns.Count; c++)
        {
            Need need = _needs[c];
            bool isNew = need is { HasNumbers: false, HasOthers: false };
            for (int i = 0; i < cells.Length; i++)
            {
                need.Count(cells[i][c].Decimals, cells[i][c].Size); // a number is never rounded because it was not among the ones that were looked at
                if (isNew) need.Know(cells[i][c], columns[c].Value(items[rows[i]]));
            }

            foreach (TableCell[] row in cells)
            {
                need.Fit(row[c], columns[c].Spec);
                if (row[c].Block is { } block and not StyledLine)
                    row[c] = new TableCell(new FirstLine(block)) { Alignment = row[c].Alignment, Own = row[c].Own, Meaning = row[c].Meaning };
            }
        }

        return cells;
    }

    /// <summary>Looks at some hundred of these rows, when they are other ones than before. When only some have been added it looks at them.</summary>
    private void Learn(Grown<T> items)
    {
        int from = items.SharedWith(_known), count = items.Length - from;
        _known = items;
        if (count == 0) return;
        int step = Math.Max(1, count / Enough);
        for (int c = 0; c < columns.Count; c++)
        {
            Need need = _needs[c];
            var some = new List<TableCell>(count / step + 1);
            bool open = false;
            for (int row = from; row < items.Length; row += step)
            {
                TableCell cell = DataTable<T>.Cell(columns[c], items[row]);
                some.Add(cell);
                open |= cell.IsOpen;
                need.Count(cell.Decimals, cell.Size);
                need.Know(cell, columns[c].Value(items[row]));
            }

            // Every row counts here: one price among whole numbers keeps its cents, and nothing jumps when it comes into the window.
            for (int row = from; open && step > 1 && columns[c].Spec.Format is null && row < items.Length; row++)
            {
                object? value = columns[c].Value(items[row]);
                need.Count(ValueFormat.DecimalsOf(value), ValueFormat.SizeOf(value));
            }

            foreach (TableCell cell in some) need.Fit(cell, columns[c].Spec);
        }
    }
}
