using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Consolette;

/// <summary>
/// The base of <see cref="DataGrid{T}"/> and <see cref="MultiDataGrid{T}"/>: a table on the whole window that the user moves in,
/// sorts and filters by typing. Columns, formats and looks are the ones of a <see cref="Table"/>. Only the rows that are visible are
/// measured and drawn, so a hundred thousand rows feel like ten.
/// </summary>
public abstract partial class GridPrompt<TSelf, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T, TResult>
    : Prompt<TSelf, TResult> where TSelf : GridPrompt<TSelf, T, TResult>
{
    private List<TableColumn<T>> _columns = []; // a setting makes a new list, because another thread can be reading the old one
    private List<(Func<T, bool> When, Tone Tone)> _rowTones = [];
    private readonly LineEditor _editor = new();
    private TableStyle _style = TableStyle.Standard;
    private SelectStyle? _look;
    private Func<T, UiComponent?>? _details;
    private Tuple<string, bool>? _firstSort; // the head of the column, and whether the largest one comes first
    private string _firstFilter = string.Empty;

    private int _column;
    private bool _inHead, _filtering, _help, _showsDetails, _openedDetails, _filteredLater, _typingFilters = true;
    private Func<T, string, bool>? _fits;
    private Func<T, string>? _searchBy;

    private protected GridPrompt(IEnumerable<T> items, StyledLine? label, IInputReader? reader) : base(label, reader) =>
        _items = items ?? throw new ArgumentNullException(nameof(items));

    // ------------------------------------------------------------------ settings

    /// <summary>Adds a column. Without any column the grid has one for every public property.</summary>
    public TSelf Column(StyledLine header, Func<T, object?> value) => Column(header, value, _ => { });

    /// <summary>Adds a column with a text: <c>.Column("File", f => $"{f.Name} ({f.Length:bytes})")</c>.</summary>
    public TSelf Column(StyledLine header, Func<T, StyledLine?> text) => Column(header, text, _ => { });

    /// <summary>Adds a column with a text and sets how it looks.</summary>
    public TSelf Column(StyledLine header, Func<T, StyledLine?> text, Action<TableColumn<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Column(header, (Func<T, object?>)(item => text(item)?.AsValue), configure);
    }

    /// <summary>Adds a column and sets how it looks: <c>c => c.Format("0.0 '%'").ToneWhen(s => s.Load > 90, Tone.Error)</c>.</summary>
    public TSelf Column(StyledLine header, Func<T, object?> value, Action<TableColumn<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(configure);
        var column = new TableColumn<T>(header, value);
        configure(column);
        return AddColumn(column);
    }

    internal TSelf AddColumn(TableColumn<T> column)
    {
        _columns = [.. _columns, column];
        return Changed();
    }

    /// <summary>Colors a whole row when the condition is true. The first rule that fits wins.</summary>
    public TSelf RowTone(Func<T, bool> condition, Tone tone)
    {
        _rowTones = [.. _rowTones, (condition ?? throw new ArgumentNullException(nameof(condition)), tone)];
        return (TSelf)this;
    }

    /// <summary>Applies a look from <see cref="TableStyles"/>. All looks of a table work.</summary>
    public TSelf Style(TableStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return (TSelf)this;
    }

    /// <summary>Sets how the current row and the chosen rows are marked, see <see cref="SelectStyles"/>.</summary>
    public TSelf Style(SelectStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return (TSelf)this;
    }

    /// <summary>
    /// Shows more about the current row: any component, beside the table when there is room, else below it.
    /// <c>.Details(s => new KeyValueList().Add("Owner", s.Owner))</c>. Ctrl+D hides it.
    /// </summary>
    public TSelf Details(Func<T, UiComponent?> show)
    {
        _details = show ?? throw new ArgumentNullException(nameof(show));
        _showsDetails = true;
        return (TSelf)this;
    }

    /// <summary>Starts sorted by this column, smallest first.</summary>
    public TSelf SortBy(string header) => FirstSort(header, false);

    /// <summary>Starts sorted by this column, largest first.</summary>
    public TSelf SortByDescending(string header) => FirstSort(header, true);

    private TSelf FirstSort(string header, bool descending)
    {
        _firstSort = new(header ?? throw new ArgumentNullException(nameof(header)), descending);
        return Changed();
    }

    /// <summary>Starts with only the rows that contain all these words. The user can change it.</summary>
    public TSelf Filter(string words)
    {
        _firstFilter = words ?? string.Empty;
        return Changed();
    }

    /// <summary>
    /// False: letters are commands: s sorts, d shows the details, / filters, q closes. Otherwise typing filters at once, as in every list.
    /// </summary>
    public TSelf Filter(bool on)
    {
        _typingFilters = on;
        return (TSelf)this;
    }

    /// <summary>Decides itself which rows fit the typed text: <c>.Filter((server, typed) => server.Tags.Contains(typed))</c>.</summary>
    public TSelf Filter(Func<T, string, bool> fits)
    {
        _fits = fits ?? throw new ArgumentNullException(nameof(fits));
        return Changed();
    }

    /// <summary>Searches in this text and not in the texts of the columns: <c>.SearchBy(s => s.Name + " " + s.Owner)</c>.</summary>
    public TSelf SearchBy(Func<T, string> text)
    {
        _searchBy = text ?? throw new ArgumentNullException(nameof(text));
        return Changed();
    }

    // ------------------------------------------------------------------ the data

    /// <summary>The rows that are visible now, in their order.</summary>
    public IReadOnlyList<T> VisibleItems => VisibleIn(Newest());

    private static T[] VisibleIn(View view) => view.ItemsOf(view.Rows.Visible.Span);

    /// <summary>The row the user is on.</summary>
    public T? CurrentItem => Newest() is { Current: >= 0 and var row } view ? view.Rows.Items[row] : default;

    /// <summary>The number of the current row in the data, or -1.</summary>
    private protected int Current => Seen.Current;

    /// <summary>Whether the user has chosen this row. Null: only one row can be taken, so there are no check marks.</summary>
    private bool? IsChosen(int row) => Seen.Chosen?.Contains(row);

    /// <summary>These rows with the first order and the first filter.</summary>
    private GridRows<T> First(Grown<T> items)
    {
        List<TableColumn<T>> columns = _columns.Count > 0 ? _columns : TableDefaults.Columns(items.Segment);
        var rows = new GridRows<T>(items, columns) { SearchBy = _searchBy, Fitting = _fits, WaitsForColumns = items.Length == 0 && ColumnsComeWithRows };
        if (_firstSort is (string header, bool descending) && !rows.WaitsForColumns)
        {
            int column = columns.FindIndex(c => c.Spec.Header.PlainText == header || c.Spec.Property == header);
            if (column < 0) throw new InvalidOperationException($"The grid has no column \"{header}\". It has {string.Join(", ", columns.Select(c => $"\"{c.Spec.Header.PlainText}\""))}.");
            rows = rows.Sorted(column, descending);
        }

        return _firstFilter is { Length: > 0 } words ? rows.Filtered(words) : rows;
    }

    /// <summary>Other rows, or the same ones with other values, in the order and with the filter of before.</summary>
    /// <param name="before">The rows of before.</param>
    /// <param name="items">All rows now.</param>
    /// <param name="onlyMore">The first ones are the ones of before.</param>
    private GridRows<T> Next(GridRows<T> before, Grown<T> items, bool onlyMore)
    {
        if (items.Length > 0 && ColumnsComeWithRows)
        {
            if (before.WaitsForColumns) return First(items).Filtered(before.FilterText);
            if (!onlyMore || !HasColumnsOf(before, items.Segment[before.Items.Length..])) return before.With(items, TableDefaults.Columns(items.Segment));
        }

        return onlyMore ? before.Longer(items) : before.With(items);
    }

    /// <summary>Whether these rows bring no new column. What is only an <c>object</c> can be anything, so there nobody knows it before all are looked at.</summary>
    private static bool HasColumnsOf(GridRows<T> rows, ArraySegment<T> more)
    {
        if (typeof(T) == typeof(object)) return false;
        List<TableColumn<T>> columns = TableDefaults.Columns(more);
        for (int c = 0; c < columns.Count; c++)
        {
            if (GridRows<T>.Same(columns, c, rows.Columns) < 0) return false;
        }

        return true;
    }

    private bool ColumnsComeWithRows => _columns.Count == 0 && TableDefaults.ComeWithRows<T>();

    /// <summary>Everything that the user has done before is over.</summary>
    private void Begin(View view)
    {
        (_top, _left, _inHead, _filtering, _help) = (0, 1, false, false, false);
        (_switched, _note) = (false, string.Empty);
        _column = view.Rows.SortedBy >= 0 ? view.Rows.SortedBy : Math.Min(_column, view.Rows.Columns.Count - 1);
        _editor.Set(view.Rows.FilterText);
    }

    /// <summary>The row where the cursor stands at first, or -1.</summary>
    private protected virtual int StartRow(Grown<T> items) => -1;

    /// <summary>The numbers of the rows that have a check mark at first. Null in a grid without check marks.</summary>
    private protected virtual HashSet<int>? ChosenAtStart(Grown<T> items) => null;

    /// <summary>A short text for a row: its first text.</summary>
    private protected string NameOf(T item)
    {
        GridRows<T> rows = Data;
        return RowKit.Clean(GridRows<T>.TextOf(rows.Columns[rows.NameColumn], item)).ReplaceLineEndings(" ");
    }

    /// <summary>The rows as a normal table, for a pipe or a file.</summary>
    private protected DataTable<T> ToTable()
    {
        View newest = Newest();
        DataTable<T> table = new DataTable<T>(() => VisibleIn(newest), newest.Rows.Columns, _rowTones).Style(_style);
        return LabelText.Length > 0 ? table.Title(LabelText) : table;
    }

    // ------------------------------------------------------------------ keys

    /// <summary>What Space does. Here it goes on by one page.</summary>
    private protected virtual void Space() => Go(Seen.Place + Math.Max(1, _page - 1));

    /// <summary>What Enter does on a row.</summary>
    private protected virtual void Take() => base.Enter();

    /// <summary>True when letters filter at once, as in every list.</summary>
    private protected bool TypingFilters => _typingFilters;

    /// <summary>True when q closes the table as long as nothing is typed.</summary>
    private protected virtual bool ClosesWithQ => !TypingFilters;

    /// <summary>True when Enter also takes the row while the user still types the filter.</summary>
    private protected virtual bool TakesWhileFiltering => TypingFilters;

    private protected void ToggleDetails()
    {
        _showsDetails = _openedDetails = !_showsDetails;
        _filteredLater = false;
    }

    /// <summary>True when Esc closes the details: they are on the screen, and opening them was the last step.</summary>
    private bool ClosesDetails => _openedDetails && _seesDetails && !(_filteredLater && (_filtering || Data.FilterText.Length > 0));

    private protected override bool UsesWindow => true;

    private protected override void Enter()
    {
        if (_help) _help = false;
        else if (_inHead) Sort();
        else if (_filtering && !TakesWhileFiltering) _filtering = false;
        else Take();
    }

    private protected override bool Escaped()
    {
        if (_help || _inHead)
        {
            (_help, _inHead) = (false, false);
            return true;
        }

        if (ClosesDetails)
        {
            ToggleDetails();
            return true;
        }

        if (!_filtering && Data.FilterText.Length == 0) return false;
        _editor.Set(string.Empty);
        ChangeFilter();
        _filtering = false;
        return true;
    }

    /// <summary>A paste goes into the filter. Where letters are commands it does nothing.</summary>
    private protected override PasteUse Paste => _filtering || TypingFilters ? PasteUse.Typed : PasteUse.Nothing;

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (_help)
        {
            _help = false;
            return true;
        }

        if (MarksRows(key)) return true;
        View view = Seen;
        int page = Math.Max(1, _page - 1);
        switch (key.Key)
        {
            // In a form the arrows go on to the next field at the ends of the table.
            case ConsoleKey.UpArrow when InForm && view.Place == 0: return false;
            case ConsoleKey.DownArrow when InForm && view.Place == view.Last: return false;
            case ConsoleKey.UpArrow: Up(); return true;
            case ConsoleKey.DownArrow: Down(); return true;
            case ConsoleKey.PageUp: Go(view.Place - page); return true;
            case ConsoleKey.PageDown: Go(view.Place + page); return true;
            case ConsoleKey.Home when !InText: Go(0); return true;
            case ConsoleKey.End when !InText: Go(view.Last); return true;
            case ConsoleKey.LeftArrow when !InText: _column = Math.Max(0, _column - 1); return true;
            case ConsoleKey.RightArrow when !InText: _column = Math.Min(view.Rows.Columns.Count - 1, _column + 1); return true;
        }

        if (Chord(key) || MarksAll(key)) return true;
        return _filtering || (TypingFilters && BeginsText(key)) ? Typed(key) : Command(key);
    }

    private protected override int WheelSteps => 3;

    private const int FirstHead = ClickMap.Nothing - 1; // a click on the first column; the second one has one less

    private Grown<T>? _clickable; // the rows of the last picture that can be clicked

    /// <summary>
    /// A click goes to a row, and in a table with check marks it switches it. Two quick clicks are Enter; where Enter does nothing they are two
    /// clicks. With Shift everything up to this row is marked. A click on a head sorts.
    /// </summary>
    private protected override bool Clicked(UiClick click)
    {
        if (_help)
        {
            _help = false;
            return true;
        }

        if (_editor.Click(click)) return true;
        View view = Seen;
        if (click.Item <= FirstHead)
        {
            if (FirstHead - click.Item >= view.Rows.Columns.Count) return false;
            _column = FirstHead - click.Item;
            Sort();
            return true;
        }

        if (PlaceOf(click.Item) is not (>= 0 and var place)) return false;
        bool used = place != view.Place || _inHead || view.Anchor >= 0;
        _inHead = false;
        if ((click.Modifiers & ConsoleModifiers.Shift) != 0)
        {
            Move(now => now.Mark(now.Anchor < 0 ? now.Place : now.Anchor, place) is var marked ? marked with { Held = marked.Anchor } : now);
            return true;
        }

        Move(now => now.At(place) with { Held = place });
        if (IsChosen(click.Item) is { } chosen)
        {
            Space();
            _switched = IsChosen(click.Item) != chosen;
            used = true;
        }
        else if (click.IsDouble)
        {
            LetGo();
            if (!TakesWhileFiltering) _filtering = false;
            if (TakeEnter()) return true;
        }

        if (_onClick is not { } action) return used;
        T item = view.Rows.Items[click.Item];
        Work(() => action(item));
        return true;
    }

    /// <summary>The place of a row that was hit in the last picture, or -1.</summary>
    private int PlaceOf(int item) => item >= 0 && Data is var rows && ReferenceEquals(rows.Items, _clickable) ? rows.PlaceOf(item) : -1;

    /// <summary>The user writes the filter, so the arrows to the sides and Home and End move in this text.</summary>
    private bool InText => _filtering && !_inHead;

    /// <summary>The commands that work also while letters filter.</summary>
    private protected virtual bool Chord(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.F1 && !InForm)
        {
            _help = true;
            return true;
        }

        if (!TypingFilters || key.Modifiers != ConsoleModifiers.Control) return false;
        switch (key.Key)
        {
            case ConsoleKey.S: Sort(); return true;
            case ConsoleKey.D when !InForm: ToggleDetails(); return true;
            default: return false;
        }
    }

    /// <summary>
    /// True for a key that starts to type a filter. A blank, /, ? and in a table that is only shown q are commands as long as nothing is typed.
    /// </summary>
    private bool BeginsText(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Backspace) return Data.FilterText.Length > 0;
        bool alt = (key.Modifiers & ConsoleModifiers.Alt) != 0, control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        if (key.KeyChar <= ' ' || key.KeyChar == '\x7f' || alt != control) return false;
        return Data.FilterText.Length > 0 || KeyBurst.IsPasted || !(key.KeyChar is '/' or '?' || (key.KeyChar == 'q' && ClosesWithQ));
    }

    private bool Typed(ConsoleKeyInfo key)
    {
        if (!_filtering || _inHead) StartFilter();
        if (key.Key == ConsoleKey.Backspace && _editor.Text.Length == 0)
        {
            _filtering = false;
            return true;
        }

        int before = _editor.Changes;
        if (!_editor.Press(key)) return false;
        if (_editor.Changes != before && !KeyBurst.IsPasted) ChangeFilter();
        return true;
    }

    private protected override void Pasted() => ChangeFilter();

    private protected virtual bool Command(ConsoleKeyInfo key)
    {
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0)
        {
            if (key.Key != ConsoleKey.F) return false;
            StartFilter();
            return true;
        }

        switch (key.KeyChar)
        {
            case '/': StartFilter(); break;
            case ' ': Space(); break;
            case '?' when !InForm: _help = true; break;
            case 'q' when !InForm && ClosesWithQ: Cancel(); break;
            case not '\0' when TypingFilters: return false; // the other letters are typed
            case 's': Sort(); break;
            case 'j': Down(); break;
            case 'k': Up(); break;
            case 'g': Go(0); break;
            case 'G': Go(Seen.Last); break;
            case 'd' when !InForm: ToggleDetails(); break;
            default: return false;
        }

        return true;
    }

    private void Up()
    {
        // The heads of the columns are above the first row.
        bool toHead = Seen.Place == 0 && !InForm && (!_filtering || TypingFilters);
        Go(Seen.Place - 1);
        _inHead = toHead;
    }

    private void Down()
    {
        if (_inHead) _inHead = false;
        else Go(Seen.Place + 1);
    }

    /// <summary>The cursor goes there. Nothing is marked any more.</summary>
    private void Go(int place)
    {
        Move(view => view.At(place));
        _inHead = false;
    }

    private void StartFilter()
    {
        (_filtering, _filteredLater, _inHead) = (true, true, false);
        Data.ReadTexts();
    }

    /// <summary>Once: smallest first. Twice: largest first. Again: the order of the data.</summary>
    private void Sort()
    {
        Move(view =>
        {
            bool again = view.Rows.SortedBy == _column;
            return (view with { Rows = again && view.Rows.IsDescending ? view.Rows.Sorted(-1, false) : view.Rows.Sorted(_column, again) }).At(0);
        });
        _top = 0;
    }

    private void ChangeFilter()
    {
        _filteredLater = true;
        Move(view => view.Filtered(_editor.Text));
    }

    private protected override void Clear() => Changed();

    // ------------------------------------------------------------------ answers from a pipe

    /// <summary>Finds a row by its name, by the start of it when only one fits, or by its number.</summary>
    private protected string? Find(string text, out int found)
    {
        string[] names = [.. Data.Items.Segment.Select(NameOf)];
        string name = text.Trim();
        found = Array.IndexOf(names, name);
        if (found < 0) found = Array.FindIndex(names, other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase));
        if (found >= 0 || name.Length == 0) return found >= 0 ? null : Said("Please use the name of a row.");
        string start = Fuzzy.Fold(name);
        int[] some = [.. Enumerable.Range(0, names.Length).Where(row => Fuzzy.Fold(names[row]).StartsWith(start, StringComparison.Ordinal)).Take(2)];
        if (some.Length == 1) found = some[0];
        else if (int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= 1 && number <= names.Length) found = number - 1;
        return found >= 0 ? null : Said($"Please use one of these: {string.Join(", ", names.Take(8)) + (names.Length > 8 ? ", …" : string.Empty)}.");
    }

    private protected void GoToRow(int row) => Move(view => view with { Place = Math.Max(0, view.Rows.PlaceOf(row)) });
}
