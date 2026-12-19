using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Consolette;

/// <summary>
/// The data of a grid: which rows are visible and in which order. The texts of all rows are read once, when the
/// user begins to filter, so every further letter only compares texts.
/// </summary>
internal sealed class GridRows<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T[] items, List<TableColumn<T>> columns)
{
    private string[]? _texts;

    /// <summary>The text that is searched. Null: the texts of all cells.</summary>
    public Func<T, string>? SearchBy { get; init; }

    /// <summary>The program decides itself which rows fit the typed text.</summary>
    public Func<T, string, bool>? Fitting { get; init; }

    private int[]? _sorted;

    /// <summary>The numbers of the rows that are visible, in their order.</summary>
    public int[] Visible { get; private set; } = Numbers(items.Length);

    public T[] Items => items;

    public List<TableColumn<T>> Columns => columns;

    /// <summary>The column that decides the order, or -1 for the order of the data.</summary>
    public int SortedBy { get; private set; } = -1;

    public bool IsDescending { get; private set; }

    public string FilterText { get; private set; } = string.Empty;

    /// <summary>The words of the filter without upper case and accents.</summary>
    public string[] Words { get; private set; } = [];

    public void Sort(int column, bool descending)
    {
        if (column < 0 || column >= columns.Count) column = -1;
        (SortedBy, IsDescending) = (column, descending);
        if (column < 0)
        {
            _sorted = null;
        }
        else
        {
            Func<T, object?> value = columns[column].Value;
            _sorted = GridOrder.Sort(Array.ConvertAll(items, item => value(item)), descending);
        }

        Choose(_sorted ?? Numbers(items.Length));
    }

    public void Filter(string text)
    {
        string before = Fuzzy.Fold(FilterText), now = Fuzzy.Fold(text);
        FilterText = text;
        Words = now.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // One more letter can only take rows away, so the others are not looked at again.
        bool narrower = Fitting is null && before.Length > 0 && now.StartsWith(before, StringComparison.Ordinal);
        Choose(narrower ? Visible : _sorted ?? Numbers(items.Length));
    }

    /// <summary>Reads the texts of all rows, so that the first letter of the filter is as fast as the others.</summary>
    public void ReadTexts()
    {
        if (Fitting is null) Texts();
    }

    /// <summary>The place of a row among the visible ones, or -1.</summary>
    public int PlaceOf(int row) => Array.IndexOf(Visible, row);

    private void Choose(int[] from)
    {
        if (Words.Length == 0)
        {
            Visible = from;
            return;
        }

        string[] texts = Fitting is null ? Texts() : [];
        string typed = FilterText.Trim();
        var found = new int[from.Length];
        int count = 0;
        foreach (int row in from)
        {
            if (Fitting is null ? Fits(texts[row]) : Fitting(items[row], typed)) found[count++] = row;
        }

        Visible = found[..count];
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
        var texts = new string[items.Length];
        var text = new StringBuilder();
        for (int i = 0; i < texts.Length; i++)
        {
            if (SearchBy is not null)
            {
                texts[i] = Fuzzy.Fold(SearchBy(items[i]) ?? string.Empty);
                continue;
            }

            text.Clear();
            // The sign between the cells is never typed, so a word is only found inside one cell.
            foreach (TableColumn<T> column in columns) text.Append(TextOf(column, items[i])).Append('\n');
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
            TableCell { Block: StyledLine line } => line.PlainText,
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
