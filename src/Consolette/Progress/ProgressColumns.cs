namespace Consolette;

/// <summary>
/// The columns of a <see cref="Progress"/>, from left to right:
/// <c>progress.Columns(c => c.Name().Bar().Bytes().Speed().TimeLeft())</c>. In a narrow window the less important ones
/// disappear, so that the bar always has room.
/// </summary>
public sealed class ProgressColumns
{
    /// <summary>One cell: the task, its values of this moment, the time since the picture began and the columns of the window.</summary>
    internal readonly record struct Cell(ProgressTask Task, ProgressTask.Moment Now, UiTheme Theme, TimeSpan Time, bool IsSum, int Room);

    /// <summary>
    /// How a column is drawn. <paramref name="Rank"/>: the smallest one disappears first, 0 never does.
    /// <paramref name="Least"/>: columns that are always kept free, so nothing jumps when a number gets longer.
    /// </summary>
    internal sealed record Column(Kind Kind, int Rank, bool Right, Func<Cell, Row> Draw, Func<Cell, int>? Least = null);

    internal enum Kind
    {
        Sign,
        Name,
        Bar,
        Amount,
        Tally,
        Other,
    }

    internal List<Column> All { get; } = [];

    internal ProgressBarStyle? BarLook { get; private set; }

    internal SpinnerStyle? SpinnerLook { get; private set; }

    internal bool HasBytes { get; private set; }

    internal bool HasAmount => All.Exists(c => c.Kind == Kind.Amount);

    internal bool HasNote { get; private set; }

    /// <summary>Shows only warnings.</summary>
    internal static Column WarningNote { get; } = new(Kind.Other, 1, false, c => c.Now.Warned ? NoteRow(c) : []);

    /// <summary>How many pieces failed or were skipped. It is more important than the time and the numbers.</summary>
    internal Column Tally => field ??= new(Kind.Tally, 7, false,
        c => RowKit.Of(c.Now.Tally(withGood: !HasAmount && c.Room >= 60, onlyWorst: c.Room < 44), c.Now.Failed > 0 ? c.Theme.ErrorStyle.Bold(false) : c.Theme.MutedStyle));

    /// <summary>The sign of a task that has ended, for columns that have none. Nobody could see without colors that it failed.</summary>
    internal static Column EndSign { get; } = new(Kind.Sign, 0, false, _ => []);

    internal static ProgressColumns Usual() => new ProgressColumns().Spinner().Name().Bar().Percent().TimeLeft().Note();

    internal static ProgressColumns Sizes() => new ProgressColumns().Spinner().Name().Bar().Percent().Bytes().Speed().TimeLeft().Note();

    private ProgressColumns Add(Kind kind, int rank, bool right, Func<Cell, Row> draw, Func<Cell, int>? least = null)
    {
        All.Add(new Column(kind, rank, right, draw, least));
        return this;
    }

    /// <summary>A spinner while the task runs, then a sign that says how it went. Without this column the sign comes in front at the end.</summary>
    public ProgressColumns Spinner(SpinnerStyle? style = null)
    {
        SpinnerLook = style;
        return Add(Kind.Sign, 0, false, _ => []);
    }

    /// <summary>A spinner of your own icons, which can be signs, emoji or words: <c>c.Spinner("◐", "◓", "◑", "◒").Name().Bar()</c>.</summary>
    public ProgressColumns Spinner(params string[] icons) => Spinner(SpinnerStyle.From(icons));

    /// <summary>The name of the task.</summary>
    public ProgressColumns Name() => Add(Kind.Name, 0, false, c => c.Task.LabelLine.Row(c.Theme,
        c.IsSum ? c.Theme.TextStyle.Bold() : c.Now.State is WorkState.Waiting or WorkState.Skipped ? c.Theme.MutedStyle : c.Theme.TextStyle));

    /// <summary>The bar. It takes all the room that the others leave.</summary>
    public ProgressColumns Bar(ProgressBarStyle? style = null)
    {
        BarLook = style;
        return Add(Kind.Bar, 0, false, _ => []);
    }

    /// <summary>The finished part in percent.</summary>
    public ProgressColumns Percent(int decimals = 0)
    {
        double steps = Math.Pow(10, decimals = Math.Clamp(decimals, 0, 6));
        string format = "0" + (decimals == 0 ? "" : "." + new string('0', decimals));
        return Add(Kind.Other, 7, true,
            // Rounded down: only a finished task says 100%.
            c => c.Now.Part is not { } part || c.Now.State == WorkState.Waiting ? [] : RowKit.Of(
                (Math.Floor(part * 100 * steps + 1e-9) / steps).ToString(format, System.Globalization.CultureInfo.InvariantCulture) + "%", Number(c)),
            _ => 4 + (decimals == 0 ? 0 : decimals + 1));
    }

    /// <summary>What is done and what there is: "12 of 40". With a unit: "12 of 40 files".</summary>
    public ProgressColumns Count(StyledLine? unit = null) => CountIn(unit.Plain());

    private ProgressColumns CountIn(string unit) => Add(Kind.Amount, 5, true,
        c => RowKit.Of(CountText(c.Now, unit), Number(c)),
        c => c.Now.Max is { } max ? CharacterWidth.Width(CountText(c.Now with { Value = max }, unit)) : 0);

    /// <summary>What is done and what there is as sizes: "3.2 of 10 MB".</summary>
    public ProgressColumns Bytes()
    {
        HasBytes = true;
        return Add(Kind.Amount, 5, true,
            c => RowKit.Of(AmountText(c.Now) ?? BytesText(c.Now), Number(c)),
            c => c.Now.Max is { } max ? BytesText(c.Now with { Value = max * 0.999 }).Length : 0);
    }

    /// <summary>How much gets done in a second: "1.4 MB/s" beside <see cref="Bytes"/>, else "120 /s".</summary>
    public ProgressColumns Speed(StyledLine? unit = null) => SpeedIn(unit.Plain());

    private ProgressColumns SpeedIn(string unit) => Add(Kind.Other, 3, true,
        c => SpeedOf(c) is { } speed ? RowKit.Of(SpeedText(speed, unit), c.Theme.MutedStyle) : [],
        _ => HasBytes ? 9 : 6 + (unit.Length > 0 ? unit.Length + 1 : 0));

    /// <summary>The time since the task began.</summary>
    public ProgressColumns Time() => Add(Kind.Other, 4, true,
        c => c.Now.State == WorkState.Waiting ? [] : RowKit.Of(WorkText.Clock(c.Now.Elapsed), c.Theme.MutedStyle), _ => 4);

    /// <summary>The time that is left. At the end it is the time that the task needed.</summary>
    public ProgressColumns TimeLeft() => Add(Kind.Other, 6, false, LeftRow, _ => 9);

    /// <summary>The text that the work gives with <see cref="ProgressTask.Note"/>.</summary>
    public ProgressColumns Note()
    {
        HasNote = true;
        All.Add(NoteColumn);
        return this;
    }

    internal static Column NoteColumn { get; } = new(Kind.Other, 1, false, NoteRow);

    private static Row NoteRow(Cell cell) => RowKit.Of(cell.Now.Note, cell.Now.Warned ? cell.Theme.WarningStyle : cell.Theme.MutedStyle);

    /// <summary>A text of your own: <c>.Text(task => UI.Line().Muted(task.Name))</c>. It is asked for every picture.</summary>
    public ProgressColumns Text(Func<ProgressTask, StyledLine> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Add(Kind.Other, 2, false, c => c.IsSum ? [] : text(c.Task).Row(c.Theme, c.Theme.TextStyle));
    }

    /// <summary>
    /// A cell of your own, drawn by any component: <c>.Show(task => new Sparkline(speeds[task]), 12)</c>. It has always so many columns and
    /// one row, and it is asked for every picture.
    /// </summary>
    public ProgressColumns Show(Func<ProgressTask, UiComponent> cell, int columns = 12)
    {
        ArgumentNullException.ThrowIfNull(cell);
        columns = Math.Max(1, columns);
        return Add(Kind.Other, 2, false, c => c.IsSum || cell(c.Task).RowsFor(columns) is not { Count: > 0 } rows ? [] : rows[0], _ => columns);
    }

    // ------------------------------------------------------------------ texts

    private static UiStyle Number(Cell cell) => cell.Now.State switch
    {
        _ when cell.Now.IsTooMuch => cell.Theme.WarningStyle,
        WorkState.Done => cell.Theme.SuccessStyle,
        WorkState.Running or WorkState.Warning => cell.Theme.TextStyle,
        _ => cell.Theme.MutedStyle,
    };

    private static string CountText(ProgressTask.Moment now, string unit) =>
        (now.Max is { } max ? Said($"{WorkText.Count(now.Value)} of {WorkText.Count(max)}") : WorkText.Count(now.Value))
        + (unit.Length > 0 ? " " + unit : "");

    private static string BytesText(ProgressTask.Moment now) =>
        now.Max is { } max ? WorkText.Bytes(now.Value, max) : WorkText.Bytes(now.Value);

    /// <summary>The amount for a line without a bar, or null when no column shows one.</summary>
    internal string? AmountText(ProgressTask.Moment now) =>
        !HasAmount || now.Value == 0 && now.Max is null ? null
        : !HasBytes ? CountText(now, string.Empty)
        : now.Max is { } max && now.Value >= max && !now.IsTooMuch ? WorkText.Size(max) : BytesText(now);

    private static double? SpeedOf(Cell cell) => cell.Now.State switch
    {
        WorkState.Running => cell.Task.Forecast.Speed,
        WorkState.Done or WorkState.Warning when cell.Now.Elapsed.TotalSeconds >= 0.1 && cell.Now.Value > cell.Now.From => (cell.Now.Value - cell.Now.From) / cell.Now.Elapsed.TotalSeconds,
        _ => null,
    };

    // Slow work gets a longer time, so that there is always a number to read: 30 files/min, 12 files/h.
    private string SpeedText(double speed, string unit)
    {
        if (HasBytes) return WorkText.Bytes(speed) + "/s";
        (speed, string time) = speed switch { >= 0.995 or <= 0 => (speed, "/s"), >= 1 / 60.0 => (speed * 60, "/min"), _ => (speed * 3600, "/h") };
        return $"{WorkText.Count(speed >= 100 ? Math.Round(speed) : Math.Round(speed, 1))} {unit}{time}";
    }

    private static Row LeftRow(Cell cell)
    {
        UiStyle quiet = cell.Theme.MutedStyle;
        return cell.Now.State switch
        {
            WorkState.Waiting => RowKit.Of(Said("waiting"), quiet),
            WorkState.Paused => RowKit.Of(Said("paused"), cell.Theme.WarningStyle),
            WorkState.Stopped => RowKit.Of(Said("stopped"), quiet),
            WorkState.Running when cell.Now.Max is not null => cell.Task.Forecast.Left is { } left
                ? RowKit.Of(Said($"{WorkText.Left(left)} left"), quiet)
                : [],
            WorkState.Running => RowKit.Of(WorkText.Clock(cell.Now.Elapsed), quiet),
            _ => RowKit.Of(WorkText.Took(cell.Now.Elapsed), quiet),
        };
    }
}
