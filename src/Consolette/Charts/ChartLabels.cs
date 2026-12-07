using System.Globalization;

namespace Consolette;

/// <summary>What the horizontal axis of a chart shows.</summary>
internal enum ChartPositions
{
    /// <summary>Only the order of the values. No labels.</summary>
    Order,

    /// <summary>A text for every value.</summary>
    Text,

    /// <summary>Numbers.</summary>
    Number,

    /// <summary>A date, a time or both.</summary>
    Time,

    /// <summary>A length of time.</summary>
    Duration,
}

/// <summary>The labels below a chart. They never touch each other: when there is no room, some are left out.</summary>
internal static class ChartLabels
{
    /// <summary>Two labels have at least this many spaces between them.</summary>
    private const int Between = 2;

    private static readonly long[] TimeSteps =
    [
        .. new[] { 1L, 2, 5, 10, 20, 50, 100, 200, 500 }.Select(n => n * TimeSpan.TicksPerMillisecond),
        .. new[] { 1L, 2, 5, 10, 15, 30 }.Select(n => n * TimeSpan.TicksPerSecond),
        .. new[] { 1L, 2, 5, 10, 15, 30 }.Select(n => n * TimeSpan.TicksPerMinute),
        .. new[] { 1L, 2, 3, 6, 12 }.Select(n => n * TimeSpan.TicksPerHour),
        .. new[] { 1L, 2, 7, 14 }.Select(n => n * TimeSpan.TicksPerDay),
    ];

    private static readonly int[] MonthSteps = [1, 2, 3, 6, 12, 24, 60, 120, 240, 600, 1200];

    /// <summary>
    /// The labels that fit, with the column of their middle. The plot has <paramref name="width"/> columns; labels may
    /// start <paramref name="margin"/> columns left of it.
    /// </summary>
    public static List<(int Column, int Start, string Text)> Fit(
        ChartPositions kind, double low, double high, IReadOnlyList<string> texts, int width, int margin, string? format = null, string unit = "")
    {
        if (width < 1 || kind == ChartPositions.Order) return [];
        int Column(double at) => high > low ? (int)Math.Round((at - low) / (high - low) * (width - 1)) : (width - 1) / 2;

        if (kind == ChartPositions.Text)
        {
            int first = Math.Max(0, (int)Math.Ceiling(low)), last = Math.Min(texts.Count - 1, (int)high);
            if (last < first) return [];
            return Texts([.. Enumerable.Range(first, last - first + 1).Select(i => (Column(i), texts[i]))], width, margin, Between);
        }

        foreach (List<(double At, string Text)> labels in kind == ChartPositions.Number ? Numbers(low, high, width, format, unit)
            : kind == ChartPositions.Time ? Times(low, high) : Durations(low, high))
        {
            if (labels.Count > width) continue;
            if (Place([.. labels.Select(l => (Column(l.At), l.Text))], width, margin, Between) is { Count: > 0 } placed) return placed;
        }

        return [];
    }

    /// <summary>All texts, or every second one, every third one and so on, until they fit.</summary>
    public static List<(int Column, int Start, string Text)> Texts(List<(int Column, string Text)> labels, int width, int margin, int between)
    {
        int longest = Math.Max(6, (width + margin) / Math.Clamp(labels.Count, 1, 4) - between);
        for (int every = Math.Max(1, labels.Count / Math.Max(1, width)); ; every++)
        {
            var chosen = new List<(int, string)>();
            for (int i = 0; i < labels.Count; i += every) chosen.Add((labels[i].Column, RowKit.Shorten(labels[i].Text, longest)));
            if (Place(chosen, width, margin, between) is { } placed) return placed;
            if (chosen.Count <= 1) return [];
        }
    }

    /// <summary>The labels as one row that starts <paramref name="margin"/> columns left of the plot.</summary>
    public static Row Row(List<(int Column, int Start, string Text)> labels, int margin, UiStyle style)
    {
        var row = new Row();
        int used = -margin;
        foreach ((_, int start, string text) in labels)
        {
            row.Put(RowKit.Space(start - used) + text, style);
            used = start + CharacterWidth.Width(text);
        }

        return row;
    }

    /// <summary>Puts every label below its column. Null when two of them would touch.</summary>
    private static List<(int Column, int Start, string Text)>? Place(List<(int Column, string Text)> labels, int width, int margin, int between)
    {
        var placed = new List<(int Column, int Start, string Text)>(labels.Count);
        int free = -margin;
        foreach ((int column, string text) in labels)
        {
            int size = CharacterWidth.Width(text);
            if (size == 0) continue;
            int start = Math.Max(-margin, Math.Min(column - (size - 1) / 2, width - size));
            if (start < free || start + size > width) return null;
            placed.Add((column, start, text));
            free = start + size + between;
        }

        return placed;
    }

    private static IEnumerable<List<(double, string)>> Numbers(double low, double high, int width, string? format, string unit)
    {
        double step = ChartAxis.RoundUp((high - low) / Math.Max(1, width / 3.0));
        for (int i = 0; i < 12; i++, step = ChartAxis.RoundUp(step * 1.01))
        {
            var values = new List<double>();
            for (double n = Math.Ceiling(low / step - 1e-9); n * step <= high + step * 1e-9 && values.Count <= width; n++) values.Add(n * step);
            string[] texts = ChartAxis.Texts(values, format, unit);
            yield return [.. values.Select((v, k) => (v, texts[k]))];
        }
    }

    private static IEnumerable<List<(double, string)>> Durations(double low, double high)
    {
        foreach (long step in TimeSteps)
        {
            if ((high - low) / step > 300) continue;
            var labels = new List<(double, string)>();
            for (long at = (long)Math.Ceiling(low / step) * step; at <= high; at += step)
            {
                TimeSpan time = TimeSpan.FromTicks(at);
                string text = step < TimeSpan.TicksPerSecond ? time.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "s"
                    : high < TimeSpan.TicksPerHour ? $"{(int)time.TotalMinutes}:{Math.Abs(time.Seconds):00}"
                    : step < TimeSpan.TicksPerMinute ? $"{(int)time.TotalHours}:{Math.Abs(time.Minutes):00}:{Math.Abs(time.Seconds):00}"
                    : step < TimeSpan.TicksPerDay ? $"{(int)time.TotalHours}:{Math.Abs(time.Minutes):00}"
                    : (int)time.TotalDays + "d";
                labels.Add((at, text));
            }

            yield return labels;
        }
    }

    private static IEnumerable<List<(double, string)>> Times(double low, double high)
    {
        var from = new DateTime((long)Math.Clamp(low, 0, DateTime.MaxValue.Ticks));
        var to = new DateTime((long)Math.Clamp(high, 0, DateTime.MaxValue.Ticks));
        bool days = from.Date != to.Date;
        foreach (long step in TimeSteps)
        {
            if ((high - low) / step > 300) continue;
            // Weeks start on Monday, like the first day of the calendar of .NET.
            var labels = new List<(double, string)>();
            for (long at = (from.Ticks + step - 1) / step * step; at <= to.Ticks; at += step)
            {
                var time = new DateTime(at);
                string format = step >= TimeSpan.TicksPerDay || (days && time.TimeOfDay.Ticks == 0) ? "MMM d"
                    : step < TimeSpan.TicksPerSecond ? "HH:mm:ss.fff" : step < TimeSpan.TicksPerMinute ? "HH:mm:ss" : "HH:mm";
                labels.Add((at, time.ToString(format, CultureInfo.InvariantCulture)));
            }

            yield return labels;
        }

        foreach (int step in MonthSteps)
        {
            var labels = new List<(double, string)>();
            int month = from.Year * 12 + from.Month - 1 + (from.Day > 1 || from.TimeOfDay.Ticks > 0 ? 1 : 0);
            for (int at = (month + step - 1) / step * step; at / 12 is >= 1 and <= 9999; at += step)
            {
                var time = new DateTime(at / 12, at % 12 + 1, 1);
                if (time > to || labels.Count > 300) break;
                labels.Add((time.Ticks, time.ToString(step >= 12 || time.Month == 1 ? "yyyy" : "MMM", CultureInfo.InvariantCulture)));
            }

            yield return labels;
        }

        // Shorter than one step: the two ends.
        yield return [(low, RowKit.Text(from)), (high, RowKit.Text(to))];
        yield return [(low, RowKit.Text(from))];
    }

    /// <summary>The names of the parts of a chart with their marks. They wrap between two names.</summary>
    public static List<Row> Legend(IEnumerable<(Row Mark, string Name)> parts, int width, UiTheme theme, int indent = 0)
    {
        if (indent + 8 > width) indent = 0;
        var rows = new List<Row>();
        Row? row = null;
        int used = 0;
        foreach ((Row mark, string name) in parts)
        {
            int marks = mark.Columns();
            string text = RowKit.Shorten(name, Math.Max(1, width - indent - marks - 1));
            int size = marks + 1 + CharacterWidth.Width(text);
            if (row is null || used + 3 + size > width)
            {
                rows.Add(row = RowKit.Of(RowKit.Space(indent), default));
                used = indent;
            }
            else
            {
                row.Put("   ", default);
                used += 3;
            }

            row.Put(mark).Put(" " + text, theme.TextStyle);
            used += size;
        }

        return rows;
    }
}
