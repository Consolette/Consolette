using System.Globalization;

namespace Consolette;

// The grid of UI.Plain: every row is a sentence. It is answered with a line of text, or it stands in a window and the keys work.
public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private const int MostPlainRows = 40;

    private protected override string HowTo => Seen.Chosen is null ? Said("Type a name or a number.") : Said("Type names or numbers with commas between them.");

    /// <summary>"1. api-1, Region: London, Load: 41.5" for every row.</summary>
    private List<Row> PlainRowsOf(View view, UiTheme theme, int room)
    {
        var rows = new List<Row>();
        Grown<int> visible = view.Rows.Visible;
        for (int i = 0; i < Math.Min(visible.Length, MostPlainRows); i++)
        {
            Row number = RowKit.Of((visible[i] + 1).ToString(CultureInfo.InvariantCulture) + ". ", theme.MutedStyle);
            rows.AddRange(TextLayout.Wrap(number.Put(InWords(view, i, theme)), room));
        }

        if (visible.Length == 0) rows.AddRange(RowKit.Wrap(_whenEmpty ?? Said("nothing to choose"), theme.MutedStyle, room));
        if (visible.Length > MostPlainRows) rows.Add(RowKit.Of(Said($"... {visible.Length - MostPlainRows} more, type the beginning of a name"), theme.MutedStyle));
        return rows;
    }

    /// <summary>"api-1, Region: London, Load: 41.5, chosen": a row with everything that its signs and its colors say.</summary>
    private static Row InWords(View view, int place, UiTheme theme)
    {
        GridRows<T> data = view.Rows;
        int at = data.Visible[place];
        var row = new Row();
        for (int c = 0; c < data.Columns.Count; c++)
        {
            string text = GridRows<T>.TextOf(data.Columns[c], data.Items[at]);
            if (c == 0) row.Put(text, theme.TextStyle);
            else row.Put(", ", theme.MutedStyle).Put(PlainLooks.Pair(data.Columns[c].Spec.Header.PlainText, RowKit.Of(text, theme.TextStyle), theme));
        }

        if (view.Chosen?.Contains(at) == true) row.Put(", " + Said("chosen"), theme.SuccessStyle.Bold(false));
        return view.IsMarked(place) ? row.Put(", " + Said("marked"), theme.AccentStyle.Bold(false)) : row;
    }

    // ------------------------------------------------------------------ in a window

    /// <summary>The rows around the cursor, below them what the last line would say, and the details of the row.</summary>
    private List<Row> SaidRows(View view, UiTheme theme, bool active, int room)
    {
        GridRows<T> data = view.Rows;
        // The page keys go one row further than a page of a table has, because there is no row that everybody sees twice.
        (_page, _shownColumns, _room) = (PlainRows.Page + 1, data.Columns.Count, (room, int.MaxValue));
        if (_whole is not null) return Whole(view, theme, active, room, PlainRows.Page);

        int count = data.Visible.Length;
        (_top, int end) = PlainRows.PageOf(view.Place, count);
        List<Row> rows = _inHead ? [PlainRows.Marked(RowKit.Of(Said($"sort by {ColumnOf(data)}"), theme.TextStyle), theme)] : [];
        if (_top > 0) rows.Add(PlainRows.MoreAbove(_top, theme));
        for (int i = _top; i < end; i++) PlainRows.Add(rows, TextLayout.Wrap(InWords(view, i, theme), PlainRows.RoomFor(room)), active && !_inHead && i == view.Place, theme);
        if (end < count) rows.Add(PlainRows.MoreBelow(count - end, theme));
        if (count == 0) rows.AddRange(RowKit.Wrap(data.Items.Length == 0 ? _whenEmpty ?? Said("no data") : Said($"Nothing matches \"{data.FilterText.Trim()}\""), theme.MutedStyle, room));
        if (SaidStatus(view, theme) is { Count: > 0 } status) rows.AddRange(TextLayout.Wrap(status, room));

        (_seesDetails, _cutsDetails) = (true, false);
        if (_help) rows.AddRange([[], RowKit.Of(Said("Keys"), theme.HeadingStyle), .. KeyHelp.Own([.. AllKeys]).ShowAll().RowsFor(room)]);
        else if (_showsDetails && !InForm && view.Current >= 0)
        {
            List<Row> about = DetailsOf(view).RowsFor(room);
            _cutsDetails = about.Count > PlainRows.Page;
            rows.AddRange([[], RowKit.Of(Said("Details"), theme.HeadingStyle), .. PlainRows.Start(about, theme)]);
        }

        return rows;
    }

    /// <summary>The last line without its keys and without what is another one after every step, such as the number of the row.</summary>
    private Row SaidStatus(View view, UiTheme theme)
    {
        GridRows<T> data = view.Rows;
        var row = new Row();
        Add(_note);
        if (view.Anchor >= 0) Add(Said($"{Math.Abs(view.Far - view.Anchor) + 1:N0} marked"));
        Add(CountIn(view));
        string filter = _filtering ? _editor.Text : data.FilterText.Trim();
        if (_filtering || filter.Length > 0) Add($"{Said("filter:")} {filter}".TrimEnd());
        if (filter.Length > 0) Add(Said($"{data.Visible.Length:N0} of {data.Items.Length:N0}"));

        if (data.SortedBy >= 0) Add($"{Said("sorted by")} {data.Columns[data.SortedBy].Spec.Header.PlainText} {(data.IsDescending ? "▼" : "▲")}");
        if (view.News > 0) Add(Said("new rows")); // without their number, or every one of them would interrupt the reader
        else if (view.Sticks) Add(Said("following"));
        return row;

        void Add(string text)
        {
            if (text.Length > 0) row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(text, theme.TextStyle);
        }
    }
}
