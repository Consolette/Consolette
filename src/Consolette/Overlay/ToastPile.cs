using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The short messages that are on a screen now. It knows their time and draws them over a finished picture. A full screen and
/// the moving pictures use the same one.
/// <para>
/// A message can hold any component, and that is code of the program. So <see cref="Add"/> and <see cref="Draw"/> ask it for its rows
/// while nobody holds a lock, and <see cref="Cover(ScreenBuffer, UiTheme)"/> only puts these rows on a picture.
/// </para>
/// </summary>
internal sealed class ToastPile(TimeProvider clock, bool isTest)
{
    /// <summary>How often the messages are looked at.</summary>
    public static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(100);

    /// <summary>In the last moment the colors fade.</summary>
    private const double FadeSeconds = 0.4;

    private const long Goes = long.MinValue; // the time does not stand still

    /// <summary>A message, since when it is there, and the rows that could be drawn last.</summary>
    private sealed class Shown(Toast toast, long start, List<Row> rows)
    {
        public Toast Toast => toast;

        public long Start { get; set; } = start;

        public List<Row> Rows { get; set; } = rows;
    }

    private readonly List<Shown> _all = [];
    private readonly Lock _drawing = new();
    private volatile bool _stale;
    private volatile List<Card> _cards = [];
    private long _heldAt = Goes; // the time stands still since then

    public bool IsEmpty
    {
        get
        {
            lock (_all) return _all.Count == 0;
        }
    }

    /// <summary>Adds a message. It is drawn once, so a fault in its component comes to the one who shows it.</summary>
    public void Add(Toast toast, int width, int height, UiTheme theme)
    {
        List<Row> rows = toast.Rows(Room(width), 0, 1, IsLow(height), theme);
        lock (_all)
        {
            toast.Open();
            _all.RemoveAll(one => ReferenceEquals(one.Toast, toast)); // shown again: its time starts again
            _all.Add(new Shown(toast, clock.GetTimestamp(), rows));
            while (_all.Count > Math.Max(1, UI.Toasts.Most)) _all.RemoveAt(0);
        }
    }

    /// <summary>Takes a message away. False when it was not there any more.</summary>
    public bool Remove(Toast toast)
    {
        lock (_all) return _all.RemoveAll(one => ReferenceEquals(one.Toast, toast)) > 0;
    }

    /// <summary>The seconds that are left. In <see cref="UI.Test"/> the time stands still, so no test depends on the speed of the computer.</summary>
    private double Left(Toast toast, long start) =>
        toast.IsClosed ? 0 : toast.Time is not { } time ? double.MaxValue : isTest ? time.TotalSeconds : (time - Passed(start)).TotalSeconds;

    private TimeSpan Passed(long start)
    {
        long end = Volatile.Read(ref _heldAt);
        return end == Goes ? clock.GetElapsedTime(start) : clock.GetElapsedTime(Math.Min(start, end), end);
    }

    /// <summary>Nobody sees the messages now, for example because an editor has the terminal. Their time stands still until <see cref="GoOn"/>.</summary>
    public void Hold()
    {
        lock (_all)
        {
            if (_heldAt == Goes) Volatile.Write(ref _heldAt, clock.GetTimestamp());
        }
    }

    /// <summary>They are on the screen again, also the ones that came meanwhile.</summary>
    public void GoOn()
    {
        lock (_all)
        {
            if (_heldAt == Goes) return;
            long now = clock.GetTimestamp();
            foreach (Shown one in _all) one.Start = now - Math.Max(0, _heldAt - one.Start);
            Volatile.Write(ref _heldAt, Goes);
        }
    }

    /// <summary>Takes away what is over. True when the picture has to be drawn again.</summary>
    public bool Pass()
    {
        lock (_all)
        {
            int gone = _all.RemoveAll(one => Left(one.Toast, one.Start) <= 0);
            return gone > 0 || _all.Exists(one => one.Toast is { Look.ShowsTime: true, Time: not null } || Left(one.Toast, one.Start) <= FadeSeconds);
        }
    }

    /// <summary>The messages that are still there, for a picture that ends. They are gone from the pile then.</summary>
    public List<Toast> Take()
    {
        lock (_all)
        {
            Pass();
            List<Toast> rest = [.. _all.Select(one => one.Toast)];
            _all.Clear();
            _cards = [];
            return rest;
        }
    }

    /// <summary>One message as it looks now.</summary>
    private sealed record Card(Spot Spot, List<Row> Rows, int Gap);

    private static bool IsLow(int height) => height < 8;

    private static int Room(int width) => Math.Max(1, width >= 24 ? width - 2 : width);

    /// <summary>
    /// Draws the messages for a window of this size. When another thread does it at this moment, that one does it once more, so nobody
    /// waits here.
    /// </summary>
    public void Draw(int width, int height, UiTheme theme)
    {
        if (_drawing.IsHeldByCurrentThread) return;
        _stale = true;
        while (_stale && _drawing.TryEnter())
        {
            try
            {
                _stale = false;
                _cards = Cards(width, height, theme);
            }
            finally
            {
                _drawing.Exit();
            }
        }
    }

    private List<Card> Cards(int width, int height, UiTheme theme)
    {
        Shown[] all;
        lock (_all) all = [.. _all];
        var cards = new List<Card>(all.Length);
        bool low = IsLow(height);
        int room = Room(width);
        foreach (var group in all.GroupBy(one => one.Toast.Spot))
        {
            int least = group.Max(one => RowKit.Widest(Rows(one, room, 0, 1, low, theme)));
            foreach (Shown one in group)
            {
                double left = Left(one.Toast, one.Start);
                if (left <= 0) continue;
                List<Row> rows = Rows(one, room, least, one.Toast.Time is { TotalSeconds: > 0 and var time } ? left / time : 1, low, theme);
                if (left < FadeSeconds) rows = Faded(rows, 1 - left / FadeSeconds, theme);
                cards.Add(new Card(group.Key, rows, low ? 0 : one.Toast.Look.Gap));
            }
        }

        return cards;
    }

    /// <summary>The rows of a message. When its component fails now, for example because its data changes, the last ones stay.</summary>
    private static List<Row> Rows(Shown one, int room, int least, double left, bool low, UiTheme theme)
    {
        try
        {
            return one.Rows = one.Toast.Rows(room, least, left, low, theme);
        }
        catch (Exception)
        {
            return one.Rows;
        }
    }

    private static List<Row> Faded(List<Row> rows, double amount, UiTheme theme) =>
        [.. rows.Select(row => row.Select(s => new TextSegment(s.Text, Layers.Dimmed(s.Style, theme, amount * 0.8))).ToList())];

    /// <summary>Draws the messages over the page. The newest one is always there, the older ones as long as there is room.</summary>
    public void Cover(ScreenBuffer page, UiTheme theme)
    {
        foreach (var group in _cards.GroupBy(card => card.Spot))
        {
            int edge = page.Height >= 8 ? 1 : 0, sides = page.Width >= 24 ? 1 : 0, room = page.Height - 2 * edge, used = 0;
            var shown = new List<Card>();
            foreach (Card card in group.Reverse())
            {
                if (shown.Count > 0 && used + card.Rows.Count + card.Gap > room) break;
                used += card.Rows.Count + (shown.Count > 0 ? card.Gap : 0);
                shown.Insert(0, card);
            }

            int y = group.Key switch
            {
                Spot.TopLeft or Spot.Top or Spot.TopRight => edge,
                Spot.BottomLeft or Spot.Bottom or Spot.BottomRight => page.Height - edge - used,
                _ => (page.Height - used) / 2,
            };
            y = Math.Max(0, y);
            foreach (Card card in shown)
            {
                int width = RowKit.Widest(card.Rows);
                Layers.PutAt(page, card.Rows, Layers.Column(page.Width, width, group.Key, sides), y);
                y += card.Rows.Count + card.Gap;
            }
        }
    }

    /// <summary>
    /// The same for a moving picture, which is only as high as it has to be. A high one gets the messages on top of it. A low one, for
    /// example one progress bar, would be hidden, so they stand above it.
    /// </summary>
    public List<Row> Cover(List<Row> rows, int width, int height, UiTheme theme)
    {
        List<Card> cards = _cards;
        if (cards.Count == 0) return rows;
        int need = cards.Sum(card => card.Rows.Count + card.Gap);
        if (rows.Count >= need + 3 && RowKit.Widest(rows) > 0)
        {
            var page = ScreenBuffer.Create(width, rows.Count);
            TextLayout.Draw(page, 0, 0, rows, rows.Count);
            Cover(page, theme);
            return RowKit.FromBuffer(page);
        }

        var above = new List<Row>();
        foreach (Card card in cards)
        {
            int x = Layers.Column(width, RowKit.Widest(card.Rows), card.Spot, 0);
            above.AddRange(card.Rows.Select(row => RowKit.Of(RowKit.Space(x), default).Put(row)));
        }

        // The picture itself is more important than old messages.
        int free = Math.Max(0, height - rows.Count);
        if (above.Count > free) above.RemoveRange(0, above.Count - free);
        return [.. above, .. rows];
    }
}
