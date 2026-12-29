namespace Consolette;

/// <summary>
/// A picture that is drawn again and again at the same place: <c>UI.Live(live => live.Show(...))</c>. It follows the
/// size of the window, and everything else that is written meanwhile goes above it.
/// </summary>
public sealed class LiveArea : IDisposable
{
    private readonly UiOutput _output = UI.Output;
    private readonly LiveStage? _stage;
    private readonly Part _part;
    private volatile UiComponent? _shown;
    private bool _leavesNothing, _ended;

    internal LiveArea(UiComponent? first = null)
    {
        _shown = first;
        _part = new Part(this);
        _stage = _output.Stage;
        _stage?.Begin(_part, _output);
    }

    /// <summary>
    /// Shows this component instead of the one before. Can be called from any thread and as often as you like, it
    /// never waits for the terminal.
    /// </summary>
    public void Show(UiComponent component) => _shown = component ?? throw new ArgumentNullException(nameof(component));

    /// <summary>Writes a text or a component above the picture. <c>UI.Say</c> and <c>Console.WriteLine</c> go there too.</summary>
    public void Say(UiComponent component) => _output.Print(component ?? throw new ArgumentNullException(nameof(component)));

    /// <summary>Takes the picture away until the result is disposed, for example to start another program.</summary>
    public IDisposable Pause() => _stage?.Pause() ?? NoPause.Instance;

    /// <summary>Removes the picture at the end. Without this the last one stays.</summary>
    public LiveArea LeaveNothing()
    {
        _leavesNothing = true;
        return this;
    }

    /// <summary>Ends it. The last picture stays on the screen; a pipe or a file gets only this one.</summary>
    public void Dispose()
    {
        if (_ended) return;
        _ended = true;
        UiComponent? last = _leavesNothing ? null : _shown;
        if (_stage is not null) _stage.End(_part, width => _part.Draw(last, width, Math.Max(1, _output.Size.Height - 1)));
        else if (last is not null) _output.Print(last);
    }

    /// <summary>
    /// True while a picture between the lines of the program asks if it gets the whole window. A log takes the height of its area, but alone it
    /// does not need a window.
    /// </summary>
    [field: ThreadStatic]
    internal static bool IsAsking { get; private set; }

    /// <summary>The most rows for a film, so that all of it is in the window while it moves. 0: as many as it needs.</summary>
    [field: ThreadStatic]
    internal static int MostRows { get; private set; }

    [ThreadStatic] private static (int Count, int Highest) _films;

    /// <summary>A film that is drawn now says how many rows it has, at most <see cref="MostRows"/>.</summary>
    internal static void HasFilm(int rows) => _films = (_films.Count + 1, Math.Max(_films.Highest, rows));

    private sealed class Part(LiveArea area) : LivePart
    {
        private int _room, _most, _count; // the rows for everything, the most ones for a film, and how many it were the last time

        internal override List<Row> Rows(int width, int height)
        {
            List<Row> rows = Draw(area._shown, width, height);
            int hidden = rows.Count - height + 1;
            if (hidden <= 1) return rows;
            // The window is too low. At the end all of it is written, and then the user can go up to the first rows.
            if (height == 1) return rows.GetRange(0, 1);
            rows.RemoveRange(height - 1, hidden);
            rows.Add(RowKit.Of(Said($"… {hidden} more rows"), ThemeManager.Current.MutedStyle).Cut(width));
            return rows;
        }

        /// <summary>
        /// A screen layout gets the window, everything else is as high as it needs. Only a film becomes smaller until all is in the window: nobody
        /// can go up to its first rows while it moves.
        /// </summary>
        public List<Row> Draw(UiComponent? shown, int width, int room)
        {
            if (shown is null) return [];
            if (WantsWindow(shown)) return shown.Fill(width, room);
            if (room != _room) (_room, _most, _count) = (room, room, 0);
            while (true)
            {
                (List<Row> rows, int films, int highest) = WithFilms(shown, width, _most);
                if (films == 0 || rows.Count == _count) return rows;
                if (_count > 0)
                {
                    (_most, _count) = (room, 0); // something else has changed its height, so a film can be higher now
                    continue;
                }

                int more = rows.Count - room;
                if (more > 0)
                {
                    _most = highest - (more + films - 1) / films;
                    if (_most > 0) continue;
                    _most = room; // the others alone are too high, so it does not help
                    rows = WithFilms(shown, width, room).Rows;
                }

                _count = rows.Count;
                return rows;
            }
        }

        private static (List<Row> Rows, int Films, int Highest) WithFilms(UiComponent shown, int width, int most)
        {
            var before = (MostRows, _films);
            (MostRows, _films) = (most, default);
            try
            {
                List<Row> rows = shown.RowsFor(width);
                return (rows, _films.Count, _films.Highest);
            }
            finally
            {
                (MostRows, _films) = before;
            }
        }

        private static bool WantsWindow(UiComponent shown)
        {
            try
            {
                IsAsking = true;
                return shown.WantsHeight;
            }
            finally
            {
                IsAsking = false;
            }
        }
    }
}

/// <summary>What Pause returns when nothing moves anyway.</summary>
internal sealed class NoPause : IDisposable
{
    public static NoPause Instance { get; } = new();

    public void Dispose()
    {
    }
}
