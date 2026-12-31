using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

// The picture of a grid: a small table made of the rows that are visible now, drawn by the table itself, with the marks
// of the user on top of it. Everything here works with the one view that the picture got at its beginning.
public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private const int RowsOfAPicture = 10, WidestColumn = 80, WidestPicture = 20, LeastDetails = 28;

    /// <summary>What a table needs besides its cells.</summary>
    /// <param name="First">The rows of a table with one row of data.</param>
    /// <param name="Step">The rows that every further row of data takes.</param>
    /// <param name="Edge">The columns that a table with one column needs besides the text.</param>
    /// <param name="Between">The columns between two texts.</param>
    private readonly record struct Costs(int First, int Step, int Edge, int Between);

    private readonly Dictionary<(TableStyle, bool), Costs> _costs = [];
    private int _top, _left = 1, _page = RowsOfAPicture, _detailsHigh, _shownColumns;

    /// <summary>The keys that nobody can guess, for the last line. The most important ones come first.</summary>
    private protected abstract (string Key, string What)[] MainKeys { get; }

    /// <summary>More keys for the list that ? shows.</summary>
    private protected virtual (string Key, string What)[] MoreKeys => [("Ctrl+A", "mark all rows")];

    /// <summary>What stands at the start of the last line, for example "3 chosen".</summary>
    private protected virtual string CountIn(View view) => string.Empty;

    private SelectStyle Marks => _look ?? (_style.Ascii ? SelectStyles.Ascii : UI.Prompts.ListStyle);

    private protected override PromptStyle OwnLook => Marks.Question ?? base.OwnLook;

    private protected override bool IsAscii => _style.Ascii || Marks.Ascii || base.IsAscii;

    private protected override string Aside => string.Empty;

    internal override IEnumerable<UiComponent> Nested => [ToTable()];

    // A grid fills the window or the area it stands in. Without one it is a picture of the first rows.
    internal override bool WantsHeight => !UiScreen.IsForPipe;

    private protected override List<Row> Layout(int width, UiTheme theme) => UiScreen.IsForPipe ? ToTable().RowsFor(width) : base.Layout(width, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) =>
        UiScreen.IsForPipe ? ToTable().RowsFor(width) : ((IQuestion)this).Picture(width, height, string.Empty, -1);

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        _own.Check(TypingFilters);
        _screen = UiScreen.Drawing;
        View view = TakeOver();
        return With(theme,
            field: InForm && _filtering ? room => FilterLine(theme, active, room) : null,
            body: (room, left) => UI.Plain ? PlainRowsOf(view, theme, room) : Body(view, theme, active, room, left));
    }

    private List<Row> Body(View view, UiTheme theme, bool active, int room, int left)
    {
        bool still = left == int.MaxValue, fills = !still && !InForm;
        int free = still ? int.MaxValue : left;
        bool status = !InForm && left >= 3;
        if (status && !still) free--;
        bool airy = fills && !IsBare && free >= 15; // room for an empty row below the title
        if (airy) free--;

        List<Row> below = [];
        if (_help && fills) below = Titled(Said("Keys"), KeyHelp.Own([.. AllKeys]).ShowAll().RowsFor(room), room, theme);
        List<Row> rows;
        if (_showsDetails && !InForm && !_help && view.Current >= 0)
        {
            int table = TableWidth(view, room), beside = room - table - 3;
            if (beside >= LeastDetails) rows = Beside(Sheet(view, theme, active, table, free), DetailsOf(view).RowsFor(beside), table, free, still, theme);
            else
            {
                if (still || free >= 12) below = DetailsBelow(view, theme, room, still ? int.MaxValue : free / 2);
                rows = Sheet(view, theme, active, room, still ? free : free - below.Count);
            }
        }
        else
        {
            if (below.Count > 0 && free - below.Count < 4) below = [.. below.Take(free)];
            rows = below.Count >= free ? [] : Sheet(view, theme, active, room, still ? free : free - below.Count);
        }

        while (fills && rows.Count + below.Count < free) rows.Add([]);
        rows.AddRange(below);
        if (airy) rows.Insert(0, []);
        if (status) rows.Add(!fills || room < 12 ? Status(view, theme, active, room)
            : RowKit.Of(" ", default).Put(Status(view, theme, active, room - 2)).Pad(room).On(theme.Surface));
        else if (InForm && active && _note.Length > 0) rows.Add(RowKit.Of(RowKit.Shorten(_note, room), theme.MutedStyle));
        return rows;
    }

    private static List<Row> Beside(List<Row> rows, List<Row> details, int width, int free, bool still, UiTheme theme)
    {
        int height = still ? Math.Max(rows.Count, details.Count) : free;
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
        if (rows.Count > high)
        {
            int hidden = rows.Count - high + 1;
            rows = [.. rows.Take(high - 1), RowKit.Of(Said($"… {hidden} more rows"), theme.MutedStyle)];
        }

        while (rows.Count < high) rows.Add([]);
        return rows;
    }

    /// <summary>Rows below a line with a title.</summary>
    private static List<Row> Titled(string title, List<Row> rows, int room, UiTheme theme)
    {
        Row line = RowKit.Of("── ", theme.BorderStyle).Put(RowKit.Shorten(title, Math.Max(1, room - 6)), theme.HeadingStyle).Put(" ", default);
        return [line.Put(RowKit.Repeat('─', room - line.Columns()), theme.BorderStyle), .. rows];
    }

    /// <summary>What the program shows about the current row, or the full texts of all columns.</summary>
    private UiComponent DetailsOf(View view)
    {
        T item = view.Rows.Items[view.Current];
        if (_details is not null) return _details(item) ?? string.Empty;
        var all = new KeyValueList();
        foreach (TableColumn<T> column in view.Rows.Columns) all.Add(column.Spec.Header.PlainText, GridRows<T>.TextOf(column, item));
        return all;
    }

    // ------------------------------------------------------------------ the table

    /// <summary>The rows of the table with everything beside them, at most <paramref name="free"/> of them.</summary>
    private List<Row> Sheet(View view, UiTheme theme, bool active, int room, int free)
    {
        GridRows<T> data = view.Rows;
        int count = data.Visible.Length;
        (TableStyle style, bool header, Costs costs) = LookFor(count, room, free);
        _page = Math.Max(1, free == int.MaxValue ? RowsOfAPicture : 1 + (free - costs.First) / costs.Step);
        int shown = Math.Min(_page, count);
        if (view.Place < _top) _top = view.Place;
        if (view.Place >= _top + shown) _top = view.Place - shown + 1;
        _top = Math.Clamp(_top, 0, count - shown);

        TableCell[][] cells = [.. data.Visible.AsSpan(_top, shown).ToArray().Select(row => Cells(data, data.Items[row]))];
        int gutter = Gutter(view, room), bar = count > shown && room >= 12 ? 2 : 0;
        (List<int> columns, int[] widths) = Choose(data, Math.Max(1, room - gutter - bar), costs);
        _shownColumns = columns.Count;

        var table = new Table().Style(style).ShowHeader(header);
        for (int i = 0; i < columns.Count; i++) table.AddColumn(Fixed(data, columns[i], widths[i]));
        for (int i = 0; i < shown; i++)
        {
            TableCell[] row = cells[i];
            table.Row([.. columns.Select(c => (object)row[c])]);
            T item = data.Items[data.Visible[_top + i]];
            if (_rowTones.Find(rule => rule.When(item)) is { When: not null } rule) table.Highlight(rule.Tone);
        }

        (List<Row> lines, int width, Table.Places places) = table.DrawPart(Math.Max(1, room - gutter - bar), _top);
        if (header && active && !InForm && places.Head >= 0 && data.Columns.Count > 1) MarkHead(lines, places, columns.IndexOf(_column), theme);
        bool clicks = UiScreen.TakesClicks(this) || ((_onClick is not null || _menu is not null) && UiScreen.IsForMouse && UiScreen.Asked is null);
        if (clicks && header && places.Head >= 0) lines[places.Head] = ClickableHead(lines[places.Head], places, columns);
        UiStyle hit = RowMarks.Hit(theme);
        for (int i = 0; i < places.Rows.Count; i++)
        {
            int y = places.Rows[i];
            lines[y] = RowMarks.Find(lines[y], data.Words, hit);
            bool current = _top + i == view.Place && !_inHead;
            if (view.IsMarked(_top + i) && !(current && Marks.Filled)) lines[y] = MarkedRow(lines[y].Pad(width), places.Side, width, theme);
            else if (current) lines[y] = CurrentRow(lines[y].Pad(width), places.Side, width, active, theme);
        }

        if (gutter > 0)
        {
            for (int y = 0; y < lines.Count; y++) lines[y] = SignsAt(view, places.Rows.IndexOf(y), gutter, active, theme).Put(lines[y]);
        }

        if (clicks)
        {
            _clickable = data.Items;
            for (int i = 0; i < places.Rows.Count; i++) lines[places.Rows[i]] = Clickable(lines[places.Rows[i]], data.Visible[_top + i]);
        }

        if (bar > 0 && places.Rows.Count > 0)
        {
            int first = places.Rows[0];
            RowMarks.Bar(lines.GetRange(first, places.Rows[^1] - first + 1), Math.Min(gutter + width + 1, room - 1), _top, shown, count, theme, IsAscii || theme.Glyphs == ThemeGlyphs.Ascii);
        }

        if (count == 0) lines.Add(RowKit.Of(RowKit.Space(gutter) + (data.Items.Length == 0 ? _whenEmpty ?? Said("(no data)") : Said($"Nothing matches \"{data.FilterText.Trim()}\"")), theme.MutedStyle));
        return lines.Count > free ? lines.GetRange(0, Math.Max(1, free)) : lines;
    }

    /// <summary>The row the user is on.</summary>
    private Row CurrentRow(Row line, int side, int width, bool active, UiTheme theme)
    {
        UiColor color = active ? Marks.Tone.Color(theme) : theme.BorderStyle.Foreground;
        Row inside = line.Take(side, width - side);
        inside = Marks.Filled ? inside.OnStyle(RowKit.Filled(color)) : RowMarks.Paint(inside, _ => UiStyle.Plain.On(theme.Selection));
        return line.Take(0, side).Put(inside).Put(line.Take(width - side, width));
    }

    /// <summary>A marked row looks like a marked text. The sign beside it still says where the user is.</summary>
    private static Row MarkedRow(Row line, int side, int width, UiTheme theme)
    {
        Row inside = line.Take(side, width - side);
        for (int i = 0; i < inside.Count; i++) inside[i] = inside[i] with { Style = inside[i].Style.AsMarked(theme) };
        return line.Take(0, side).Put(inside).Put(line.Take(width - side, width));
    }

    /// <summary>The column that s sorts has a line below its name. When the user is in the header it is filled.</summary>
    private void MarkHead(List<Row> lines, Table.Places places, int column, UiTheme theme)
    {
        if (column < 0) return;
        Row line = lines[places.Head];
        int from = places.Left[column], to = from + places.Widths[column];
        line = line.Pad(to);
        Row name = line.Take(from, to);
        if (_inHead) name = name.OnStyle(RowKit.Filled(Marks.Tone.Color(theme)).Bold());
        else
        {
            string text = string.Concat(name.Select(part => part.Text));
            int start = text.Length - text.TrimStart().Length, end = text.TrimEnd().Length;
            name = RowMarks.Paint(name, i => i >= start && i < end ? UiStyle.Plain.Underline() : null);
        }

        lines[places.Head] = line.Take(0, from).Put(name).Put(line.Take(to, int.MaxValue));
    }

    /// <summary>The name of a column and the blanks around it are one place to click.</summary>
    private Row ClickableHead(Row line, Table.Places places, List<int> columns)
    {
        var marked = new Row();
        int done = 0;
        for (int i = 0; i < columns.Count; i++)
        {
            int from = places.Left[i], to = from + places.Widths[i];
            line = line.Pad(to);
            marked.Put(line.Take(done, from)).Put(Clickable(line.Take(from, to), FirstHead - columns[i]));
            done = to;
        }

        return marked.Put(line.Take(done, int.MaxValue));
    }

    /// <summary>
    /// A place to click. A program that reads the keys itself hands on no clicks, so there the place brings the click to the grid, like every
    /// component with <c>OnClick</c>.
    /// </summary>
    private Row Clickable(Row row, int item)
    {
        IKeyTaker grid = this;
        if (UiScreen.TakesClicks(grid)) return ClickMap.Mark(row, grid, item);
        return ClickMap.Mark(row, new ComponentSpot
        {
            Outer = UiScreen.Around,
            Run = _onClick is null ? null : () =>
            {
                grid.TakeClick(new UiClick(item));
                return Task.CompletedTask;
            },
            Menu = _menu is null || item < 0 ? null : (_, at) => grid.TakeClick(new UiClick(item) { MenuAt = at }),
        });
    }

    /// <summary>The arrow and the check mark beside a row of the table; blanks beside its lines.</summary>
    private Row SignsAt(View view, int index, int gutter, bool active, UiTheme theme)
    {
        if (index < 0) return RowKit.Of(RowKit.Space(gutter), default);
        SelectStyle look = Marks;
        bool current = _top + index == view.Place && !_inHead;
        UiStyle color = active ? look.Tone.Style(theme).Bold(false) : theme.TextStyle;
        Row row = RowKit.Of(current ? look.Pointer : look.Rest, current ? color.Bold() : theme.BorderStyle).Pad(PointerWidth);
        if (view.Chosen?.Contains(view.Rows.Visible[_top + index]) is { } chosen)
            row.Put(chosen ? look.Checks.On : look.Checks.Off, chosen ? theme.SuccessStyle.Bold(false) : theme.MutedStyle);
        return row.Pad(gutter).Take(0, gutter);
    }

    private int PointerWidth => Math.Max(CharacterWidth.Width(Marks.Pointer), CharacterWidth.Width(Marks.Rest));

    private int Gutter(View view, int room) => room < 8 ? 0
        : PointerWidth + (view.Rows.Items.Length > 0 && view.Chosen is not null ? CharacterWidth.Width(Marks.Checks.On) + 1 : 0);

    // ------------------------------------------------------------------ which look fits

    /// <summary>
    /// The look the program chose. In a low or narrow window a simple one takes its place, first without a frame, then
    /// without the line below the header, then without a header, because the rows are more important.
    /// </summary>
    private (TableStyle Style, bool Header, Costs Costs) LookFor(int count, int room, int free)
    {
        count = Math.Max(1, count);
        Costs own = CostsOf(_style, true);
        bool narrow = room < 24 && own.Edge > 0;
        if (free == int.MaxValue ? !narrow : !narrow && RowsIn(own) >= Math.Min(4, count)) return (_style, true, own);

        TableStyle simple = TableStyles.Airy with { Ascii = _style.Ascii, HeaderTone = _style.HeaderTone, HeaderColor = _style.HeaderColor };
        Costs costs = CostsOf(simple, true);
        if (free == int.MaxValue || RowsIn(costs) >= Math.Min(3, count)) return (simple, true, costs);
        simple = simple with { Head = LineKind.None };
        costs = CostsOf(simple, true);
        return RowsIn(costs) >= Math.Min(2, count) ? (simple, true, costs) : (simple, false, CostsOf(simple, false));

        int RowsIn(Costs costs) => free < costs.First ? 0 : 1 + (free - costs.First) / costs.Step;
    }

    /// <summary>Asks the table itself, so every look works here too, also the ones that programs make.</summary>
    private Costs CostsOf(TableStyle style, bool header)
    {
        if (_costs.TryGetValue((style, header), out Costs costs)) return costs;
        (int width, int height) = Sample(1, 1);
        costs = new Costs(height, Math.Max(1, Sample(1, 2).Height - height), width - 3, Sample(2, 1).Width - width - 3);
        return _costs[(style, header)] = costs;

        (int Width, int Height) Sample(int columns, int rows)
        {
            Table table = new Table().Style(style).ShowHeader(header).KeepColumns();
            for (int i = 0; i < columns; i++) table.Column("abc");
            for (int i = 0; i < rows; i++) table.Row([.. Enumerable.Repeat<object?>("abc", columns)]);
            return table.Measure(1000);
        }
    }

    // ------------------------------------------------------------------ columns

    /// <summary>The cells of a row. A component in a cell shows its first line.</summary>
    private static TableCell[] Cells(GridRows<T> data, T item)
    {
        List<TableColumn<T>> columns = data.Columns;
        int[] natural = NeedsOf(data).Widths;
        var cells = new TableCell[columns.Count];
        for (int c = 0; c < cells.Length; c++)
        {
            cells[c] = DataTable<T>.Cell(columns[c], item);
            cells[c].Settle(columns[c].Spec.Decimals ?? 0, columns[c].Spec.Format);
            natural[c] = Math.Max(natural[c], WidthOf(cells[c]));
            if (cells[c].Block is { } block and not StyledLine)
                cells[c] = new TableCell(new FirstLine(block)) { Alignment = cells[c].Alignment, Own = cells[c].Own, Meaning = cells[c].Meaning };
        }

        return cells;
    }

    private static int WidthOf(TableCell cell) => cell.Natural(cell.Block is null or StyledLine ? WidestColumn : WidestPicture);

    /// <summary>What the columns want. Some hundred rows from everywhere in the data are enough to know it.</summary>
    private static GridNeeds NeedsOf(GridRows<T> data)
    {
        GridNeeds needs = data.Needs;
        if (needs.IsKnown) return needs;
        List<TableColumn<T>> columns = data.Columns;
        int step = Math.Max(1, data.Items.Length / 400);
        for (int c = 0; c < columns.Count; c++)
        {
            bool numbers = false, others = false, open = false;
            int decimals = columns[c].Spec.Decimals ?? 0;
            double largest = 0;
            for (int row = 0; row < data.Items.Length; row += step) // the decimals must not change while the rows move
            {
                TableCell cell = DataTable<T>.Cell(columns[c], data.Items[row]);
                (decimals, largest) = (Math.Max(decimals, cell.Decimals), Math.Max(largest, cell.Size));
                open |= cell.IsOpen;
            }

            // Every row counts here: one price among whole numbers keeps its cents.
            foreach (T item in step > 1 && open && columns[c].Spec.Format is null ? data.Items : [])
            {
                object? value = columns[c].Value(item);
                (decimals, largest) = (Math.Max(decimals, ValueFormat.DecimalsOf(value)), Math.Max(largest, ValueFormat.SizeOf(value)));
            }

            decimals = ValueFormat.Together(decimals, largest);
            columns[c].Spec.Decimals = decimals;
            for (int row = 0; row < data.Items.Length; row += step)
            {
                TableCell cell = DataTable<T>.Cell(columns[c], data.Items[row]);
                cell.Settle(decimals, columns[c].Spec.Format);
                needs.Widths[c] = Math.Max(needs.Widths[c], WidthOf(cell));
                if (cell.IsNumber) numbers = true;
                else if (cell.Block is not null || cell.Text != "–") others = true;
                needs.AreTexts[c] |= columns[c].Value(data.Items[row]) is string or StyledLine or TableCell { IsNumber: false };
            }

            needs.Sides[c] = columns[c].Spec.Alignment ?? (numbers && !others ? TextAlignment.Right : TextAlignment.Left);
            needs.Widths[c] = Math.Max(needs.Widths[c], CharacterWidth.Width(columns[c].Spec.Header.PlainText) + 2); // two for the arrow of the order
        }

        needs.IsKnown = true;
        return needs;
    }

    private static int[] Wanted(GridRows<T> data)
    {
        List<TableColumn<T>> columns = data.Columns;
        return [.. NeedsOf(data).Widths.Select((width, c) => columns[c].Spec is { Width: > 0 } spec ? spec.Width
            : Math.Clamp(width, Math.Min(columns[c].Spec.Least, columns[c].Spec.Most), Math.Min(columns[c].Spec.Most, Math.Max(WidestColumn, columns[c].Spec.Least))))];
    }

    /// <summary>The columns that the table takes with everything beside it.</summary>
    private int TableWidth(View view, int room)
    {
        Costs costs = LookFor(view.Rows.Visible.Length, room, int.MaxValue).Costs;
        int others = Gutter(view, room) + 2;
        (_, int[] widths) = Choose(view.Rows, Math.Max(1, room - others), costs, keep: true);
        return Math.Min(room, others + costs.Edge + widths.Sum() + (widths.Length - 1) * costs.Between);
    }

    /// <summary>
    /// The columns that are visible and their widths. When there is not enough room, long texts give some of theirs first. When
    /// that is not enough the first column stays and the others move, so that the column of the user is always visible.
    /// </summary>
    private (List<int> Columns, int[] Widths) Choose(GridRows<T> data, int room, Costs costs, bool keep = false)
    {
        int[] widths = Wanted(data);
        bool[] areTexts = data.Needs.AreTexts;
        int count = widths.Length;
        List<int> all = [.. Enumerable.Range(0, count)];
        int Total(IEnumerable<int> columns) => costs.Edge - costs.Between + columns.Sum(c => widths[c] + costs.Between);

        int missing = Total(all) - room;
        if (missing <= 0)
        {
            if (!keep) Share(data.Columns, widths, -missing);
            return (all, widths);
        }

        int[] full = [.. widths];
        while (missing > 0)
        {
            int widest = -1;
            foreach (int c in all)
                if (widths[c] > 18 && areTexts[c] && data.Columns[c].Spec.Width == 0 && (widest < 0 || widths[c] > widths[widest])) widest = c;
            if (widest < 0) break;
            widths[widest]--;
            missing--;
        }

        if (missing <= 0) return (all, widths);
        widths = full;
        widths[0] = Math.Min(widths[0], Math.Max(1, (room - costs.Edge) * 2 / 5));
        int rest = room - costs.Edge - costs.Between - widths[0];
        if (count == 1 || rest < 6)
        {
            int only = Math.Clamp(_column, 0, count - 1);
            return ([only], [Math.Clamp(full[only], 1, Math.Max(1, room - costs.Edge))]);
        }

        for (int c = 1; c < count; c++) widths[c] = Math.Min(widths[c], rest);
        int left = Math.Clamp(_column > 0 ? Math.Min(_left, _column) : _left, 1, count - 1);
        List<int> shown = From(left);
        while (_column > 0 && !shown.Contains(_column)) shown = From(++left);
        while (left > 1 && shown[^1] == count - 1 && Total([0, .. Enumerable.Range(left - 1, count - left + 1)]) <= room) shown = From(--left);
        _left = left;

        // The next column shows its beginning when that says something. Half a number or half a date does not.
        int next = shown[^1] + 1, over = room - Total(shown) - costs.Between;
        if (next < count && over >= 8 && areTexts[next])
        {
            shown.Add(next);
            widths[next] = Math.Min(widths[next], over);
        }

        return (shown, [.. shown.Select(c => widths[c])]);

        List<int> From(int first)
        {
            List<int> columns = [0];
            for (int c = first; c < count && Total([.. columns, c]) <= room; c++) columns.Add(c);
            return columns;
        }
    }

    /// <summary>Columns with a share take the width that is left.</summary>
    private static void Share(List<TableColumn<T>> columns, int[] widths, int free)
    {
        double shares = columns.Sum(column => column.Spec.Share), sum = 0;
        if (shares <= 0) return;
        for (int c = 0, given = 0; c < widths.Length; c++)
        {
            sum += columns[c].Spec.Share;
            int until = (int)Math.Round(free * sum / shares);
            widths[c] += until - given;
            given = until;
        }
    }

    /// <summary>The settings of a column for one picture: this width, one line for every cell, and the arrow of the order.</summary>
    private static ColumnSpec Fixed(GridRows<T> data, int column, int width)
    {
        ColumnSpec spec = data.Columns[column].Spec;
        TextAlignment side = data.Needs.Sides[column];
        bool right = side == TextAlignment.Right;
        string arrow = data.SortedBy != column || width < 4 ? string.Empty : data.IsDescending ? "▼" : "▲";
        StyledLine name = spec.Header;
        int free = width - (arrow.Length > 0 ? 2 : 0);
        if (CharacterWidth.Width(name.PlainText) > free) name = RowKit.Shorten(name.PlainText, free);
        return new ColumnSpec
        {
            Header = (arrow.Length == 0 ? name.Copy() : right ? name.With(arrow + " ", string.Empty) : name.With(string.Empty, " " + arrow)).Shorten(),
            Alignment = side,
            Decimals = spec.Decimals,
            Width = width,
            Overflow = spec.Overflow == Overflow.Crop ? Overflow.Crop : Overflow.Shorten,
            Style = spec.Style,
            Tone = spec.Tone,
            Format = spec.Format,
        };
    }

    // ------------------------------------------------------------------ the last line

    /// <summary>"12 of 4,310  sorted by Load ▼  filter: lon" and the keys, as far as there is room.</summary>
    private Row Status(View view, UiTheme theme, bool active, int room)
    {
        GridRows<T> data = view.Rows;
        int count = data.Visible.Length, all = data.Items.Length;
        var row = new Row();
        int most = KeysWanted && !InForm && room >= 28 ? room - 14 : room; // everybody has to see how to go on
        string marked = _note.Length > 0 ? _note : view.Anchor >= 0 ? Said($"{Math.Abs(view.Far - view.Anchor) + 1:N0} marked") : string.Empty;
        string chosen = CountIn(view);
        if (_filtering)
        {
            row.Put(FilterLine(theme, active, Math.Max(1, Math.Min(room, Math.Max(12, room / 3)))));
            if (marked.Length > 0) Add(marked, string.Empty);
            if (chosen.Length > 0) Add(chosen, string.Empty);
            Add(Said($"{count:N0} of {all:N0}"), string.Empty);
        }
        else
        {
            if (marked.Length > 0) Add(marked, string.Empty);
            if (chosen.Length > 0) Add(chosen, string.Empty);
            if (count == 0 && all > 0) Add(Said($"{0} of {all:N0}"), string.Empty);
            else if (all > 0) AddWhole(Said($"{view.Place + 1:N0} of {count:N0}"), count == all ? string.Empty : Said($"{view.Place + 1:N0} of {count:N0} from {all:N0}"));
            if (_shownColumns < data.Columns.Count) AddWhole(Said($"{_shownColumns} of {data.Columns.Count}"), Said($"{_shownColumns} of {data.Columns.Count} columns"));
            // The arrow in the header says it too, and nobody can guess the keys of the program.
            if (data.SortedBy >= 0 && (!_own.Any || room >= 110)) Add(string.Empty, Said("sorted by") + " ", data.Columns[data.SortedBy].Spec.Header.PlainText + (data.IsDescending ? " ▼" : " ▲"));
            if (data.FilterText.Trim().Length > 0) Add(string.Empty, Said("filter:") + " ", data.FilterText.Trim());
        }

        if (!KeysWanted || InForm) return row.Cut(room);
        int used = row.Columns(), left = room - used - (used > 0 ? 4 : 0);
        Row keys = left < 8 ? [] : PromptLook.Keys(left, string.Empty, theme, LineKeysIn(view));
        if (keys.Count == 0) return row.Cut(room);
        return row.Pad(used + (used > 0 ? 4 : 0)).Put(keys);

        // The words behind the numbers are quiet. In another language they can stand somewhere else.
        void AddWhole(string strong, string whole) =>
            Add(strong, whole.StartsWith(strong, StringComparison.Ordinal) ? whole[strong.Length..] : whole.Length == 0 ? whole : " " + whole);

        void Add(string strong, string quiet, string last = "")
        {
            int columns = CharacterWidth.Width(strong) + CharacterWidth.Width(quiet) + CharacterWidth.Width(last);
            if (row.Count > 0 && row.Columns() + 2 + columns > most) return;
            if (row.Count > 0) row.Put("  ", default);
            row.Put(strong, theme.TextStyle).Put(quiet, theme.MutedStyle).Put(last, theme.AccentStyle.Bold(false));
        }
    }

    private Row FilterLine(UiTheme theme, bool active, int room)
    {
        _editor.Owner = this;
        return RowKit.Of("/", theme.AccentStyle).Put(_editor.Show(Math.Max(1, room - 1), active, theme.TextStyle, theme.MutedStyle, Caret.Style(theme),
            _editor.Text.Length == 0 ? Said("words to look for") : string.Empty));
    }

    private (string Key, string What)[] LineKeysIn(View view)
    {
        GridRows<T> data = view.Rows;
        string column = data.Columns[Math.Clamp(_column, 0, data.Columns.Count - 1)].Spec.Header.PlainText;
        if (view.Anchor >= 0) return MarkKeys;
        if (_inHead) return [("Enter", Said($"sort by {column}")), ("←→", "column"), ("↓", "back")];
        if (_filtering && !TakesWhileFiltering) return [("Enter", "done"), ("Esc", "show all"), ("↑↓", "move")];
        bool filtered = _filtering || data.FilterText.Length > 0; // Esc ends the filter first, and q is a letter in it
        List<(string, string)> keys = [.. MainKeys.Where(key => key.Key != "Esc" && !(key.Key == "q" && filtered)), .. OwnNames];
        if (filtered) keys.Add(("Esc", "show all"));
        else keys.AddRange(MainKeys.Where(key => key.Key == "Esc"));
        if (_filtering) return [.. keys, ("↑↓", "move")];
        if (_shownColumns < data.Columns.Count) keys.Add(("←→", "columns"));
        return TypingFilters ? [.. keys, FilterKey, ("Ctrl+S", Said($"sort by {column}")), ("?", "all keys")]
            : [.. keys, ("/", "filter"), ("s", Said($"sort by {column}")), ("?", "all keys")];
    }

    private (string Key, string What)[] OwnNames => _menu is null ? _own.Names : [.. _own.Names, .. ItemMenu<T>.Names];

    private static (string Key, string What) FilterKey => (UiScreen.LettersAreTaken ? "/" : "type", "to filter");

    private IEnumerable<(string Key, string What)> AllKeys =>
    [
        .. MainKeys, .. MoreKeys, .. OwnNames, ("↑↓", "move"), ("Shift+↑↓", "mark"), ("PgUp PgDn", "one page"), ("Home End", "first, last"), ("←→", "column"),
        TypingFilters ? ("Ctrl+S", "sort") : ("s", "sort"), TypingFilters ? FilterKey : ("/", "filter"), TypingFilters ? ("Ctrl+D", "details") : ("d", "details"), ("Esc", "back"),
    ];
}

/// <summary>Only the first line of a component, for a cell that is one row high.</summary>
internal sealed class FirstLine(UiComponent content) : UiComponent
{
    public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(availableWidth, content.Measure(availableWidth).Width), 1);

    public override int RenderComponent(Rendering.ScreenBuffer buffer, int x, int y, int width, int height) =>
        width < 1 || height < 1 ? 0 : TextLayout.Draw(buffer, x, y, RowsFor(width), 1);

    internal override List<Row> RowsFor(int width) => content.RowsFor(Math.Max(1, width)) is [var first, ..] ? [first] : [[]];

    internal override IEnumerable<UiComponent> Nested => [content];
}
