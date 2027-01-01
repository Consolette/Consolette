using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The base of the questions for a day. Arrows move by days and weeks, Page Up and Page Down by months, with Shift or
/// Ctrl by years. A typed date such as "2026-12-28" or "+3" works too.
/// </summary>
public abstract partial class DatePrompt<TSelf, TResult> : Prompt<TSelf, TResult> where TSelf : DatePrompt<TSelf, TResult>
{
    private readonly record struct Marked(DateOnly From, DateOnly To, Tone Tone, string Text);

    private readonly List<Marked> _marks = [];
    private readonly List<Func<DateOnly, string?>> _closed = [];
    private readonly LineEditor _typed = new();
    private DatePickerStyle? _look;
    private DateOnly? _min, _max, _start, _today, _day;
    private DateOnly _before, _shown;
    private DayOfWeek _firstDay = DayOfWeek.Monday;
    private CultureInfo? _culture;
    private (string[] Months, string[] Days)? _names;
    private string? _format;
    private bool _weeks;
    private int _high = 5;

    private protected DatePrompt(StyledLine? label, IInputReader? reader) : base(label, reader)
    {
    }

    // ------------------------------------------------------------------ settings

    /// <summary>Sets the first and the last day that can be chosen.</summary>
    public TSelf Range(DateOnly from, DateOnly to) => from <= to ? Min(from).Max(to) : Min(to).Max(from);

    /// <summary>Sets the first day that can be chosen.</summary>
    public TSelf Min(DateOnly first)
    {
        _min = first;
        return (TSelf)this;
    }

    /// <summary>Sets the last day that can be chosen.</summary>
    public TSelf Max(DateOnly last)
    {
        _max = last;
        return (TSelf)this;
    }

    /// <summary>Return a reason for the days that cannot be chosen, and null for the others: <c>.Disable(day => day == holiday ? "we are closed" : null)</c>.</summary>
    public TSelf Disable(Func<DateOnly, StyledLine?> reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        _closed.Add(day => reason(day)?.PlainText);
        return (TSelf)this;
    }

    /// <summary>These days of the week cannot be chosen: <c>.Disable(DayOfWeek.Saturday, DayOfWeek.Sunday)</c>.</summary>
    public TSelf Disable(params DayOfWeek[] days)
    {
        ArgumentNullException.ThrowIfNull(days);
        return Disable(day => days.Contains(day.DayOfWeek) ? Said($"not possible on a {DateWords.Text(day.ToDateTime(default), "dddd")}") : null);
    }

    /// <summary>Marks a day. The text is shown when the user is on this day.</summary>
    public TSelf Mark(DateOnly day, Tone tone = Tone.Success, StyledLine? text = null) => Mark(day, day, tone, text);

    /// <summary>Marks several days that belong together.</summary>
    public TSelf Mark(IEnumerable<DateOnly> days, Tone tone = Tone.Success, StyledLine? text = null)
    {
        ArgumentNullException.ThrowIfNull(days);
        foreach (DateOnly day in days) Mark(day, tone, text);
        return (TSelf)this;
    }

    /// <summary>Marks all days from one to another, for example a holiday.</summary>
    public TSelf Mark(DateOnly from, DateOnly to, Tone tone = Tone.Success, StyledLine? text = null)
    {
        _marks.Add(from <= to ? new Marked(from, to, tone, text.Plain()) : new Marked(to, from, tone, text.Plain()));
        return (TSelf)this;
    }

    /// <summary>Sets the day where the cursor stands at the start. Without it this is today, or the first day that can be chosen.</summary>
    public TSelf Start(DateOnly day)
    {
        (_start, _day) = (day, null);
        return (TSelf)this;
    }

    /// <summary>Sets the day that counts as today. Without it the clock of <c>UI.Output</c> says it.</summary>
    public TSelf Today(DateOnly day)
    {
        (_today, _day) = (day, null);
        return (TSelf)this;
    }

    /// <summary>Sets the first day of a week. The default is Monday.</summary>
    public TSelf StartsOn(DayOfWeek day)
    {
        _firstDay = day;
        return (TSelf)this;
    }

    /// <summary>Shows the number of every week.</summary>
    public TSelf WeekNumbers(bool show = true)
    {
        _weeks = show;
        return (TSelf)this;
    }

    /// <summary>Takes the names of the days and months and the first day of the week from a language.</summary>
    public TSelf Culture(CultureInfo culture)
    {
        _culture = culture ?? throw new ArgumentNullException(nameof(culture));
        return StartsOn(culture.DateTimeFormat.FirstDayOfWeek);
    }

    /// <summary>Sets your own names: the twelve months, and the seven days from Monday to Sunday.</summary>
    public TSelf Names(IEnumerable<string> months, IEnumerable<string> days)
    {
        ArgumentNullException.ThrowIfNull(months);
        ArgumentNullException.ThrowIfNull(days);
        _names = ([.. months], [.. days]);
        _ = Page(new DateOnly(2000, 1, 1)); // says at once when a name is missing
        return (TSelf)this;
    }

    /// <summary>Writes the chosen day in this format, for example <c>"yyyy-MM-dd"</c>. Without it a day is "Mon, 28 Dec 2026".</summary>
    public TSelf Format(string format)
    {
        _format = format;
        return (TSelf)this;
    }

    /// <summary>Applies a preset from <see cref="DatePickerStyles"/>.</summary>
    public TSelf Style(DatePickerStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return (TSelf)this;
    }

    // ------------------------------------------------------------------ state

    /// <summary>The day where the cursor stands.</summary>
    public DateOnly Day
    {
        get => _day ??= FirstDay();
        private protected set
        {
            _day = value;
            _typed.Set(string.Empty);
        }
    }

    private protected DatePickerStyle DayLook => _look ?? DatePickerStyles.Simple;

    private protected override PromptStyle OwnLook => DayLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => DayLook.Ascii || base.IsAscii;

    private protected override string Aside => string.Empty;

    private protected DateOnly Now => DayOf(UI.Output.Clock.GetLocalNow().DateTime);

    private protected DateOnly DayOf(DateTime now) => _today ?? DateOnly.FromDateTime(now);

    /// <summary>The first day that is not over yet.</summary>
    private protected virtual DateOnly Soonest => Now;

    /// <summary>The days that belong to the answer as far as it is known, for the line between two days.</summary>
    private protected virtual (DateOnly From, DateOnly To)? Between => null;

    /// <summary>What Enter does now.</summary>
    private protected virtual string EnterText => Said("choose");

    /// <summary>Backspace without a typed text.</summary>
    private protected virtual bool Back() => false;

    private DateOnly FirstDay()
    {
        DateOnly day = Clamped(_start ?? Soonest);
        if (_start is not null || Why(day) is null) return day;
        for (int i = 1; i <= 366; i++)
        {
            if (Why(DateText.Moved(day, i)) is null) return DateText.Moved(day, i);
        }

        return day;
    }

    private DateOnly Clamped(DateOnly day) => day < _min ? _min.Value : day > _max ? _max.Value : day;

    private bool IsOutside(DateOnly day) => day < _min || day > _max;

    /// <summary>Why a day cannot be chosen, or null.</summary>
    private protected string? Why(DateOnly day)
    {
        if (IsOutside(day))
        {
            return (_min, _max) switch
            {
                ({ } min, { } max) => Said($"Please choose a day from {TextOf(min)} to {TextOf(max)}"),
                ({ } min, _) => Said($"The first possible day is {TextOf(min)}"),
                (_, { } max) => Said($"The last possible day is {TextOf(max)}"),
                _ => null,
            };
        }

        foreach (Func<DateOnly, string?> reason in _closed)
        {
            if (reason(day) is { Length: > 0 } text) return text;
        }

        return null;
    }

    /// <summary>The problem with a typed text, or null when nothing is typed or it is a day.</summary>
    private protected string? TypedProblem => _typed.Text.Length > 0 && !DateText.TryDay(_typed.Text, _before, Now, out _) ? NoDay(_typed.Text) : null;

    /// <summary>What to say about a text that is not a day.</summary>
    private protected string NoDay(string text) => DateText.TwoDays(text, Day) ?? DateText.Wanted;

    private protected override bool IsTyping => _typed.Text.Length > 0;

    private protected string TextOf(DateOnly day, int width = int.MaxValue) =>
        _format is { } format ? _culture is null ? DateWords.Text(day.ToDateTime(default), format) : day.ToString(format, _culture) : Page(day).DayText(day, width);

    private protected override void Clear()
    {
        (_day, _high) = (null, 5);
        _typed.Set(string.Empty);
    }

    // ------------------------------------------------------------------ keys

    private protected override PasteUse Paste => PasteUse.Line;

    private protected override (string Key, string What)[] ChangesWith => [("↑↓", "week")];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        bool far = (key.Modifiers & (ConsoleModifiers.Shift | ConsoleModifiers.Control)) != 0;
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: return far ? Turn(-1) : Move(-1);
            case ConsoleKey.RightArrow: return far ? Turn(1) : Move(1);
            case ConsoleKey.UpArrow: return far ? Turn(-12) : Move(-7);
            case ConsoleKey.DownArrow: return far ? Turn(12) : Move(7);
            case ConsoleKey.PageUp: return Turn(far ? -12 : -1);
            case ConsoleKey.PageDown: return Turn(far ? 12 : 1);
            case ConsoleKey.Home: return Move(1 - Day.Day);
            case ConsoleKey.End: return Move(DateTime.DaysInMonth(Day.Year, Day.Month) - Day.Day);
            case ConsoleKey.Backspace or ConsoleKey.Delete when !IsTyping: return Back();
            case ConsoleKey.Backspace:
                _typed.Press(key);
                Typed();
                return true;
        }

        char c = key.KeyChar;
        if (c <= ' ' || (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        // Letters are shortcuts, but "+2w" is a typed text.
        if (!IsTyping)
        {
            switch (c)
            {
                case 't' or 'T': Day = Clamped(Now); return true;
                case 'm' or '>': return Turn(1);
                case 'M' or '<': return Turn(-1);
                case 'y': return Turn(12);
                case 'Y': return Turn(-12);
            }
        }

        bool step = IsTyping && _typed.Text[0] is '+' or '-';
        if (!char.IsAsciiDigit(c) && c is not ('-' or '.' or '/') && !(c == '+' && !IsTyping) && !(step && c is 'd' or 'w' or 'm' or 'y')) return false;
        if (_typed.Text.Length >= 12) return true;
        if (!IsTyping) _before = Day;
        _typed.Press(key);
        Typed();
        return true;
    }

    /// <summary>A click on a day goes there, and one on "‹" or "›" turns the page.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (_typed.Click(click) || base.Clicked(click)) return true;
        if (click.Item < 0 || click.IsBehind || DateOnly.FromDayNumber(click.Item) is var day && IsOutside(day)) return false;
        Pick(day, click.IsDouble);
        return true;
    }

    /// <summary>Takes a day that was clicked. Two quick clicks are the answer.</summary>
    private protected virtual void Pick(DateOnly day, bool isDouble)
    {
        Day = day;
        if (isDouble) TakeEnter();
    }

    /// <summary>This question while somebody can click on its picture, else null.</summary>
    private protected IKeyTaker? Clickable => UiScreen.TakesClicks(this) ? this : null;

    /// <summary>The signs at both sides of a name work like two keys.</summary>
    private Row Signs(Row row, ConsoleKey back, ConsoleKey on) => Clickable is { } part ? ClickMap.Sign(ClickMap.Sign(row, part, "‹<", back), part, "›>", on) : row;

    /// <summary>The calendar follows what is typed. As long as it is not a day, the day from before stays.</summary>
    private void Typed() => _day = DateText.TryDay(_typed.Text, _before, Now, out DateOnly day) ? day : _before;

    private bool Move(int days)
    {
        Day = Clamped(DateText.Moved(Day, days));
        return true;
    }

    private bool Turn(int months)
    {
        Day = Clamped(DateText.Turned(Day, months));
        return true;
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>The chosen day in one row, or the text that is typed.</summary>
    private protected Row DayRow(UiTheme theme, bool active, int room)
    {
        _typed.Owner = this;
        if (IsTyping)
        {
            string seen = "  " + (TypedProblem is null ? TextOf(Day) : Said("like 2026-12-28"));
            return _typed.Show(room, active, theme.TextStyle, theme.MutedStyle, Caret.Style(theme), seen);
        }

        bool line = DayLook.Shape == DatePickerShape.Line && room >= 12 && !UI.Plain;
        Row row = RowKit.Of(TextOf(Day, line ? room - 4 : room), (active ? DayLook.Tone.Style(theme) : theme.TextStyle).Bold(active));
        if (line) row = Signs(RowKit.Of("‹ ", theme.MutedStyle).Put(row).Put(" ›", theme.MutedStyle), ConsoleKey.LeftArrow, ConsoleKey.RightArrow);
        return Note(row, theme, room);
    }

    /// <summary>Behind the day stands what is known about it: the text of its mark, or why it cannot be chosen.</summary>
    private Row Note(Row row, UiTheme theme, int room)
    {
        int left = room - row.Columns() - 2;
        if (left < 6) return row;
        if (Why(Day) is { } why) return IsRefused ? row : row.Put("  ", default).Put(RowKit.Shorten(IsOutside(Day) ? Said("not possible") : why, left), theme.WarningStyle);
        foreach (Marked mark in Enumerable.Reverse(_marks))
        {
            if (mark.Text.Length > 0 && mark.From <= Day && Day <= mark.To) return row.Put("  ", default).Put(RowKit.Shorten(mark.Text, left), mark.Tone.Style(theme).Bold(false));
        }

        return row;
    }

    /// <summary>The calendar of a month with everything that the program said about its days.</summary>
    private Calendar Page(DateOnly month)
    {
        Calendar page = new Calendar(month.Year, month.Month).WeekNumbers(_weeks);
        if (_culture is not null) page.Culture(_culture);
        if (_names is { } names) page.Names(names.Months, names.Days);
        return page.StartsOn(_firstDay);
    }

    private Calendar Page(DateOnly month, int months, CalendarStyle look, bool active)
    {
        Calendar page = Page(month).Months(months).Style(look).Today(Day);
        // The question gets higher for a month with more weeks, but never lower again. So it hardly moves.
        for (int i = 0; i < months; i++) _high = Math.Max(_high, page.WeeksFor(DateText.Turned(month, i)));
        page.Pick(new Calendar.Picking(day => Why(day) is not null, Now, DayLook.Tone, active, _high, Clickable));
        foreach (Marked mark in _marks) page.Range(mark.From, mark.To, mark.Tone, mark.Text);
        if (Between is { } span && span.From != span.To) page.Range(span.From, span.To, DayLook.Tone);
        return page;
    }

    /// <summary>The days below the question, in at most so many rows.</summary>
    private protected List<Row> Days(UiTheme theme, bool active, int room, int rows)
    {
        int indent = Indent(room, DayLook.Shape == DatePickerShape.Week ? 38 : DayLook.Calendar.Lines ? 38 : 31);
        // The days have an empty column at their left side, frames have none.
        if (indent > 0 && DayLook is { Shape: DatePickerShape.Month, Calendar: { Lines: false, Frame: null } }) indent--;
        List<Row> days = DaysIn(theme, active, room - indent, rows);
        // The name of the month stands in the first row, or below a line.
        for (int i = 0; i < Math.Min(2, days.Count); i++) days[i] = Signs(days[i], ConsoleKey.PageUp, ConsoleKey.PageDown);
        return Moved(days, indent);
    }

    private List<Row> DaysIn(UiTheme theme, bool active, int room, int rows)
    {
        DatePickerStyle look = DayLook;
        // In such a narrow place the day itself says everything.
        if (look.Shape == DatePickerShape.Line || room < 21) return [];
        if (look.Shape == DatePickerShape.Week) return Week(theme, active, room, rows);

        int months = Page(Day, 1, look.Calendar, active).MonthsIn(room, Math.Max(1, look.Months));
        List<Row> picture = Page(FirstShown(months), months, look.Calendar, active).RowsFor(room);
        if (picture.Count <= rows) return picture;

        // Without lines and frames a month needs eight rows.
        CalendarStyle small = look.Calendar with { Frame = null, Lines = false, Band = false, HeaderLine = false, Planner = false, Weeks = false };
        if (months > 1) months = Page(Day, 1, small, active).MonthsIn(room, months);
        Calendar page = Page(FirstShown(months), months, small, active);
        picture = page.RowsFor(room);
        if (picture.Count <= rows) return picture;
        if (rows < 2) return Week(theme, active, room, rows);

        // Still too high: the names of the days stay, and the weeks around the cursor. The month stands above in the answer.
        int head = rows >= 5 ? 0 : 1, weeks = Math.Max(1, rows - 2 + head), week = page.WeekOf(Day);
        int first = Math.Clamp(week - weeks / 2, 0, Math.Max(0, picture.Count - 2 - weeks));
        return [.. picture.Skip(head).Take(2 - head), .. picture.Skip(2 + first).Take(weeks)];
    }

    /// <summary>With several months the pages stay still as long as the day is on one of them.</summary>
    private DateOnly FirstShown(int months)
    {
        var month = new DateOnly(Day.Year, Day.Month, 1);
        int away = (month.Year - _shown.Year) * 12 + month.Month - _shown.Month;
        if (away < 0 || _shown == default) _shown = month;
        else if (away >= months) _shown = DateText.Turned(month, 1 - months);
        return _shown;
    }

    /// <summary>Seven days beside each other.</summary>
    private List<Row> Week(UiTheme theme, bool active, int room, int rows)
    {
        Calendar page = Page(Day);
        int cell = room >= 39 ? 5 : room >= 32 ? 4 : 3;
        bool arrows = room >= cell * 7 + 4;
        Row names = arrows ? RowKit.Of("  ", default) : [], numbers = arrows ? RowKit.Of("‹ ", theme.MutedStyle) : [];
        UiStyle chosen = !active ? theme.MutedStyle : DayLook.Tone.Style(theme).Bold(false);
        foreach (DateOnly day in page.WeekWith(Day))
        {
            (int name, int number) = (names.Count, numbers.Count);
            bool here = day == Day, closed = Why(day) is not null, weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            string text = day.Day.ToString(CultureInfo.InvariantCulture).PadLeft(2);
            Marked? mark = null;
            foreach (Marked one in _marks) mark = one.From <= day && day <= one.To ? one : mark;
            bool inside = Between is { } span && span.From <= day && day <= span.To;
            names.Put(RowKit.Of(cell > 3 ? " " : string.Empty, default).Put(page.ShortDay(day), here ? chosen : weekend ? theme.MutedStyle : theme.InfoStyle).Pad(cell));
            UiStyle style = closed ? theme.BorderStyle.Strike() : mark is { } own ? own.Tone.Style(theme).Bold() : inside ? chosen : weekend ? theme.MutedStyle : theme.TextStyle;
            if (day == Now && !here) style = style.Underline();
            if (here)
            {
                numbers.Put(cell > 3 ? "▐" : string.Empty, chosen).Put(text, RowKit.Filled(chosen.Foreground).Bold()).Put("▌", chosen).Put(RowKit.Space(cell - 4), default);
            }
            else
            {
                string sign = closed && PlainText.IsActive ? "×" : mark is not null ? "•" : " ";
                numbers.Put(cell > 3 ? " " : string.Empty, default).Put(text, style).Put(sign, style.Strike(false).Underline(false)).Put(RowKit.Space(cell - 4), default);
            }

            if (Clickable is not { } part) continue;
            ClickMap.MarkFrom(names, name, part, day.DayNumber);
            ClickMap.MarkFrom(numbers, number, part, day.DayNumber);
        }

        if (arrows) numbers = Signs(numbers.Put(" ›", theme.MutedStyle), ConsoleKey.UpArrow, ConsoleKey.DownArrow);
        return rows < 2 ? [numbers] : [names, numbers];
    }

    private protected Row DayKeys(UiTheme theme, int room) => PromptLook.Keys(room, string.Empty, theme,
        ("←→", "day"), ("↑↓", "week"), ("Enter", EnterText), ("PgUp/PgDn", "month"), ("t", "today"), ("type", "a date or +3"));

    private protected override PromptParts Inside(UiTheme theme, bool active) => With(theme,
        field: room => DayRow(theme, active, room), fieldRoom: 16, openRows: 8,
        body: DayLook.Shape == DatePickerShape.Line ? null : (room, rows) => Days(theme, active, room, rows),
        keys: room => DayKeys(theme, room));
}
