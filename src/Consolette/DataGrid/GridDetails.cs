namespace Consolette;

// More about one row: beside the table, below it, or in its place, where also the longest entry can be read to its end.
public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private const int LeastDetails = 28, LeastRows = 12;

    private Func<T, UiComponent?>? _details;
    private bool _showsDetails, _openedDetails, _filteredLater;
    private bool _seesDetails = true, _cutsDetails; // whether the last picture had room for them, and for all of them
    private int _detailsHigh;
    private (int Columns, int Rows) _room = (0, int.MaxValue); // for the table and its details, in the last picture
    private Pager? _whole; // the details in the place of the table
    private string _wholeName = string.Empty;

    /// <summary>
    /// Shows more about the current row: any component, beside the table when there is room, else below it.
    /// <c>.Details(s => new KeyValueList().Add("Owner", s.Owner))</c>. Ctrl+D shows long ones on the whole window, and hides them.
    /// </summary>
    public TSelf Details(Func<T, UiComponent?> show)
    {
        _details = show ?? throw new ArgumentNullException(nameof(show));
        _showsDetails = true;
        return (TSelf)this;
    }

    /// <summary>
    /// The key for the details: first they stand beside the table or below it. When there is no room for them, or not for all of them, they come in its
    /// place. At last they are hidden.
    /// </summary>
    private protected void ToggleDetails()
    {
        View view = Seen;
        _filteredLater = false;
        if (_whole is null && view.Current >= 0 && (_showsDetails ? !_seesDetails || _cutsDetails : !HasRoom(view)))
        {
            _whole = new Pager(DetailsOf(view)) { EndKeys = [("Esc", "back"), .. OwnNames] };
            Move(now => now with { Read = now.Current });
            return;
        }

        _showsDetails = _openedDetails = _whole is null && !_showsDetails;
        LeaveWhole();
    }

    private void HideDetails() => (_showsDetails, _openedDetails, _filteredLater) = (false, false, false);

    /// <summary>The table comes back.</summary>
    private void LeaveWhole()
    {
        if (_whole is null) return;
        _whole = null;
        Move(view => view with { Read = -1 });
    }

    private bool HasRoom(View view) => _room.Rows >= LeastRows || HasRoomBeside(view, _room.Columns, out _);

    private bool HasRoomBeside(View view, int room, out int table)
    {
        table = TableWidth(view, room);
        return room - table - 3 >= LeastDetails;
    }

    /// <summary>True when Esc closes the details: they are on the screen, and opening them was the last step.</summary>
    private bool ClosesDetails => _openedDetails && _seesDetails && !(_filteredLater && (_filtering || Data.FilterText.Length > 0));

    /// <summary>True when Enter shows the details, and does not take the row.</summary>
    private protected virtual bool EnterShowsDetails => false;

    /// <summary>What the key for the details does now.</summary>
    private protected string DetailsName => _showsDetails && _seesDetails && _cutsDetails ? Said("all details") : Said("details");

    /// <summary>The key for the details, when there is something to see that nobody would look for.</summary>
    private (string Key, string What)[] DetailsKeys =>
        !EnterShowsDetails && _showsDetails && (!_seesDetails || _cutsDetails) ? [(TypingFilters ? "Ctrl+D" : "d", DetailsName)] : [];

    // ------------------------------------------------------------------ in the place of the table

    /// <summary>The number of the row that the keys of the program mean: the one that is read, else the one with the cursor. -1: there is none.</summary>
    private int RowFor(View view) => _whole is null ? view.Current : view.Read;

    /// <summary>A key goes to the text first, because the last line names its keys. Letters that mean nothing there do not start a filter.</summary>
    private bool PressInWhole(ConsoleKeyInfo key)
    {
        if (KeyBurst.IsPasted) return TakenByWhole(key);
        if (key is { Key: ConsoleKey.D, Modifiers: ConsoleModifiers.Control }) ToggleDetails();
        else if (key.KeyChar == 'q') LeaveWhole();
        else return false;
        return true;
    }

    private bool TakenByWhole(ConsoleKeyInfo key) => _whole is IKeyTaker text && text.TakeKey(key);

    /// <summary>The text has the keys and the rows, and its own last line. It stays also when the program takes the row out, so nobody loses what they read.</summary>
    private List<Row> Whole(View view, UiTheme theme, bool active, int room, int height)
    {
        if (view.Read >= 0)
        {
            T item = view.Rows.Items[view.Read];
            _whole!.Replace(DetailsOf(view.Rows, item));
            _wholeName = NameOf(item);
        }

        ((IKeyTaker)_whole!).HasFocus = active;
        _whole.ShowKeys(KeysWanted);
        return height < 4 ? _whole.Inside(room, height, theme) : Titled(_wholeName, _whole.Inside(room, height - 1, theme), room, theme);
    }

    // ------------------------------------------------------------------ beside the table and below it

    private List<Row> Beside(List<Row> rows, List<Row> details, int width, int free, bool still, UiTheme theme)
    {
        int height = still ? Math.Max(rows.Count, details.Count) : free;
        details = Shortened(details, height, theme);
        while (rows.Count < height) rows.Add([]);
        for (int i = 0; i < height; i++)
        {
            // A click behind the texts of a row means the row, up to the line.
            UiStyle blank = UiStyle.Plain.WithTarget(rows[i].Count > 0 ? rows[i][0].Style.Target : null);
            rows[i].Pad(width, blank).Put(" │ ", theme.BorderStyle).Put(i < details.Count ? details[i] : []);
        }

        return rows;
    }

    /// <summary>
    /// The details below the table. Their place grows with the highest ones but never gets smaller again, or the table would jump
    /// with every row.
    /// </summary>
    private List<Row> DetailsBelow(View view, UiTheme theme, int room, int most)
    {
        List<Row> rows = Titled(NameOf(view.Rows.Items[view.Current]), DetailsOf(view).RowsFor(room), room, theme);
        _detailsHigh = Math.Max(_detailsHigh, rows.Count);
        int high = most == int.MaxValue ? rows.Count : Math.Min(_detailsHigh, most);
        rows = Shortened(rows, high, theme);
        while (rows.Count < high) rows.Add([]);
        return rows;
    }

    /// <summary>At most so many rows. The last one says how many there are below it.</summary>
    private List<Row> Shortened(List<Row> rows, int most, UiTheme theme)
    {
        _cutsDetails = rows.Count > most;
        return _cutsDetails ? [.. rows.Take(most - 1), RowKit.Of(Said($"… {rows.Count - most + 1} more rows"), theme.MutedStyle)] : rows;
    }

    /// <summary>Rows below a line with a title.</summary>
    private static List<Row> Titled(string title, List<Row> rows, int room, UiTheme theme)
    {
        if (UI.Plain) return [.. RowKit.Wrap(title, theme.HeadingStyle, room), .. rows];
        Row line = RowKit.Of("── ", theme.BorderStyle).Put(RowKit.Shorten(title, Math.Max(1, room - 6)), theme.HeadingStyle).Put(" ", default);
        return [line.Put(RowKit.Repeat('─', room - line.Columns()), theme.BorderStyle), .. rows];
    }

    private UiComponent DetailsOf(View view) => DetailsOf(view.Rows, view.Rows.Items[view.Current]);

    /// <summary>What the program shows about a row, or the full texts of all columns.</summary>
    private UiComponent DetailsOf(GridRows<T> rows, T item)
    {
        if (_details is not null) return _details(item) ?? string.Empty;
        var all = new KeyValueList();
        foreach (TableColumn<T> column in rows.Columns) all.Add(column.Spec.Header.PlainText, GridRows<T>.TextOf(column, item));
        return all;
    }
}
