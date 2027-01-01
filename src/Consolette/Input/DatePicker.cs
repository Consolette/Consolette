namespace Consolette;

/// <summary>
/// Asks for a day with a calendar: <c>new DatePicker("Delivery").Range(first, last).Ask()</c>.
/// The short way is <c>UI.PickDate("Delivery")</c>.
/// </summary>
public sealed class DatePicker : DatePrompt<DatePicker, DateOnly>
{
    /// <summary>Creates the question.</summary>
    public DatePicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public DatePicker(IInputReader reader) : base(null, reader)
    {
    }

    private protected override void DefaultChanged(DateOnly value) => Start(value);

    private protected override bool TryRead(out DateOnly answer, out string problem)
    {
        answer = Day;
        problem = TypedProblem ?? Why(Day) ?? string.Empty;
        return problem.Length == 0;
    }

    private protected override Row Describe(DateOnly answer, UiTheme theme) => RowKit.Of(TextOf(answer), theme.AccentStyle.Bold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        if (!DateText.TryDay(line, Day, Now, out DateOnly day)) return NoDay(line) + ".";
        Day = day;
        return null;
    }
}

/// <summary>Some days in a row: the first and the last one. <c>(DateOnly from, DateOnly to) = UI.PickDates("Trip");</c></summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
public readonly record struct DateSpan(DateOnly From, DateOnly To)
{
    /// <summary>The number of days, with the first and the last one.</summary>
    public int Days => To.DayNumber - From.DayNumber + 1;

    /// <summary>True when the day is one of them.</summary>
    public bool Contains(DateOnly day) => From <= day && day <= To;
}

/// <summary>
/// Asks for the first and the last day of something: <c>new DateSpanPicker("Trip").MaxDays(14).Ask()</c>. Enter takes the
/// first day, then the last one; Backspace goes back. The short way is <c>UI.PickDates("Trip")</c>.
/// </summary>
public sealed partial class DateSpanPicker : DatePrompt<DateSpanPicker, DateSpan>
{
    private DateOnly? _first, _last;
    private int _fewest = 1, _most = int.MaxValue;

    /// <summary>Creates the question.</summary>
    public DateSpanPicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public DateSpanPicker(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Sets the days for a user who only presses Enter, and for a program that runs without a terminal.</summary>
    public DateSpanPicker Default(DateOnly from, DateOnly to) => Default(new DateSpan(from, to));

    /// <summary>The answer has at least so many days, with the first and the last one.</summary>
    public DateSpanPicker MinDays(int days)
    {
        _fewest = Math.Max(1, days);
        return this;
    }

    /// <summary>The answer has at most so many days, with the first and the last one.</summary>
    public DateSpanPicker MaxDays(int days)
    {
        _most = Math.Max(1, days);
        return this;
    }

    private protected override void DefaultChanged(DateSpan value)
    {
        value = Ordered(value.From, value.To);
        (_first, _last) = (value.From, value.To);
        Start(value.To);
    }

    private protected override (DateOnly From, DateOnly To)? Between => _first is { } first ? (Ordered(first, _last ?? Day).From, Ordered(first, _last ?? Day).To) : null;

    private protected override string EnterText => _first is null ? Said("first day") : Said("last day");

    private static DateSpan Ordered(DateOnly a, DateOnly b) => a <= b ? new DateSpan(a, b) : new DateSpan(b, a);

    private protected override void Clear()
    {
        base.Clear();
        (_first, _last) = (null, null);
        if (HasDefault) DefaultChanged(DefaultValue);
    }

    /// <summary>Takes the first day. The second Enter gives the answer.</summary>
    private protected override bool NextPart()
    {
        if (_first is not null || TypedProblem is not null || Why(Day) is not null) return false;
        (_first, Day) = (Day, Day);
        return true;
    }

    /// <summary>The first click takes the first day and the next one the last day. A default is there from the start, so a click begins with new days.</summary>
    private protected override void Pick(DateOnly day, bool isDouble)
    {
        if (_last is not null) (_first, _last) = (null, null);
        if (_first is { } first)
        {
            base.Pick(day, isDouble && day != first);
            return;
        }

        Day = day;
        NextPart();
    }

    private protected override bool Back()
    {
        if (_first is not { } first) return false;
        (_first, _last, Day) = (null, null, first);
        return true;
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (key.KeyChar == ' ') return NextPart();
        // A default is there from the start. The first other key begins with new days.
        if (_last is not null && key.Key is not (ConsoleKey.Enter or ConsoleKey.Tab or ConsoleKey.Backspace))
        {
            (DateOnly? first, DateOnly? last) = (_first, _last);
            (_first, _last) = (null, null);
            Day = first!.Value;
            if (base.Use(key)) return true;
            (_first, _last, Day) = (first, last, last!.Value);
            return false;
        }

        return base.Use(key);
    }

    private protected override bool TryRead(out DateSpan answer, out string problem)
    {
        DateOnly first = _first ?? Day, last = _last ?? Day;
        answer = Ordered(first, last);
        problem = TypedProblem ?? Why(answer.From) ?? Why(answer.To)
            ?? (answer.Days < _fewest ? Said($"Please choose at least {_fewest} days") : answer.Days > _most ? _most == 1 ? Said("Please choose one day") : Said($"Please choose at most {_most} days") : string.Empty);
        return problem.Length == 0;
    }

    private protected override Row Describe(DateSpan answer, UiTheme theme) => Span(answer, theme.AccentStyle.Bold(false), theme, int.MaxValue);

    /// <summary>"11 Jan – 15 Jan 2027  5 days", shorter when there is less room.</summary>
    private Row Span(DateSpan span, UiStyle style, UiTheme theme, int room)
    {
        string first = TextOf(span.From), last = TextOf(span.To), year = $" {span.To.Year:0000}";
        if (last.EndsWith('.')) year += "."; // some languages write "15. 1. 2027."
        // The year stands only once: "Fri, 15 Jan – Fri, 29 Jan 2027".
        if (span.From.Year == span.To.Year && first.EndsWith(year, StringComparison.Ordinal) && last.EndsWith(year, StringComparison.Ordinal)) first = first[..^year.Length];
        for (int wide = 16; wide >= 6 && first.Length + last.Length + 3 > room; wide -= 5) (first, last) = (TextOf(span.From, wide), TextOf(span.To, wide));
        Row row = RowKit.Of(first, style).Put(" – ", theme.MutedStyle).Put(last, style);
        string days = span.Days == 1 ? "  " + Said("1 day") : "  " + Said($"{RowKit.Number(span.Days)} days");
        return row.Columns() + days.Length <= room ? row.Put(days, theme.MutedStyle) : row;
    }

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        if (!DateText.TryDays(line, Day, Now, out DateOnly first, out DateOnly last)) return DateText.TwoDays(line, Day) ?? Said("Please write two dates like 2026-12-28 2026-12-31.");
        (_first, _last) = (first, last);
        return null;
    }

    private Row Field(UiTheme theme, bool active, int room)
    {
        if (_first is not { } first) return DayRow(theme, active, room).Put(room >= 24 && !IsTyping ? RowKit.Of(" – …", theme.MutedStyle) : []);
        if (!IsTyping) return Span(Ordered(first, _last ?? Day), DayLook.Tone.Style(theme).Bold(active), theme, room);
        Row row = RowKit.Of(TextOf(first, 11), theme.TextStyle).Put(" – ", theme.MutedStyle);
        return row.Put(DayRow(theme, active, Math.Max(4, room - row.Columns())));
    }

    private protected override PromptParts Inside(UiTheme theme, bool active) => With(theme,
        field: room => Field(theme, active, room), fieldRoom: 16, openRows: 8,
        body: DayLook.Shape == DatePickerShape.Line ? null : (room, rows) => Days(theme, active, room, rows),
        keys: room => DayKeys(theme, room));
}
