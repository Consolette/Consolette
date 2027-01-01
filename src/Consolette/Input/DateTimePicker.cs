namespace Consolette;

/// <summary>
/// Asks for a day and a time together: <c>new DateTimePicker("Start").Step(15).Ask()</c>. Tab or Enter goes from the day to
/// the time. The short way is <c>UI.PickDateTime("Start")</c>.
/// </summary>
public sealed partial class DateTimePicker : DatePrompt<DateTimePicker, DateTime>
{
    private readonly TimeParts _time = new();
    private TimePickerStyle _timeLook = TimePickerStyles.Simple;
    private TimeOnly? _start;
    private DateTime? _now;
    private bool _begun, _onTime;

    /// <summary>Creates the question.</summary>
    public DateTimePicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public DateTimePicker(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The minutes go in steps of so many: <c>Step(15)</c> gives 14:00, 14:15, 14:30 and so on.</summary>
    public DateTimePicker Step(int minutes)
    {
        _time.Step = minutes;
        return this;
    }

    /// <summary>Sets the first and the last time of a day that can be chosen. <c>Range</c> does the same for the days.</summary>
    public DateTimePicker Times(TimeOnly from, TimeOnly to)
    {
        _time.Range(from, to);
        return this;
    }

    /// <summary>The hours go from 1 to 12, with AM and PM.</summary>
    public DateTimePicker AmPm(bool on = true)
    {
        _time.Twelve = on;
        return this;
    }

    /// <summary>Sets the day and the time that are shown at the start. Without it this is now, or the next possible time.</summary>
    public DateTimePicker Start(DateTime moment)
    {
        (_start, _begun) = (TimeOnly.FromDateTime(moment), false);
        return Start(DateOnly.FromDateTime(moment));
    }

    /// <summary>Applies a preset from <see cref="TimePickerStyles"/> to the time. It is shown beside the calendar.</summary>
    public DateTimePicker Style(TimePickerStyle style)
    {
        _timeLook = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override string EnterText => _onTime ? Said("take") : Said("go on");

    /// <summary>One look at the clock for the day and the time, so that midnight cannot come between them.</summary>
    private DateTime Moment => _now ??= UI.Output.Clock.GetLocalNow().DateTime;

    private protected override DateOnly Soonest
    {
        get
        {
            _ = _time.Near(TimeOnly.FromDateTime(Moment), out bool isTomorrow);
            return isTomorrow ? DateText.Moved(DayOf(Moment), 1) : DayOf(Moment);
        }
    }

    private TimeParts Time
    {
        get
        {
            if (_begun) return _time;
            _begun = true;
            _time.Value = _start ?? _time.Near(TimeOnly.FromDateTime(Moment));
            _time.GoTo(0);
            return _time;
        }
    }

    private protected override void DefaultChanged(DateTime value) => Start(value);

    private protected override void Clear()
    {
        base.Clear();
        (_begun, _onTime, _now) = (false, false, null);
    }

    private protected override bool NextPart()
    {
        if (_onTime || TypedProblem is not null || Why(Day) is not null) return false;
        return GoToTime();
    }

    private bool GoToTime()
    {
        Time.GoTo(0);
        (_onTime, Day) = (true, Day);
        return true;
    }

    private bool GoToDays()
    {
        _onTime = false;
        return true;
    }

    private protected override (string Key, string What)[] ChangesWith => _onTime ? [("↑↓", "change")] : base.ChangesWith;

    private protected override IEnumerable<(string Key, string Text)> PartKeys => !_onTime ? base.PartKeys : IsSpoken ? TimeParts.Keys : [];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (!_onTime) return key.Key == ConsoleKey.Tab || key.KeyChar == ' ' ? GoToTime() : base.Use(key);
        // A form uses Tab to go on. Alone the question turns between its two parts.
        if (key.Key == ConsoleKey.Tab) return !InForm && GoToDays();
        return Time.Use(key) || (key.Key is ConsoleKey.LeftArrow or ConsoleKey.Backspace && GoToDays());
    }

    /// <summary>A click goes to the days or to a part of the time.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (Time.Click(click))
        {
            (_onTime, Day) = (true, Day);
            return true;
        }

        bool before = _onTime;
        _onTime = false;
        if (base.Clicked(click)) return true;
        _onTime = before;
        return false;
    }

    private protected override bool TryRead(out DateTime answer, out string problem)
    {
        answer = Day.ToDateTime(Time.Value);
        problem = TypedProblem ?? Why(Day) ?? (HasDefault && answer == DefaultValue ? null : _time.Problem) ?? string.Empty;
        return problem.Length == 0;
    }

    private protected override Row Describe(DateTime answer, UiTheme theme) =>
        RowKit.Of($"{TextOf(DateOnly.FromDateTime(answer))}  {_time.Text(TimeOnly.FromDateTime(answer))}", theme.AccentStyle.Bold(false));

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0 && HasDefault) return null;
        // A day without a time is only half of the answer.
        if (DateText.TryDay(line, Day, Now, out _) || !DateText.TryMoment(line, Day, Now, out DateTime moment))
            return DateText.TwoDays(line, Day) ?? Said("Please type a date and a time like 2026-12-28 14:30.");
        GoToTime();
        (Day, Time.Value) = (DateOnly.FromDateTime(moment), TimeOnly.FromDateTime(moment));
        return null;
    }

    private Row Field(UiTheme theme, bool active, int room)
    {
        TimeParts time = Time;
        time.Owner = this;
        Row clock = time.Line(theme, active && _onTime, _timeLook.Tone, room);
        if (!_onTime) clock = time.Marked(clock.OnStyle(theme.TextStyle));
        if (IsTyping) return DayRow(theme, active, room);
        int left = room - clock.Columns() - 2;
        Row day = RowKit.Of(TextOf(Day, Math.Max(6, left)), (active && !_onTime ? DayLook.Tone.Style(theme).Bold() : theme.TextStyle));
        if (Clickable is { } part) day = ClickMap.Mark(day, part, Day.DayNumber);
        return left < 6 ? _onTime ? clock : day : day.Put("  ", default).Put(clock);
    }

    private protected override PromptParts Inside(UiTheme theme, bool active) => With(theme,
        field: room => Field(theme, active, room), fieldRoom: 25, openRows: 8,
        body: DayLook.Shape == DatePickerShape.Line && _timeLook.Shape == TimePickerShape.Line ? null : (room, rows) => Body(theme, active, room, rows),
        keys: room => !_onTime ? DayKeys(theme, room)
            : PromptLook.Keys(room, string.Empty, theme, ("↑↓", "change"), ("←→", "next part"), ("Enter", EnterText), ("Tab", "day"), ("0-9", "type")));

    /// <summary>The calendar, and beside it the picture of the time when there is room.</summary>
    private List<Row> Body(UiTheme theme, bool active, int room, int rows)
    {
        List<Row> days = Days(theme, active && !_onTime, room, rows);
        int wide = RowKit.Widest(days);
        if (_timeLook.Shape == TimePickerShape.Line || Time.Picture(_timeLook, theme, active && _onTime, room - wide - 4, rows) is not { } clock) return days;
        if (days.Count == 0) return clock;
        // The time stands in the middle of the height of the calendar.
        int above = Math.Max(0, (days.Count - clock.Count) / 2);
        for (int i = 0; i < clock.Count; i++)
        {
            while (days.Count <= above + i) days.Add([]);
            days[above + i].Pad(wide + 4).Put(clock[i]);
        }

        return days;
    }
}
