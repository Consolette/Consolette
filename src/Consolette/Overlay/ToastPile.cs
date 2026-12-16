using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The short messages that are on a screen now. It knows their time and draws them over a finished picture. A full screen and
/// the moving pictures use the same one.
/// </summary>
internal sealed class ToastPile(TimeProvider clock, bool isTest)
{
    /// <summary>How often the messages are looked at.</summary>
    public static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(100);

    /// <summary>In the last moment the colors fade.</summary>
    private const double FadeSeconds = 0.4;

    private readonly List<(Toast Toast, long Start)> _all = [];

    public bool IsEmpty
    {
        get
        {
            lock (_all) return _all.Count == 0;
        }
    }

    public void Add(Toast toast)
    {
        lock (_all)
        {
            toast.Open();
            _all.RemoveAll(one => ReferenceEquals(one.Toast, toast)); // shown again: its time starts again
            _all.Add((toast, clock.GetTimestamp()));
            while (_all.Count > Math.Max(1, UI.Toasts.Most)) _all.RemoveAt(0);
        }
    }

    /// <summary>The seconds that are left. In <see cref="UI.Test"/> the time stands still, so no test depends on the speed of the computer.</summary>
    private double Left(Toast toast, long start) =>
        toast.IsClosed ? 0 : toast.Time is not { } time ? double.MaxValue : isTest ? time.TotalSeconds : (time - clock.GetElapsedTime(start)).TotalSeconds;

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
            return rest;
        }
    }

    /// <summary>One message as it looks now.</summary>
    private readonly record struct Card(Spot Spot, List<Row> Rows, int Gap);

    private List<Card> Cards(int width, int height, UiTheme theme)
    {
        var cards = new List<Card>();
        lock (_all)
        {
            foreach (var group in _all.GroupBy(one => one.Toast.Spot))
            {
                bool low = height < 8;
                int room = Math.Max(1, width >= 24 ? width - 2 : width);
                int least = group.Max(one => RowKit.Widest(one.Toast.Rows(room, 0, 1, low, theme)));
                foreach (var (toast, start) in group)
                {
                    double left = Left(toast, start);
                    if (left <= 0) continue;
                    List<Row> rows = toast.Rows(room, least, toast.Time is { TotalSeconds: > 0 and var all } ? left / all : 1, low, theme);
                    if (left < FadeSeconds) rows = Faded(rows, 1 - left / FadeSeconds, theme);
                    cards.Add(new Card(group.Key, rows, low ? 0 : toast.Look.Gap));
                }
            }
        }

        return cards;
    }

    private static List<Row> Faded(List<Row> rows, double amount, UiTheme theme) =>
        [.. rows.Select(row => row.Select(s => new TextSegment(s.Text, Layers.Dimmed(s.Style, theme, amount * 0.8))).ToList())];

    /// <summary>Draws the messages over the page. The newest one is always there, the older ones as long as there is room.</summary>
    public void Cover(ScreenBuffer page, UiTheme theme)
    {
        foreach (var group in Cards(page.Width, page.Height, theme).GroupBy(card => card.Spot))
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
        if (IsEmpty) return rows;
        List<Card> cards = Cards(width, height, theme);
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
