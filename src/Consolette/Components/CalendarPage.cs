using System.Globalization;

namespace Consolette;

// How a calendar is drawn: the days of one month as rows, the months beside each other, the list of the marks.
public sealed partial class Calendar
{
    /// <summary>The marks of all days that are shown. The numbers are positions in the list of entries, or -1.</summary>
    private sealed class Marks
    {
        private readonly DateOnly _first;
        private readonly int[] _single, _range;
        private readonly List<Entry> _entries;

        public Marks(List<Entry> entries, DateOnly first, DateOnly last)
        {
            (_entries, _first) = (entries, first);
            int days = last.DayNumber - first.DayNumber + 1;
            _single = new int[days];
            _range = new int[days];
            Array.Fill(_single, -1);
            Array.Fill(_range, -1);
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                int from = Math.Max(0, entry.From.DayNumber - first.DayNumber), to = Math.Min(days - 1, entry.To.DayNumber - first.DayNumber);
                for (int day = from; day <= to; day++) (entry.IsRange ? _range : _single)[day] = i;
            }
        }

        public Entry? Single(DateOnly day) => At(_single, day.DayNumber - _first.DayNumber);

        /// <summary>The range of a day, and if it goes on in the day before and in the day after.</summary>
        public Entry? Range(DateOnly day, out bool before, out bool after)
        {
            int i = day.DayNumber - _first.DayNumber;
            before = after = false;
            if (At(_range, i) is not { } entry) return null;
            before = entry.From < day && (i == 0 || _range[i - 1] == _range[i]);
            after = entry.To > day && (i == _range.Length - 1 || _range[i + 1] == _range[i]);
            return entry;
        }

        private Entry? At(int[] list, int i) => i < 0 || i >= list.Length || list[i] < 0 ? null : _entries[list[i]];
    }

    /// <summary>The sizes of a month in one look.</summary>
    private readonly record struct Sizes(CalendarStyle Look, bool Weeks, int Cell, int WeekColumn, int Width)
    {
        public static Sizes Of(CalendarStyle look, bool weeks, int width)
        {
            weeks |= look.Weeks;
            int cell = look.Planner ? Math.Clamp((width - 8 - (weeks ? 5 : 0)) / 7, 1, 22) : look.Tight ? 3 : 4;
            int week = !weeks ? 0 : look.Lines ? 5 : look.HeaderLine ? 5 : 3;
            int whole = look.Lines ? 7 * cell + 8 + week : 7 * cell + week + (look.Frame is null ? 0 : 2);
            return new Sizes(look, weeks, cell, week, whole);
        }

        public bool Fits(int width) => Width <= width && (!Look.Planner || Cell >= 8);
    }

    private int BetweenMonths => _picking is null ? 3 : 2;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        DateOnly last = _first.AddMonths(_months - 1);
        last = new DateOnly(last.Year, last.Month, DateTime.DaysInMonth(last.Year, last.Month));
        var marks = new Marks(_entries, _first, last);
        var rows = new List<Row>();
        Sizes? sizes = Choose(width);
        if (sizes is { } fits)
        {
            int beside = Beside((width + BetweenMonths) / (fits.Width + BetweenMonths));
            for (int i = 0; i < _months; i += beside)
            {
                if (i > 0) rows.Add([]);
                rows.AddRange(MonthsBeside(i, Math.Min(beside, _months - i), fits, marks, theme));
            }
        }
        else
        {
            for (int i = 0; i < _months; i++)
            {
                if (i > 0) rows.Add([]);
                rows.AddRange(Tiny(_first.AddMonths(i), width, marks, theme));
            }
        }

        if (_hideLegend || sizes is { Look.Planner: true }) return rows;
        List<Row> legend = Legend(last, width, theme);
        // Below a frame the list needs no empty row.
        if (legend.Count > 0 && sizes is not { Look: { Lines: true } or { Frame: not null } }) rows.Add([]);
        rows.AddRange(legend);
        return rows;
    }

    /// <summary>The chosen look, or the next simpler one that fits. Null when not even seven days fit beside each other.</summary>
    private Sizes? Choose(int width)
    {
        CalendarStyle bare = _style with { Planner = false, Lines = false, Frame = null, Band = false, HeaderLine = false, Weeks = false, Tight = true };
        foreach (var (look, weeks) in new[]
        {
            (_style, _weeks), (_style with { Planner = false }, _weeks), (_style with { Planner = false, Lines = false, Frame = _style.Frame ?? (_style.Lines ? PaneStyles.Rounded : null) }, _weeks),
            (bare, _weeks || _style.Weeks), (bare, false),
        })
        {
            Sizes sizes = Sizes.Of(look, weeks, width);
            if (sizes.Fits(width)) return sizes;
        }

        return null;
    }

    /// <summary>The months in one row: twelve are better as 4, 4, 4 than as 5, 5, 2.</summary>
    private int Beside(int most)
    {
        most = Math.Clamp(most, 1, _months);
        for (int count = most; count * 2 > most; count--)
        {
            if (_months % count == 0) return count;
        }

        return most;
    }

    private List<Row> MonthsBeside(int from, int count, Sizes sizes, Marks marks, UiTheme theme)
    {
        // Months in one row have the same number of weeks, so their frames end together.
        int weeks = Math.Max(WeeksIn(sizes.Look), Enumerable.Range(from, count).Max(i => WeeksOf(_first.AddMonths(i))));
        List<Row>[] months = [.. Enumerable.Range(from, count).Select(i => Month(_first.AddMonths(i), weeks, sizes, marks, theme))];
        if (count == 1) return months[0];
        var rows = new List<Row>(months[0].Count);
        for (int y = 0; y < months.Max(m => m.Count); y++)
        {
            var row = new Row();
            for (int i = 0; i < count; i++)
            {
                if (i > 0) row.Pad(i * (sizes.Width + BetweenMonths));
                if (y < months[i].Count) row.Put(months[i][y]);
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>The empty days before the first of the month.</summary>
    private int Before(DateOnly month) => ((int)month.DayOfWeek - (int)FirstDay + 7) % 7;

    private int WeeksOf(DateOnly month) => (Before(month) + DateTime.DaysInMonth(month.Year, month.Month) + 6) / 7;

    private DayOfWeek DayAt(int column) => (DayOfWeek)(((int)FirstDay + column) % 7);

    private static bool IsWeekend(DayOfWeek day) => day is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>The day in a cell, or null when the cell is empty.</summary>
    private DateOnly? DayAt(DateOnly month, int week, int column)
    {
        int day = week * 7 + column - Before(month) + 1;
        return day >= 1 && day <= DateTime.DaysInMonth(month.Year, month.Month) ? new DateOnly(month.Year, month.Month, day) : null;
    }

    /// <summary>A week has the number of the year that its Thursday is in.</summary>
    private string WeekNumber(DateOnly month, int week)
    {
        for (int column = 0; column < 7; column++)
        {
            if (DayAt(month, week, column) is not { } day) continue;
            int thursday = Enumerable.Range(0, 7).First(c => DayAt(c) == DayOfWeek.Thursday);
            int number = Math.Clamp(day.DayNumber + thursday - column, 0, DateOnly.MaxValue.DayNumber);
            return ISOWeek.GetWeekOfYear(DateOnly.FromDayNumber(number).ToDateTime(TimeOnly.MinValue)).ToString(CultureInfo.InvariantCulture);
        }

        return string.Empty;
    }

    private List<Row> Month(DateOnly month, int weeks, Sizes sizes, Marks marks, UiTheme theme)
    {
        CalendarStyle look = sizes.Look;
        string title = Turned(MonthTitle(month, sizes.Width - 4), month);
        if (look.Lines) return Grid(month, weeks, sizes, marks, title, theme);

        int inner = sizes.Width - (look.Frame is null ? 0 : 2);
        var rows = new List<Row>(weeks + 4);
        if (look.Band) rows.Add(RowKit.Of(title, RowKit.Filled(theme.Accent).Bold()).Aligned(inner, TextAlignment.Center).OnStyle(RowKit.Filled(theme.Accent).Bold()));
        else if (look.Frame is null) rows.Add(MonthName(title, look, inner, theme));

        Row names = new Row().Put(RowKit.Space(Math.Min(3, sizes.WeekColumn)), default);
        if (look.HeaderLine && sizes.Weeks) names.Put(" │", theme.BorderStyle);
        string[] days = DayNames(2);
        for (int column = 0; column < 7; column++)
        {
            if (!look.Tight) names.Put(" ", default);
            names.Put(RowKit.Of(days[column], IsWeekend(DayAt(column)) ? theme.MutedStyle : theme.InfoStyle).Aligned(sizes.Cell - (look.Tight ? 0 : 1), TextAlignment.Left));
        }

        rows.Add(names);
        if (look.HeaderLine)
        {
            string under = RowKit.Repeat('─', inner);
            if (sizes.Weeks) under = "────┼" + under[5..];
            rows.Add(RowKit.Of(under, theme.BorderStyle));
        }

        for (int week = 0; week < weeks; week++)
        {
            var row = new Row();
            if (sizes.Weeks)
            {
                string number = WeekNumber(month, week).PadLeft(2);
                row.Put(look.Tight ? number + " " : " " + number, theme.MutedStyle);
                if (look.HeaderLine) row.Put(" │", theme.BorderStyle);
            }

            for (int column = 0; column < 7; column++) PutDay(row, DayAt(month, week, column), look, marks, theme);
            rows.Add(row);
        }

        return look.Frame is { } frame ? Framed(rows, frame, look, title, inner, theme) : rows;
    }

    private static Row MonthName(string title, CalendarStyle look, int width, UiTheme theme)
    {
        int left = look.TitleAlignment switch
        {
            TextAlignment.Center => (width - CharacterWidth.Width(title)) / 2,
            TextAlignment.Right => width - CharacterWidth.Width(title),
            _ => look.Tight ? 0 : 1,
        };
        return new Row().Put(RowKit.Space(left), default).Put(title, theme.HeadingStyle);
    }

    private static List<Row> Framed(List<Row> rows, PaneStyle frame, CalendarStyle look, string title, int inner, UiTheme theme)
    {
        UiStyle color = theme.BorderStyle;
        var framed = new List<Row>(rows.Count + 2);
        Row top = RowKit.Of(frame.TopLeft.ToString(), color);
        if (!look.Band)
        {
            int left = Math.Max(1, look.TitleAlignment switch { TextAlignment.Center => (inner - CharacterWidth.Width(title)) / 2 - 1, TextAlignment.Right => inner - CharacterWidth.Width(title) - 3, _ => 1 });
            top.Put(RowKit.Repeat(frame.Horizontal, left) + " ", color).Put(title, theme.HeadingStyle).Put(" ", color);
        }

        framed.Add(top.Put(RowKit.Repeat(frame.Horizontal, inner + 1 - top.Columns()) + frame.TopRight, color));
        for (int i = 0; i < rows.Count; i++)
        {
            string side = frame.Vertical.ToString();
            bool line = rows[i].Count == 1 && rows[i][0].Text.StartsWith("──", StringComparison.Ordinal);
            framed.Add(RowKit.Of(line ? "├" : side, color).Put(rows[i]).Pad(inner + 1).Put(line ? "┤" : side, color));
        }

        framed.Add(RowKit.Of(frame.BottomLeft + RowKit.Repeat(frame.Bottom ?? frame.Horizontal, inner) + frame.BottomRight, color));
        return framed;
    }

    /// <summary>One day with the characters on its sides: 4 columns, or 3 in a tight calendar.</summary>
    private void PutDay(Row row, DateOnly? cell, CalendarStyle look, Marks marks, UiTheme theme)
    {
        if (cell is not { } day)
        {
            row.Put(look.Tight ? "  " : "   ", default).Put(" ", default);
            return;
        }

        int from = row.Count;
        // Texts stand below the number in a planner, so there the numbers begin in the same column as the texts.
        string number = day.Day.ToString(CultureInfo.InvariantCulture).PadLeft(look.Planner ? 1 : 2);
        UiStyle style = StyleOf(day, theme);
        (char Glyph, UiStyle Style) left = (' ', default), right = (' ', default);
        // A planner draws a range as a bar below the numbers.
        if (!look.Planner && marks.Range(day, out bool before, out bool after) is { } range)
        {
            UiStyle bar = range.Tone.Style(theme).OnSelection(theme);
            style = bar;
            if (before) left = (look.Between, bar);
            if (before && day.Day < 10) number = look.Between + number[1..]; // the line goes through to the digit
            if (after) right = (look.Between, bar);
        }

        bool today = day == _today;
        if (marks.Single(day) is { } mark)
        {
            UiStyle color = mark.Tone.Style(theme).Bold();
            style = look.MarkFilled ? RowKit.Filled(color.Foreground).Bold() : color.On(style.Background);
            if (look.Mark[0] != ' ') left = (look.Mark[0], color.On(left.Style.Background));
            if (look.Mark[1] != ' ') right = (look.Mark[1], color.On(right.Style.Background));
        }

        if (today)
        {
            UiStyle color = _picking is not null ? ChosenStyle(day, theme) : marks.Single(day) is { } own ? own.Tone.Style(theme).Bold() : theme.AccentStyle;
            style = look.TodayFilled ? RowKit.Filled(color.Foreground).Bold() : color;
            left = (look.Today[0], color.Bold(false));
            right = (look.Today[1], color.Bold(false));
        }

        if (_picking is not null && right.Glyph == ' ' && PlainText.IsActive && _picking.IsClosed(day)) right = ('×', theme.BorderStyle);

        // In a tight calendar the left side takes the empty column behind the day before.
        if (!look.Tight) row.Put(left.Glyph.ToString(), left.Style);
        else if (left.Glyph != ' ' && row.Count > 0 && row[^1].Text == " ") row[^1] = new TextSegment(left.Glyph.ToString(), left.Style.WithTarget(row[^1].Style.Target));
        row.Put(number, style).Put(right.Glyph.ToString(), right.Style);
        if (look.Planner && number.Length == 1) row.Put(" ", default);
        Clickable(row, from, cell);
    }

    /// <summary>A month with lines between all days. In a planner the texts of the marks stand in the days.</summary>
    private List<Row> Grid(DateOnly month, int weeks, Sizes sizes, Marks marks, string title, UiTheme theme)
    {
        CalendarStyle look = sizes.Look;
        UiStyle line = theme.BorderStyle;
        string Line(char left, char cross, char right, char weekCross) =>
            left + (sizes.Weeks ? RowKit.Repeat('─', 4) + weekCross : string.Empty) + string.Join(cross, Enumerable.Repeat(RowKit.Repeat('─', sizes.Cell), 7)) + right;

        var rows = new List<Row>
        {
            RowKit.Of("╭" + RowKit.Repeat('─', sizes.Width - 2) + "╮", line),
            RowKit.Of("│", line).Put(RowKit.Of(title, theme.HeadingStyle).Aligned(sizes.Width - 2, look.TitleAlignment)).Put("│", line),
            RowKit.Of(Line('├', '┬', '┤', '┬'), line),
        };

        Row names = RowKit.Of("│", line);
        if (sizes.Weeks) names.Put("    ", default).Put("│", line);
        string[] days = DayNames(look.Planner ? sizes.Cell - 2 : 2);
        for (int column = 0; column < 7; column++)
        {
            UiStyle style = IsWeekend(DayAt(column)) ? theme.MutedStyle : theme.InfoStyle;
            names.Put(RowKit.Of(" " + days[column], style).Pad(sizes.Cell)).Put("│", line);
        }

        rows.Add(names);
        for (int week = 0; week < weeks; week++)
        {
            rows.Add(RowKit.Of(Line('├', '┼', '┤', '┼'), line));
            Row row = RowKit.Of("│", line);
            if (sizes.Weeks) row.Put(" " + WeekNumber(month, week).PadLeft(2) + " ", theme.MutedStyle).Put("│", line);
            for (int column = 0; column < 7; column++)
            {
                DateOnly? day = DayAt(month, week, column);
                bool goesOn = false;
                Entry? range = day is null ? null : marks.Range(day.Value, out _, out goesOn);
                int from = row.Count;
                PutDay(row, day, look, marks, theme);
                row.Put(RowKit.Space(sizes.Cell - 4), default);
                Clickable(row, from, day);
                bool joined = !look.Planner && goesOn && column < 6;
                row.Put(joined ? "┼" : "│", joined ? range!.Value.Tone.Style(theme).OnSelection(theme) : line);
            }

            rows.Add(row);
            if (look.Planner) rows.AddRange(Texts(month, week, sizes, theme));
        }

        rows.Add(RowKit.Of(Line('╰', '┴', '╯', '┴'), line));
        return rows;
    }

    /// <summary>The rows below the numbers of a week in a planner: a bar for every range, then the texts of the marks.</summary>
    private List<Row> Texts(DateOnly month, int week, Sizes sizes, UiTheme theme)
    {
        DateOnly?[] days = [.. Enumerable.Range(0, 7).Select(column => DayAt(month, week, column))];
        int first = Array.FindIndex(days, d => d is not null), last = Array.FindLastIndex(days, d => d is not null);
        var rows = new List<Row>();
        Row Start() => sizes.Weeks ? RowKit.Of("│", theme.BorderStyle).Put("    ", default).Put("│", theme.BorderStyle) : RowKit.Of("│", theme.BorderStyle);

        foreach (Entry range in _entries)
        {
            if (!range.IsRange || range.To < days[first] || range.From > days[last]) continue;
            int from = Array.FindIndex(days, d => d is { } day && range.Has(day)), to = Array.FindLastIndex(days, d => d is { } day && range.Has(day));
            Row row = Start();
            for (int column = 0; column < from; column++) row.Put(RowKit.Space(sizes.Cell), default).Put("│", theme.BorderStyle);
            int width = (to - from + 1) * (sizes.Cell + 1) - 1;
            string text = range.Text.Length == 0 ? " " : " " + RowKit.Shorten(range.Text, width - 2) + " ";
            text += RowKit.Repeat(_style.Between, width - 1 - CharacterWidth.Width(text)) + (range.To > days[to] ? _style.Between : ' ');
            row.Put(RowKit.Shorten(text, width), range.Tone.Style(theme).OnSelection(theme)).Put("│", theme.BorderStyle);
            for (int column = to + 1; column < 7; column++) row.Put(RowKit.Space(sizes.Cell), default).Put("│", theme.BorderStyle);
            rows.Add(row);
        }

        List<Row>[] texts = [.. days.Select(day => day is { } date ? TextsOf(date, sizes.Cell - 1, theme) : [])];
        int height = texts.Max(t => t.Count);
        if (rows.Count == 0) height = Math.Max(1, height); // a day has always a little place
        for (int y = 0; y < height; y++)
        {
            Row row = Start();
            for (int i = 0; i < texts.Length; i++)
            {
                int from = row.Count;
                Row text = RowKit.Of(" ", default);
                if (y < texts[i].Count) text.Put(texts[i][y]);
                row.Put(text.Pad(sizes.Cell));
                Clickable(row, from, days[i]);
                row.Put("│", theme.BorderStyle);
            }

            rows.Add(row);
        }

        return rows;
    }

    private List<Row> TextsOf(DateOnly day, int width, UiTheme theme)
    {
        var rows = new List<Row>();
        foreach (Entry entry in _entries)
        {
            if (entry.IsRange || entry.From != day || entry.Text.Length == 0) continue;
            List<Row> text = RowKit.Wrap(entry.Text, entry.Tone.Style(theme).Bold(false), width);
            if (text.Count > 2) text[1].Put(" …", entry.Tone.Style(theme));
            rows.AddRange(text.Take(2).Select(r => r.Cut(width)));
        }

        return rows;
    }

    /// <summary>The marks that have a text, below the calendar: sign, days, text.</summary>
    private List<Row> Legend(DateOnly last, int width, UiTheme theme)
    {
        // Days with the same text and color are one line: "5, 12, 19  Backup".
        var lines = new List<(Entry Entry, List<DateOnly> Days)>();
        foreach (Entry entry in _entries.OrderBy(e => e.From))
        {
            if (entry.Text.Length == 0 || entry.To < _first || entry.From > last) continue;
            int same = entry.IsRange ? -1 : lines.FindIndex(l => !l.Entry.IsRange && l.Entry.Text == entry.Text && l.Entry.Tone == entry.Tone);
            if (same < 0) lines.Add((entry, [entry.From]));
            else lines[same].Days.Add(entry.From);
        }

        if (lines.Count == 0) return [];
        bool names = _months > 1;
        string[] dates = [.. lines.Select(l => l.Entry.IsRange ? DatesOf(l.Entry, names) : DatesOf(l.Days, names))];
        int wide = Math.Min(Math.Max(8, width / 2 - 4), dates.Max(CharacterWidth.Width));
        var rows = new List<Row>();
        string point = _style.Ascii ? "*" : _style.MarkFilled ? "■" : "•";
        for (int i = 0; i < lines.Count; i++)
        {
            (Entry entry, string days) = (lines[i].Entry, dates[i]);
            Row start = RowKit.Of(entry.IsRange ? new string(_style.Between, 2) : " " + point, entry.Tone.Style(theme).Bold(false)).Put("  ", default);
            int room = width - wide - 6;
            if (room >= 12)
            {
                start.Put(RowKit.Of(RowKit.Shorten(days, wide), theme.MutedStyle).Pad(wide + 2));
                foreach (Row text in RowKit.Wrap(entry.Text, theme.TextStyle, room))
                {
                    rows.Add(start.Put(text));
                    start = RowKit.Of(RowKit.Space(wide + 6), default);
                }

                continue;
            }

            // Too narrow for two columns: the text goes below the days.
            int indent = width >= 16 ? 4 : 0;
            rows.AddRange(TextLayout.Wrap(width >= 8 ? start.Put(days, theme.MutedStyle) : RowKit.Of(days, theme.MutedStyle), width));
            rows.AddRange(RowKit.Wrap(entry.Text, theme.TextStyle, width - indent).Select(r => RowKit.Of(RowKit.Space(indent), default).Put(r)));
        }

        return rows;
    }

    /// <summary>In many languages the day has a dot before the name of the month: "12. jan".</summary>
    private bool HasDots => !HasOwnNames && _format is not null && ReferenceEquals(_format, Phrases.Now?.Dates) && Said("d MMM").StartsWith("d.", StringComparison.Ordinal);

    /// <summary>"5, 12, 19", or with the names of the months "5, 12 Jan, 2 Feb".</summary>
    private string DatesOf(List<DateOnly> days, bool months)
    {
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < days.Count; i++)
        {
            bool end = i == days.Count - 1 || days[i + 1].Month != days[i].Month || days[i + 1].Year != days[i].Year;
            text.Append(i > 0 ? ", " : string.Empty).Append(CultureInfo.InvariantCulture, $"{days[i].Day}");
            if (months && HasDots) text.Append('.');
            if (months && end) text.Append(' ').Append(MonthName(days[i], 3));
        }

        return text.ToString();
    }

    /// <summary>"20 – 24", or "28 Jan – 3 Feb".</summary>
    private string DatesOf(Entry range, bool months)
    {
        bool same = range.From.Year == range.To.Year && range.From.Month == range.To.Month;
        return DatesOf([range.From], !same) + " – " + DatesOf([range.To], !same || months);
    }

    /// <summary>Less than 21 columns: the days run on like a text, without the names of the days.</summary>
    private List<Row> Tiny(DateOnly month, int width, Marks marks, UiTheme theme)
    {
        var rows = new List<Row> { RowKit.Of(MonthTitle(month, width), theme.HeadingStyle) };
        CalendarStyle look = _style with { Tight = true, Planner = false };
        int beside = Math.Clamp(width / 3, 1, 7), days = DateTime.DaysInMonth(month.Year, month.Month);
        for (int day = 1; day <= days; day++)
        {
            if ((day - 1) % beside == 0) rows.Add([]);
            PutDay(rows[^1], new DateOnly(month.Year, month.Month, day), look, marks, theme);
        }

        if (width < 3)
        {
            // Not even one day with its sign fits. The sign goes, the number stays, in one column its last digit.
            for (int i = 1; i < rows.Count; i++) rows[i] = rows[i].Take(2 - width, 2);
        }

        return rows;
    }
}
