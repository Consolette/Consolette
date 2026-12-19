namespace Consolette;

/// <summary>How a piece of work is: a task of a progress or a step of a list.</summary>
public enum WorkState
{
    /// <summary>It did not begin yet.</summary>
    Waiting,

    /// <summary>It works.</summary>
    Running,

    /// <summary>It stands still for a while.</summary>
    Paused,

    /// <summary>It went well.</summary>
    Done,

    /// <summary>It is done, but somebody should have a look.</summary>
    Warning,

    /// <summary>It went wrong.</summary>
    Failed,

    /// <summary>It was not necessary.</summary>
    Skipped,

    /// <summary>It ended before everything was done.</summary>
    Stopped,
}

/// <summary>Times, sizes and signs, written the same way everywhere.</summary>
internal static class WorkText
{
    public static bool IsEnd(this WorkState state) => state >= WorkState.Done;

    public static Tone Tone(this WorkState state) => state switch
    {
        WorkState.Running => Consolette.Tone.Accent,
        WorkState.Done => Consolette.Tone.Success,
        WorkState.Warning or WorkState.Paused => Consolette.Tone.Warning,
        WorkState.Failed => Consolette.Tone.Error,
        _ => Consolette.Tone.Muted,
    };

    /// <summary>The sign of a state. Running has a spinner instead.</summary>
    public static string Sign(this WorkState state) => UI.Plain ? state.Word() : state switch
    {
        WorkState.Running => "▸",
        WorkState.Done => "✓",
        WorkState.Warning => "!",
        WorkState.Failed => "✗",
        WorkState.Paused => "‖",
        WorkState.Waiting => "○",
        _ => "–",
    };

    /// <summary>
    /// Keeps the lines that matter most when there is not enough room, in their old order, and says what is missing:
    /// "… 12 more: 9 done, 3 waiting". Without a need it changes nothing and returns an empty text.
    /// </summary>
    public static string Crowd<T>(ref List<T> lines, int most, Func<T, WorkState> stateOf, Func<T, long> endOf)
    {
        most = Math.Max(1, most);
        if (lines.Count <= most) return string.Empty;
        int Rank(T line) => stateOf(line) switch
        {
            WorkState.Failed => 0,
            WorkState.Running or WorkState.Paused => 1,
            WorkState.Warning => 2,
            WorkState.Waiting => 3,
            WorkState.Stopped => 4,
            WorkState.Done => 5,
            _ => 6,
        };
        // Of the finished ones the last one is the most interesting.
        var chosen = lines.Select((line, i) => (Rank: Rank(line), End: endOf(line), i))
            .OrderBy(x => x.Rank).ThenByDescending(x => x.Rank == 5 ? x.End : 0).ThenBy(x => x.i)
            .Take(Math.Max(1, most - 1)).Select(x => x.i).ToHashSet();
        List<T> hidden = [.. lines.Where((_, i) => !chosen.Contains(i))];
        lines = [.. lines.Where((_, i) => chosen.Contains(i))];
        if (most == 1) return string.Empty;

        List<(int Count, string State)> states = [.. hidden.GroupBy(stateOf).OrderByDescending(g => g.Key == WorkState.Running).ThenBy(g => g.Key)
            .Select(g => (g.Count(), g.Key == WorkState.Warning ? "with a warning" : g.Key.ToString().ToLowerInvariant()))];
        return states.Count == 1
            ? $"… {hidden.Count} more {states[0].State}"
            : $"… {hidden.Count} more: {string.Join(", ", states.Select(s => $"{s.Count} {s.State}"))}";
    }

    /// <summary>
    /// Of several lines the last one that says something. Without the codes of another program, they would break the picture.
    /// </summary>
    public static string LastLine(string? text)
    {
        ReadOnlySpan<char> rest = text.AsSpan().TrimEnd();
        int cut = rest.LastIndexOfAny('\n', '\r');
        string line = (cut < 0 ? rest : rest[(cut + 1)..]).ToString();
        string clean = RowKit.Clean(line).Trim();
        return clean.Length > 0 || cut < 0 ? clean : LastLine(rest[..cut].ToString());
    }

    private static string Text(double value, string format) => value.ToString(format, UI.Culture);

    /// <summary>How long something took, for reading: "34 ms", "4.2 s", "42 s", "1:05 min", "2:05:10 h".</summary>
    public static string Took(TimeSpan time) => time.TotalSeconds switch
    {
        < 0 => "0 ms",
        < 0.1 => Text(Math.Floor(time.TotalMilliseconds), "0") + " ms",
        < 9.95 => Text(time.TotalSeconds, "0.0") + " s",
        < 60 => Text(Math.Floor(time.TotalSeconds), "0") + " s",
        < 3600 => Clock(time) + " min",
        < 360_000 => Clock(time) + " h",
        _ => $"{Text(Math.Floor(time.TotalDays), "0")} days {time.Hours} h",
    };

    /// <summary>How long something runs already, in whole seconds, so that it is quiet to look at: "12 s", "1:05 min".</summary>
    public static string Runs(TimeSpan time) => time.TotalSeconds < 60 ? Text(Math.Floor(Math.Max(0, time.TotalSeconds)), "0") + " s" : Took(time);

    /// <summary>A time that runs, always in whole seconds: "0:05", "12:40", "1:02:03".</summary>
    public static string Clock(TimeSpan time)
    {
        if (time < TimeSpan.Zero) time = TimeSpan.Zero;
        if (time.TotalHours >= 100) return Text(Math.Floor(time.TotalDays), "0") + " days";
        return time.TotalHours >= 1
            ? $"{Text(Math.Floor(time.TotalHours), "0")}:{Text(time.Minutes, "00")}:{Text(time.Seconds, "00")}"
            : $"{time.Minutes}:{Text(time.Seconds, "00")}";
    }

    /// <summary>The seconds that are left, rounded up, so that the last thing to see is "0:01".</summary>
    public static string Left(double seconds) => Clock(TimeSpan.FromSeconds(Math.Ceiling(Math.Clamp(seconds - 0.25, 0, 1e9))));

    private static readonly string[] Units = ["B", "kB", "MB", "GB", "TB", "PB"];

    /// <summary>A number of bytes, 1000 to a kB: "820 B", "3.2 MB", "145 MB".</summary>
    public static string Bytes(double bytes)
    {
        int unit = UnitOf(bytes);
        return $"{InUnit(bytes, unit, bytes / Math.Pow(1000, unit) < 99.95)} {Units[unit]}";
    }

    /// <summary>A size that does not change any more, without a needless ".0": "10 MB".</summary>
    public static string Size(double bytes)
    {
        int unit = UnitOf(bytes);
        return $"{InUnit(bytes, unit, false)} {Units[unit]}";
    }

    /// <summary>Two sizes in one unit: "3.2 of 10 MB". The first one always has the same number of decimals, so it does not jump.</summary>
    public static string Bytes(double bytes, double total)
    {
        int unit = UnitOf(total);
        return $"{InUnit(bytes, unit, true)} of {InUnit(total, unit, false)} {Units[unit]}";
    }

    private static int UnitOf(double bytes)
    {
        int unit = 0;
        while (Math.Abs(bytes) >= 999.95 && unit < Units.Length - 1)
        {
            bytes /= 1000;
            unit++;
        }

        return unit;
    }

    private static string InUnit(double bytes, int unit, bool alwaysDecimals) =>
        Text(bytes / Math.Pow(1000, unit), unit == 0 ? "0" : alwaysDecimals ? "0.0" : bytes / Math.Pow(1000, unit) < 99.95 ? "0.#" : "0");

    /// <summary>A number of things: whole numbers without decimals, others with one.</summary>
    public static string Count(double value) => Text(value, "#,0.#");
}
