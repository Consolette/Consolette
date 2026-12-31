using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Consolette;

/// <summary>
/// The data of a grid: which rows are visible and in which order. It never changes, so every thread can read it: another order, another filter and other
/// rows make new ones. The texts of all rows are read once, when the user begins to filter, so every further letter only compares texts.
/// </summary>
internal sealed class GridRows<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T[] items, List<TableColumn<T>> columns)
{
    private string[]? _texts; // whoever needs them first reads them, and two threads at once would find the same
    private int[]? _sorted;
    private int _name = -1;

    /// <summary>The text that is searched. Null: the texts of all cells.</summary>
    public Func<T, string>? SearchBy { get; init; }

    /// <summary>The program decides itself which rows fit the typed text.</summary>
    public Func<T, string, bool>? Fitting { get; init; }

    /// <summary>The numbers of the rows that are visible, in their order.</summary>
    public int[] Visible { get; private set; } = Numbers(items.Length);

    public T[] Items { get; private set; } = items;

    public List<TableColumn<T>> Columns { get; private set; } = columns;

    /// <summary>What the columns need. All rows that are made of these ones share it.</summary>
    public GridNeeds<T> Needs { get; private set; } = new(columns);

    /// <summary>No row has been there yet that says which columns there are.</summary>
    public bool WaitsForColumns { get; init; }

    /// <summary>The column that decides the order, or -1 for the order of the data.</summary>
    public int SortedBy { get; private set; } = -1;

    public bool IsDescending { get; private set; }

    public string FilterText { get; private set; } = string.Empty;

    /// <summary>The words of the filter without upper case and accents.</summary>
    public string[] Words { get; private set; } = [];

    /// <summary>The column with the names of the rows. Many lists begin with a number that says nothing, so it is the first one with a text.</summary>
    public int NameColumn
    {
        get
        {
            if (Items.Length == 0) return 0;
            if (_name < 0) _name = Math.Max(0, Columns.FindIndex(column => column.Value(Items[0]) is string or StyledLine or TableCell { IsNumber: false }));
            return _name;
        }
    }

    /// <summary>The same rows in the order of a column, or in the order of the data for -1.</summary>
    public GridRows<T> Sorted(int column, bool descending)
    {
        GridRows<T> rows = Copy();
        (rows.SortedBy, rows.IsDescending) = (column < Columns.Count ? column : -1, descending);
        rows.Sort();
        return rows.Choose(rows.All());
    }

    /// <summary>Only the rows that fit this text.</summary>
    public GridRows<T> Filtered(string text)
    {
        string before = Fuzzy.Fold(FilterText), now = Fuzzy.Fold(text);
        GridRows<T> rows = Copy();
        rows.FilterText = text;
        rows.Words = now.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // One more letter can only take rows away, so the others are not looked at again.
        bool narrower = Fitting is null && before.Length > 0 && now.StartsWith(before, StringComparison.Ordinal);
        return rows.Choose(narrower ? Visible : rows.All());
    }

    /// <summary>Other rows, or the same ones with other values. The order and the filter stay.</summary>
    /// <param name="items">The rows.</param>
    /// <param name="columns">Their columns, when they say themselves which ones they have. Null: the same ones.</param>
    public GridRows<T> With(T[] items, List<TableColumn<T>>? columns = null)
    {
        GridRows<T> rows = Copy();
        (rows.Items, rows._texts) = (items, null);
        if (columns is not null)
        {
            rows.Needs = new(columns, [.. Enumerable.Range(0, columns.Count).Select(c => Same(columns, c, Columns) is >= 0 and var at ? Needs[at] : null)]);
            (rows.Columns, rows._name, rows.SortedBy) = (columns, -1, Same(Columns, SortedBy, columns));
        }

        rows.Sort();
        return rows.Choose(rows.All());
    }

    /// <summary>Where a column is among other ones, or -1. It is known by its name, or by its place, because the parts of a tuple have no names.</summary>
    public static int Same(List<TableColumn<T>> columns, int column, List<TableColumn<T>> others)
    {
        if (column < 0) return -1;
        string name = columns[column].Spec.Header.PlainText;
        return column < others.Count && others[column].Spec.Header.PlainText == name ? column
            : name.Length == 0 ? -1 : others.FindIndex(other => other.Spec.Header.PlainText == name);
    }

    private GridRows<T> Copy() => (GridRows<T>)MemberwiseClone();

    /// <summary>The numbers of all rows in their order.</summary>
    private int[] All() => _sorted ?? Numbers(Items.Length);

    private void Sort() => _sorted = SortedBy < 0 ? null : GridOrder.Sort(Array.ConvertAll(Items, item => Columns[SortedBy].Value(item)), IsDescending);

    /// <summary>Reads the texts of all rows, so that the first letter of the filter is as fast as the others.</summary>
    public void ReadTexts()
    {
        if (Fitting is null) Texts();
    }

    /// <summary>The place of a row among the visible ones, or -1.</summary>
    public int PlaceOf(int row) => Array.IndexOf(Visible, row);

    private GridRows<T> Choose(int[] from)
    {
        if (Words.Length == 0)
        {
            Visible = from;
            return this;
        }

        string[] texts = Fitting is null ? Texts() : [];
        string typed = FilterText.Trim();
        var found = new int[from.Length];
        int count = 0;
        foreach (int row in from)
        {
            if (Fitting is null ? Fits(texts[row]) : Fitting(Items[row], typed)) found[count++] = row;
        }

        Visible = found[..count];
        return this;
    }

    private bool Fits(string text)
    {
        foreach (string word in Words)
        {
            if (!text.Contains(word, StringComparison.Ordinal)) return false;
        }

        return true;
    }

    private string[] Texts()
    {
        if (_texts is not null) return _texts;
        var texts = new string[Items.Length];
        var text = new StringBuilder();
        for (int i = 0; i < texts.Length; i++)
        {
            if (SearchBy is not null)
            {
                texts[i] = Fuzzy.Fold(SearchBy(Items[i]) ?? string.Empty);
                continue;
            }

            text.Clear();
            // The sign between the cells is never typed, so a word is only found inside one cell.
            foreach (TableColumn<T> column in Columns) text.Append(TextOf(column, Items[i])).Append('\n');
            texts[i] = Fuzzy.Fold(text.ToString());
        }

        return _texts = texts;
    }

    /// <summary>The text of a cell as it is shown. A chart or another component is found by its value.</summary>
    public static string TextOf(TableColumn<T> column, T item)
    {
        object? shown = column.Shown is null ? column.Value(item) : column.Shown(item);
        return shown switch
        {
            string text => RowKit.Clean(text),
            StyledLine line => line.PlainText,
            TableCell { Block.AsText: { } line } => line.PlainText,
            TableCell { Block: null } cell => cell.Text,
            UiComponent or TableCell => column.Value(item) is { } value and not (UiComponent or TableCell) ? RowKit.CellText(value, column.Spec.Format) : string.Empty,
            _ => RowKit.CellText(shown, column.Spec.Format),
        };
    }

    /// <summary>True when a visible row goes on with a blank after these letters, so a typed blank belongs to the text.</summary>
    public bool GoesOn(string start)
    {
        if (Fitting is not null) return false;
        string[] texts = Texts();
        foreach (int row in Visible)
        {
            if (texts[row].Contains(start, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static int[] Numbers(int count)
    {
        var all = new int[count];
        for (int i = 0; i < count; i++) all[i] = i;
        return all;
    }
}
