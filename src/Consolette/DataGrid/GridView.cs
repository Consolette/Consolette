namespace Consolette;

// What the user sees, and how the program changes the rows while the grid is open, from every thread.
public abstract partial class GridPrompt<TSelf, T, TResult>
{
    /// <summary>
    /// The rows and where the user is in them. A view never changes, a new one takes its place. So a picture has the same rows from its start to its
    /// end, whatever other threads do in the meantime.
    /// </summary>
    /// <param name="Rows">The data with its order and its filter.</param>
    /// <param name="Place">The place of the cursor among the visible rows.</param>
    private protected sealed record View(GridRows<T> Rows, int Place = 0)
    {
        /// <summary>The place where the marked rows begin, or -1.</summary>
        public int Anchor { get; init; } = -1;

        /// <summary>The place where they end.</summary>
        public int Far { get; init; } = -1;

        /// <summary>The place where the button of the mouse went down, or -1.</summary>
        public int Held { get; init; } = -1;

        /// <summary>The number of the row in the data whose details stand in the place of the table. -1: none, or somebody has taken it out meanwhile.</summary>
        public int Read { get; init; } = -1;

        /// <summary>The numbers of the rows with a check mark. Null in a grid without check marks.</summary>
        public HashSet<int>? Chosen { get; init; }

        /// <summary>Which call of <c>Follow</c> this view knows. 0: the grid does not follow.</summary>
        public int Follow { get; init; }

        /// <summary>The user is where new rows come, and stays there with every new one.</summary>
        public bool Sticks { get; init; }

        /// <summary>So many rows were there when the user was where new ones come. The ones behind them are new.</summary>
        public int Known { get; init; } = Rows.Items.Length;

        /// <summary>The last place, or 0.</summary>
        public int Last => Math.Max(0, Rows.Visible.Length - 1);

        /// <summary>The place where new rows come: the last one, and the first one in an order that begins with the largest value, such as the latest time.</summary>
        public int End => Rows.SortedBy >= 0 && Rows.IsDescending ? 0 : Last;

        /// <summary>So many visible rows have come while the user reads somewhere else.</summary>
        public int News => Follow == 0 ? 0 : Rows.CountFrom(Known);

        /// <summary>The number of the row with the cursor in the data, or -1.</summary>
        public int Current => Rows.Visible.Length == 0 ? -1 : Rows.Visible[Place];

        /// <summary>The numbers of the marked rows in the data.</summary>
        public ReadOnlySpan<int> Marked => Anchor < 0 ? [] : Rows.Visible.Span[Math.Min(Anchor, Far)..(Math.Max(Anchor, Far) + 1)];

        /// <summary>These rows of the data.</summary>
        public T[] ItemsOf(ReadOnlySpan<int> rows)
        {
            var items = new T[rows.Length];
            for (int i = 0; i < items.Length; i++) items[i] = Rows.Items[rows[i]];
            return items;
        }

        public bool IsMarked(int place) => Anchor >= 0 && place >= Math.Min(Anchor, Far) && place <= Math.Max(Anchor, Far);

        /// <summary>The cursor goes there. Nothing is marked any more.</summary>
        public View At(int place)
        {
            place = Math.Clamp(place, 0, Last);
            bool sticks = Follow > 0 && place == End;
            return this with { Place = place, Anchor = -1, Far = -1, Sticks = sticks, Known = sticks ? Rows.Items.Length : Known };
        }

        /// <summary>Everything between these two places is marked. The cursor goes to the second one.</summary>
        public View Mark(int from, int to)
        {
            View view = At(to);
            return view with { Anchor = Math.Clamp(from, 0, Last), Far = view.Place };
        }

        /// <summary>Another filter. The cursor stays on its row as long as the row is visible, and where new rows come it stays there.</summary>
        public View Filtered(string words)
        {
            GridRows<T> rows = Rows.Filtered(words);
            View view = this with { Rows = rows, Place = Math.Max(0, rows.PlaceOf(Current)), Anchor = -1, Far = -1 };
            return Sticks || rows.Visible.Length == 0 ? view.At(view.End) : view;
        }

        /// <summary>
        /// The user stays on the same row in other rows, or where new rows come. When somebody has taken the row out, the cursor goes to the next one.
        /// </summary>
        /// <param name="rows">The other rows.</param>
        /// <param name="places">Where every row of before is now, or -1. Null: all of them are where they were.</param>
        /// <param name="areNew">
        /// The program has replaced all of them, and nobody knows which one is which. A row that has gone may only have another value, so the cursor stays at
        /// its place.
        /// </param>
        public View In(GridRows<T> rows, int[]? places, bool areNew)
        {
            int place = PlaceIn(Place);
            for (int next = Place + 1; place < 0 && !areNew && next <= Last; next++) place = PlaceIn(next);
            if (place < 0) place = Math.Clamp(areNew ? Place : Last, 0, Math.Max(0, rows.Visible.Length - 1));
            (int anchor, int far) = MarksIn(rows, places);
            int read = Read < 0 || places is null ? Read : places[Read];
            View view = this with
            {
                Rows = rows,
                Place = place,
                Anchor = anchor,
                Far = far,
                Held = PlaceIn(Held),
                Read = read < 0 && Read >= 0 && areNew && rows.Visible.Length > 0 ? rows.Visible[place] : read,
                Chosen = places is null || Chosen is null ? Chosen : [.. Chosen.Select(row => places[row]).Where(row => row >= 0)],
                Known = Follow == 0 || areNew || places is null ? Math.Min(Known, rows.Items.Length) : places.AsSpan(0, Known).Length - places.AsSpan(0, Known).Count(-1),
            };
            // Who marks something, reads a row or has the button of the mouse down needs rows that stand still.
            return Sticks && view is { Anchor: < 0, Held: < 0, Read: < 0 } && !ReferenceEquals(rows.Items, Rows.Items) ? view.At(view.End) : view;

            int PlaceIn(int at)
            {
                if (at < 0 || Rows.Visible.Length == 0) return -1;
                int row = places is null ? Rows.Visible[at] : places[Rows.Visible[at]];
                return row < 0 ? -1 : rows.PlaceOf(row);
            }
        }

        /// <summary>
        /// The marks, when all marked rows are still there and stand together. With another one among them somebody would copy or remove a row that was
        /// never marked.
        /// </summary>
        private (int Anchor, int Far) MarksIn(GridRows<T> rows, int[]? places)
        {
            if (Anchor < 0) return (-1, -1);
            ReadOnlySpan<int> marked = Marked;
            if (places is not null)
            {
                var now = new int[marked.Length];
                for (int i = 0; i < now.Length; i++) now[i] = places[marked[i]];
                if (now.AsSpan().Contains(-1)) return (-1, -1);
                marked = now;
            }

            int first = rows.PlaceOf(marked[0]), last = first + marked.Length - 1;
            if (first < 0) return (-1, -1);
            // Nearly always they stand as they did. In another order all of them have to be looked for.
            if (last >= rows.Visible.Length || !rows.Visible.Span[first..(last + 1)].SequenceEqual(marked))
            {
                var visible = new int[rows.Items.Length]; // to look for every row among all others would take too long
                Array.Fill(visible, -1);
                for (int i = 0; i < rows.Visible.Length; i++) visible[rows.Visible[i]] = i;
                (first, last) = (int.MaxValue, -1);
                foreach (int row in marked)
                {
                    if (visible[row] < 0) return (-1, -1);
                    (first, last) = (Math.Min(first, visible[row]), Math.Max(last, visible[row]));
                }

                if (last - first + 1 != marked.Length) return (-1, -1);
            }

            return Far < Anchor ? (last, first) : (first, last);
        }
    }

    private enum WishKind
    {
        /// <summary>More rows behind the others.</summary>
        Add,

        /// <summary>Other rows.</summary>
        Replace,

        /// <summary>One row less.</summary>
        Remove,

        /// <summary>The same rows with other values.</summary>
        ReadAgain,

        /// <summary>Other rows have a check mark.</summary>
        Choose,
    }

    /// <summary>Something that the program has changed. It waits for the next picture.</summary>
    private sealed class Wish(WishKind kind, params T[] items)
    {
        public WishKind Kind => kind;

        public Grown<T> Items { get; private set; } = new(items);

        /// <summary>Later ones have a larger number.</summary>
        public long Number { get; set; }

        /// <summary>Somebody works with it already, so it does not change any more.</summary>
        public bool IsRead { get; set; }

        /// <summary>Takes the rows of another one, so that a million new rows are one change and not a million.</summary>
        public void Take(Wish next) => Items = Items.With(next.Items.Span);
    }

    /// <summary>Everything that a view is made of, read at the same moment. After that the code of the program can run without the lock.</summary>
    private readonly record struct State(int Setting, int Follow, View? Seen, IEnumerable<T> Items, Wish[] Wishes)
    {
        /// <summary>Nothing has changed since the user has seen the view.</summary>
        public bool IsSeen => Seen is not null && Seen.Follow == Follow && Wishes.Length == 0;
    }

    /// <summary>The rows after the changes up to the last one of these, so that nobody sorts and filters them twice.</summary>
    private sealed record Made(int Setting, GridRows<T>? Before, Wish? Last, GridRows<T> Rows, int[]? Places, bool AreOthers);

    private readonly Lock _gate = new(); // for the next eight; the code of the program never runs while somebody has it
    private IEnumerable<T> _items;
    private View? _view; // what the user sees; null before the first use and after a setting
    private readonly List<Wish> _wishes = [];
    private long _wished; // the number of the last one
    private int _setting; // another number after every setting: what somebody still makes with the old ones does not count
    private int _follow, _followed; // the call of Follow that counts, or 0, and how many there were
    private readonly List<int> _makers = []; // the threads that are making a view
    private IEqualityComparer<ValueTuple<T>>? _ids; // null: a row is the same one when all of it is equal

    private Made? _made; // the last one that somebody has made; it says itself what it is good for

    /// <summary>
    /// What the user has seen last. A key and a click mean this: Enter takes the row that was under the cursor, also when another thread has just
    /// changed the rows.
    /// </summary>
    private protected View Seen => _view ?? TakeOver();

    /// <summary>The rows that the user has seen last.</summary>
    private protected GridRows<T> Data => Seen.Rows;

    /// <summary>The view with everything that the program has changed until now. The user has not seen it yet, so nothing else becomes of it.</summary>
    private protected View Newest()
    {
        State state = Now();
        return state.IsSeen ? state.Seen! : Make(state, out _);
    }

    /// <summary>Takes the changes of the program into the view: at the beginning of a picture, and wherever nobody has seen one yet.</summary>
    private protected View TakeOver()
    {
        while (true)
        {
            State state = Now();
            if (state.IsSeen) return state.Seen!;
            View view = Make(state, out Made made);
            lock (_gate)
            {
                if (_setting != state.Setting || !ReferenceEquals(_view, state.Seen)) continue; // a key or a setting was faster
                if (state.Wishes is [.., var last]) _wishes.RemoveAll(wish => wish.Number <= last.Number);
                if (made.AreOthers) _items = made.Rows.Items.Segment; // from now on the grid has rows of its own
                _view = view;
            }

            _made = null;
            if (state.Seen is not { } before)
            {
                Begin(view);
                return view;
            }

            List<TableColumn<T>> columns = before.Rows.Columns;
            if (!ReferenceEquals(columns, view.Rows.Columns)) _column = Math.Max(0, GridRows<T>.Same(columns, _column, view.Rows.Columns));
            // Rows that come or go above the window do not move the ones in it. Who looks at the first rows sees the new first ones.
            if (_top > 0 && !Has(state.Wishes, WishKind.Replace) && !Has(state.Wishes, WishKind.ReadAgain)) _top = Math.Max(0, _top + view.Place - before.Place);
            return view;
        }
    }

    private protected override void CatchUp() => TakeOver();

    /// <summary>The user does something. When another thread was faster it is done once more, with what is there then.</summary>
    private protected void Move(Func<View, View> change)
    {
        while (true)
        {
            View before = Seen, after = change(before);
            lock (_gate)
            {
                if (!ReferenceEquals(_view, before)) continue;
                _view = after;
                return;
            }
        }
    }

    /// <summary>The grid begins anew after a setting: with the first order, the first filter and the first row.</summary>
    private protected TSelf Changed()
    {
        lock (_gate) (_view, _setting) = (null, _setting + 1);
        return Redrawn();
    }

    /// <summary>Keeps a change for the next picture, and lets the window draw it.</summary>
    private void Want(Wish wish)
    {
        lock (_gate)
        {
            if (wish.Kind == WishKind.Replace) _wishes.RemoveAll(static one => one.Kind != WishKind.Choose); // these rows are not there any more
            if (wish.Kind == WishKind.Add && _wishes is [.., { Kind: WishKind.Add, IsRead: false } last]) last.Take(wish);
            else
            {
                wish.Number = ++_wished;
                _wishes.Add(wish);
            }
        }

        Wake();
    }

    private State Now()
    {
        lock (_gate)
        {
            // The code of the program that is sorting or filtering for this thread may ask the grid something too. It gets the rows of before.
            if (_makers.Contains(Environment.CurrentManagedThreadId))
            {
                View before = _view ?? new View(new GridRows<T>(new([]), _columns));
                return new State(_setting, before.Follow, before, _items, []);
            }

            if (_wishes is [.., var last]) last.IsRead = true;
            return new State(_setting, _follow, _view, _items, [.. _wishes]);
        }
    }

    /// <summary>Makes a view. Here the code of the program runs, for example to sort.</summary>
    private View Make(in State state, out Made made)
    {
        int thread = Environment.CurrentManagedThreadId;
        lock (_gate) _makers.Add(thread);
        try
        {
            made = RowsOf(state);
            int start = state.Seen is null ? made.Rows.PlaceOf(StartRow(made.Rows.Items)) : -1;
            bool isOther = state.Seen?.Follow != state.Follow; // the program has called Follow since the last picture
            View view = state.Seen is not { } seen ? new View(made.Rows, Math.Max(0, start))
                : (isOther ? seen with { Sticks = false } : seen).In(made.Rows, made.Places, areNew: _ids is null && Has(state.Wishes, WishKind.Replace));
            if (isOther) view = view with { Follow = state.Follow };
            if (isOther && view.Follow > 0) view = view.At(start < 0 ? view.End : start);
            bool isChosenAnew = state.Seen is null || Has(state.Wishes, WishKind.Choose);
            return isChosenAnew ? view with { Chosen = ChosenAtStart(made.Rows.Items) } : view;
        }
        finally
        {
            lock (_gate) _makers.Remove(thread);
        }
    }

    /// <summary>The rows with all changes. What somebody has made already is not made twice, only what has changed since.</summary>
    private Made RowsOf(in State state)
    {
        GridRows<T>? before = state.Seen?.Rows;
        Wish[] wishes = state.Wishes;
        Made? made = _made is { } ready && ready.Setting == state.Setting && ReferenceEquals(ready.Before, before) ? ready : null;
        if (made?.Last is { } last)
        {
            wishes = wishes[(Array.LastIndexOf(wishes, last) + 1)..];
            if (Has(wishes, WishKind.Replace)) (made, wishes) = (null, state.Wishes); // nothing of it is there any more
        }

        if (made is not null && wishes.Length == 0) return made;
        GridRows<T>? from = made is null ? before : made.Rows;
        Grown<T> items = from is not null ? from.Items : new(Has(wishes, WishKind.Replace) ? [] : [.. state.Items]);
        Grown<T> now = Merge(items, wishes, _ids, out int[]? places);
        bool others = !ReferenceEquals(items, now), again = Has(wishes, WishKind.ReadAgain);
        bool onlyMore = !again && !Has(wishes, WishKind.Replace) && !Has(wishes, WishKind.Remove);
        GridRows<T> rows = from is null ? First(now) : others || again ? Next(from, now, onlyMore) : from;
        return _made = new Made(state.Setting, before, state.Wishes is [.., var newest] ? newest : null, rows, Then(made?.Places, places), others || made is { AreOthers: true });
    }

    private static bool Has(Wish[] wishes, WishKind kind)
    {
        foreach (Wish wish in wishes)
        {
            if (wish.Kind == kind) return true;
        }

        return false;
    }

    /// <summary>All rows with the changes of the program in them.</summary>
    /// <param name="items">The rows of before.</param>
    /// <param name="wishes">The changes.</param>
    /// <param name="ids">Says which rows are the same.</param>
    /// <param name="places">Where every row of before is now, or -1. Null: all of them are where they were.</param>
    private static Grown<T> Merge(Grown<T> items, Wish[] wishes, IEqualityComparer<ValueTuple<T>>? ids, out int[]? places)
    {
        places = null;
        for (int i = 0; i < wishes.Length; i++)
        {
            int[]? step = null;
            if (wishes[i].Kind == WishKind.Replace) (items, step) = (wishes[i].Items, PlacesIn(items.Span, wishes[i].Items.Span, ids));
            else if (wishes[i].Kind == WishKind.Remove)
            {
                // Many rows that go one after the other need only one way through all of them.
                var gone = new Dictionary<ValueTuple<T>, int>(ids);
                for (; i < wishes.Length && wishes[i].Kind == WishKind.Remove; i++)
                    foreach (T item in wishes[i].Items.Span) gone[new(item)] = gone.GetValueOrDefault(new(item)) + 1;
                i--;
                step = Without(ref items, gone);
            }
            else if (wishes[i].Kind == WishKind.Add) items = items.With(wishes[i].Items.Span); // the others stay where they are

            places = Then(places, step);
        }

        return items;
    }

    /// <summary>Where every row is after two changes, or null when both have moved nothing.</summary>
    private static int[]? Then(int[]? first, int[]? second) =>
        first is null ? second : second is null ? first : Array.ConvertAll(first, row => row < 0 ? -1 : second[row]);

    /// <summary>Where every row of before is now, or -1. The first one of some equal rows stays the first one.</summary>
    private static int[] PlacesIn(ReadOnlySpan<T> before, ReadOnlySpan<T> now, IEqualityComparer<ValueTuple<T>>? ids)
    {
        if (before.Length == 0) return [];
        var first = new Dictionary<ValueTuple<T>, int>(now.Length, ids);
        var next = new int[now.Length]; // the next row that is equal
        for (int i = now.Length - 1; i >= 0; i--)
        {
            next[i] = first.GetValueOrDefault(new(now[i]), -1);
            first[new(now[i])] = i;
        }

        var places = new int[before.Length];
        for (int i = 0; i < before.Length; i++)
        {
            places[i] = first.GetValueOrDefault(new(before[i]), -1);
            if (places[i] >= 0) first[new(before[i])] = next[places[i]];
        }

        return places;
    }

    /// <summary>Takes rows out, the first one of some equal ones first, and says where the others are now.</summary>
    private static int[] Without(ref Grown<T> items, Dictionary<ValueTuple<T>, int> gone)
    {
        var left = new List<T>(items.Length);
        var places = new int[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            int count = gone.GetValueOrDefault(new(items[i]));
            places[i] = count > 0 ? -1 : left.Count;
            if (count > 0) gone[new(items[i])] = count - 1;
            else left.Add(items[i]);
        }

        if (left.Count < items.Length) items = new([.. left]);
        return places;
    }

    // ------------------------------------------------------------------ changes by the program

    /// <summary>Adds rows behind the others, also while the grid is open and from every thread. The window shows them in a moment.</summary>
    public TSelf Add(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        T[] more = [.. items];
        if (more.Length > 0) Want(new Wish(WishKind.Add, more));
        return (TSelf)this;
    }

    /// <summary>
    /// Stays where new rows come, for example at the end of a log. When the user goes somewhere else the table stands still, and the last line says how many
    /// new rows there are; End follows again.
    /// </summary>
    public TSelf Follow(bool follow = true)
    {
        lock (_gate) _follow = follow ? ++_followed : 0;
        return Redrawn();
    }

    /// <summary>Takes a row out, also while the grid is open and from every thread. The cursor goes to the next one.</summary>
    public TSelf Remove(T item)
    {
        Want(new Wish(WishKind.Remove, item));
        return (TSelf)this;
    }

    /// <summary>
    /// Shows other rows instead, also while the grid is open and from every thread. The order, the filter, the chosen rows and the place of the cursor
    /// stay. When the rows get new values, say with <see cref="Id"/> which one is which.
    /// </summary>
    public TSelf Replace(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var wish = new Wish(WishKind.Replace, [.. items]);
        // They are sorted and filtered here, so the window goes on in the meantime. After an error in the code of the program nothing has changed.
        if (Now() is { Seen: not null } state) Make(state with { Wishes = [wish] }, out _);
        Want(wish);
        return (TSelf)this;
    }

    /// <summary>
    /// What a row is known by, such as a number or a name: <c>.Id(server => server.Name)</c>. After <see cref="Replace"/> the cursor and everything that the
    /// user has chosen stay with the same row, also when its other values are new.
    /// </summary>
    public TSelf Id(Func<T, object?> id)
    {
        _ids = new SameId(id ?? throw new ArgumentNullException(nameof(id)));
        return Changed();
    }

    private protected IEqualityComparer<ValueTuple<T>>? Ids => _ids;

    private sealed class SameId(Func<T, object?> id) : IEqualityComparer<ValueTuple<T>>
    {
        public bool Equals(ValueTuple<T> x, ValueTuple<T> y) => Equals(id(x.Item1), id(y.Item1));

        public int GetHashCode(ValueTuple<T> row) => id(row.Item1)?.GetHashCode() ?? 0;
    }

    /// <summary>The program may have changed the values of the rows.</summary>
    private void ReadAgain() => Want(new Wish(WishKind.ReadAgain));

    /// <summary>Other rows have a check mark now.</summary>
    private protected void ChooseAgain() => Want(new Wish(WishKind.Choose));
}
