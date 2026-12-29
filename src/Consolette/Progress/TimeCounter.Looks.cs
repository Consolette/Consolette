using System.Globalization;

namespace Consolette;

// How a time is drawn. While it runs every look keeps its width as long as it can, so that nothing beside it jumps.
public sealed partial class TimeCounter
{
    private const int RingRows = 7, RingColumns = RingRows * 2, BarColumns = 30, CardColumns = 16;

    /// <summary>The columns of "59:59 min" and "1:02:03 h", the widest texts up to ten hours, and of "9.9 s" and "59:59".</summary>
    private const int LongTime = 9, ShortTime = 5;

    private TimeCounterStyle _style = TimeCounterStyles.Text;
    private bool _tenths;
    private Tone _tone = Consolette.Tone.Default;

    /// <summary>What there is to draw at one moment, because the time goes on while somebody draws.</summary>
    /// <param name="Label">The text beside the time.</param>
    /// <param name="Passed">The time until now.</param>
    /// <param name="Total">The time of a countdown.</param>
    /// <param name="State">How it is.</param>
    /// <param name="Moves">The next picture shows another time. False for a text that is printed once.</param>
    private readonly record struct Moment(StyledLine Label, TimeSpan Passed, TimeSpan? Total, WorkState State, bool Moves)
    {
        public TimeSpan Left => (Total ?? Passed) - Passed;

        public bool IsOver => Total == Passed;

        /// <summary>From 1 to 0 in a countdown, else from 0 to 1 in every minute.</summary>
        public double Part => Total is { } total ? (total > TimeSpan.Zero ? Left / total : 0) : Math.Floor(Passed.TotalSeconds) % 60 / 60;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        (Moment now, List<Round> laps) = Look();
        TimeCounterStyle look = theme.Glyphs == ThemeGlyphs.Ascii && _style.Shape is (TimeCounterShape.Bar or TimeCounterShape.Ring) ? TimeCounterStyles.Ascii : _style;
        List<Row> rows = look.Shape switch
        {
            TimeCounterShape.Bar => BarRows(now, width, look, theme),
            TimeCounterShape.Digits => DigitRows(now, width, look, theme),
            TimeCounterShape.Ring => RingRow(now, width, theme),
            TimeCounterShape.Boxes => BoxRows(now, width, look, theme),
            TimeCounterShape.Card => CardRows(now, width, look, theme),
            TimeCounterShape.Pill => PillRows(now, width, theme),
            _ => null,
        } ?? TextRows(now, width, theme); // the other looks need some room
        rows.AddRange(LapRows(laps, width, theme));
        return rows;
    }

    /// <summary>The state of this moment. In a whole window it also says when the next picture is needed.</summary>
    private (Moment Now, List<Round> Laps) Look(bool isQuiet = false)
    {
        UiScreen? screen = UiScreen.Drawing;
        lock (_lock)
        {
            _screen = screen ?? _screen;
            TimeSpan passed = Passed;
            var now = new Moment(_label, passed, _total, _total == passed ? WorkState.Done : _state, screen is not null || LiveStage.Moment is not null);
            if (now.State == WorkState.Running) screen?.ChangesIn(Rest(now, isQuiet));
            return (now, [.. _laps]);
        }
    }

    /// <summary>The time until it looks different. Only a sign that moves and tenths need more than one picture in a second.</summary>
    private TimeSpan Rest(in Moment now, bool isQuiet)
    {
        TimeSpan step = _tenths || (!isQuiet && !UI.Plain && _style.Shape == TimeCounterShape.Text) ? TimeSpan.FromMilliseconds(100) : TimeSpan.FromSeconds(1);
        long rest = now.Total is null ? step.Ticks - now.Passed.Ticks % step.Ticks : now.Left.Ticks % step.Ticks;
        return TimeSpan.FromTicks(rest == 0 ? step.Ticks : rest);
    }

    // ------------------------------------------------------------------ the time as a text

    /// <summary>What passes is rounded down and what is left is rounded up, so the last thing to see is "0:01".</summary>
    private static TimeSpan Whole(in Moment now, TimeSpan step) => now.Total is null
        ? TimeSpan.FromTicks(now.Passed.Ticks / step.Ticks * step.Ticks)
        : TimeSpan.FromTicks((now.Left.Ticks + step.Ticks - 1) / step.Ticks * step.Ticks);

    private TimeSpan Whole(in Moment now) => Whole(now, _tenths ? TimeSpan.FromMilliseconds(100) : TimeSpan.FromSeconds(1));

    /// <summary>"0:05", "12:40", "1:02:03" and also "124:05:09", with a tenth of a second when somebody wants it.</summary>
    private string Clock(TimeSpan time) => (time.TotalHours < 100 ? WorkText.Clock(time)
        : string.Create(CultureInfo.InvariantCulture, $"{(long)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}")) + Tenth(time);

    private string Tenth(TimeSpan time) => _tenths ? UI.Culture.NumberFormat.NumberDecimalSeparator + (time.Milliseconds / 100).ToString(CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>The same, but days as words: "4 days 3 h".</summary>
    private string Short(TimeSpan time) => time.TotalHours < 100 ? Clock(time) : WorkText.Took(time);

    /// <summary>The time for a small place. It keeps its columns, up to an hour or as long as the whole countdown.</summary>
    private string Small(in Moment now)
    {
        string text = Short(Whole(now));
        return now.Moves ? text.PadLeft(now.Total is { } total ? Short(total).Length : ShortTime + (_tenths ? 2 : 0)) : text;
    }

    /// <summary>The time in words: "3.2 s", "1:05 min", "4:59 left".</summary>
    private string Words(in Moment now)
    {
        if (now.IsOver) return Said("time is up");
        bool keeps = now.Moves && now.State != WorkState.Done;
        if (now.Total is not null)
        {
            string left = Small(now);
            return Said($"{left} left");
        }

        int more = _tenths ? 2 : 0;
        string text = Spoken(now);
        // The unit stays at its place: "9.9 s", then " 10 s", and with tenths " 9.9 s", then "10.0 s".
        return !keeps ? text : (now.Passed.TotalSeconds < 60 ? text.PadLeft(ShortTime + more / 2) : text.PadLeft(LongTime + more)).PadRight(LongTime + more);
    }

    /// <summary>The words, or in a narrow place only the time. A part of a number would be another number.</summary>
    private string Words(in Moment now, int width)
    {
        string text = Words(now).Trim();
        return text.Length <= width || now.IsOver ? text : Short(Whole(now));
    }

    private string Spoken(in Moment now)
    {
        double seconds = now.Passed.TotalSeconds;
        // At the end the time is written as everywhere, with milliseconds for very short work.
        if (seconds >= 360_000 || (seconds >= 10 && !_tenths) || (seconds < 10 && now.State == WorkState.Done)) return WorkText.Took(now.Passed);
        if (seconds < 60) return (Math.Floor(seconds * 10) / 10).ToString("0.0", UI.Culture) + " s";
        return Clock(now.Passed) + (seconds < 3600 ? " min" : " h");
    }

    /// <summary>Only the time, for the value of a <see cref="StatCard"/>.</summary>
    internal Row Value(UiTheme theme)
    {
        Moment now = Look(isQuiet: true).Now;
        string text = now.IsOver ? Said("time is up") : now.State == WorkState.Done ? Spoken(now) : Clock(Whole(now));
        return RowKit.Of(text, ToneOf(now) == Consolette.Tone.Warning ? Strong(now, theme) : theme.TextStyle.Bold());
    }

    // ------------------------------------------------------------------ colors, the name and the laps

    private Tone ToneOf(in Moment now) => now.State switch
    {
        WorkState.Done => Consolette.Tone.Success,
        WorkState.Paused => Consolette.Tone.Warning,
        _ when _tone != Consolette.Tone.Default => _tone,
        // The last fifth of a countdown, but not more than a minute.
        _ when now.Total is { } total && now.Left.TotalSeconds <= Math.Min(60, total.TotalSeconds / 5) => Consolette.Tone.Warning,
        _ => Consolette.Tone.Accent,
    };

    private UiStyle Strong(in Moment now, UiTheme theme) => UiStyle.Plain.Color(ToneOf(now).Color(theme)).Bold();

    /// <summary>The text in one row. When it stands still a sign says so.</summary>
    private Row Name(in Moment now, UiTheme theme, UiStyle style)
    {
        Row name = now.Label.InOneRow().Row(theme, style);
        return now.State == WorkState.Running || name.Count == 0 ? name : RowKit.Of(now.State.Sign() + " ", Strong(now, theme)).Put(name);
    }

    private static List<Row> LapRows(List<Round> laps, int width, UiTheme theme)
    {
        if (laps.Count == 0) return [];
        List<string> times = laps.ConvertAll(lap => WorkText.Took(lap.Time));
        List<Row> names = laps.ConvertAll(lap => lap.Name.Row(theme, theme.TextStyle));
        int indent = width < 16 ? 0 : 2, time = times.Max(text => text.Length);
        int name = Math.Min(RowKit.Widest(names), Math.Max(1, width - indent - time - 2));
        var rows = new List<Row>(laps.Count);
        for (int i = 0; i < laps.Count; i++)
            rows.Add(RowKit.Of(RowKit.Space(indent), default).Put(names[i].Cut(name).Pad(name)).Put("  " + times[i].PadLeft(time), theme.MutedStyle));
        return rows;
    }

    /// <summary>The laps alone, below the last line of <see cref="UI.Time(StyledLine, Action)"/>. Null when there are none.</summary>
    internal UiComponent? LapList()
    {
        lock (_lock) return _laps.Count == 0 ? null : new LapPart([.. _laps]);
    }

    private sealed class LapPart(List<Round> laps) : UiBlock<LapPart>
    {
        private protected override List<Row> Layout(int width, UiTheme theme) => LapRows(laps, width, theme);
    }

    // ------------------------------------------------------------------ the looks

    private List<Row> TextRows(in Moment now, int width, UiTheme theme)
    {
        string text = Words(now);
        UiStyle strong = Strong(now, theme);
        if (now.Label.IsEmpty) return [RowKit.Of(text.Length > width ? Words(now, width) : text, strong)];

        Row sign = now is { State: WorkState.Running, Moves: true } && _style.Spinner is { } spinner
            ? spinner.Row(now.Passed, theme, UiStyle.Plain.Color(ToneOf(now).Color(theme))) : RowKit.Of(now.State.Sign(), strong);
        int indent = sign.Columns() + 1;
        if (width < indent + 4) return [RowKit.Of(Words(now, width), strong)];

        // The time stands behind the last word when it always has room there, or else in a row of its own.
        List<Row> rows = TextLayout.Wrap(now.Label.Row(theme, theme.TextStyle), width - indent);
        if (rows.Count == 0) rows.Add([]);
        if (rows[^1].Columns() + 2 + text.Length <= width - indent) rows[^1].Put("  ", default).Put(text, strong);
        else rows.Add(RowKit.Of(text.Length > width - indent ? Words(now, width - indent) : text, strong));
        return [.. rows.Select((row, i) => i == 0 ? new Row(sign).Put(" ", default).Put(row) : RowKit.Of(RowKit.Space(indent), default).Put(row))];
    }

    private List<Row>? BarRows(in Moment now, int width, TimeCounterStyle look, UiTheme theme)
    {
        string text = Small(now);
        int least = look.Open.Length + look.Close.Length + text.Length + 14; // with ten columns of the bar
        Row row = Name(now, theme, theme.TextStyle).Cut(Math.Max(width - least, Math.Max(1, width / 3)));
        if (row.Count > 0) row.Put("  ", default);
        int room = Math.Min(BarColumns, width - row.Columns() - look.Open.Length - look.Close.Length - 2 - text.Length);
        if (room < 5) return null;
        row.Put(look.Open, theme.BorderStyle).Put(Bar(now, room, look, theme)).Put(look.Close, theme.BorderStyle);
        return [row.Put("  ", default).Put(text, Strong(now, theme))];
    }

    private Row Bar(in Moment now, int room, TimeCounterStyle look, UiTheme theme)
    {
        // Full is only full, and empty is only empty.
        int on = now.Part >= 1 ? room : now.Part <= 0 ? 0 : Math.Clamp((int)Math.Round(now.Part * room), 1, room - 1);
        return RowKit.Of(RowKit.Repeat(look.Full, on), UiStyle.Plain.Color(ToneOf(now).Color(theme))).Put(RowKit.Repeat(look.Empty, room - on), theme.BorderStyle);
    }

    private List<Row>? CardRows(in Moment now, int width, TimeCounterStyle look, UiTheme theme)
    {
        string text = Small(now);
        Row name = Name(now, theme, theme.AccentStyle);
        int inner = Math.Min(width - 4, Math.Max(CardColumns, Math.Max(text.Length, name.Columns() + 2)));
        if (inner < text.Length) return null;
        TimeCounterStyle bar = theme.Glyphs == ThemeGlyphs.Ascii ? TimeCounterStyles.Ascii : look;
        return RowKit.Frame([RowKit.Of(text, Strong(now, theme)), Bar(now, inner, bar, theme)], inner + 4, look.Frame, null, theme, name);
    }

    private List<Row>? PillRows(in Moment now, int width, UiTheme theme)
    {
        string text = $" {Small(now)} ";
        Row name = Name(now, theme, theme.TextStyle);
        int room = width - text.Length - 2;
        if (room < (name.Count > 0 ? 3 : -2)) return null;
        UiStyle back = UiStyle.Plain.On(theme.Surface);
        Row row = name.Count == 0 ? [] : RowKit.Of(" ", back).Put(name.Cut(room).On(theme.Surface)).Put(" ", back);
        return [row.Put(text, RowKit.Filled(ToneOf(now).Color(theme)).Bold())];
    }

    private List<Row>? BoxRows(in Moment now, int width, TimeCounterStyle look, UiTheme theme)
    {
        // A countdown keeps its boxes until the end.
        TimeSpan time = Whole(now, TimeSpan.FromSeconds(1)), most = now.Total ?? time;
        var parts = new List<(string Digits, string Name)>(4);
        if (most.TotalDays >= 1) parts.Add((((long)time.TotalDays).ToString("00", CultureInfo.InvariantCulture), Said("days")));
        if (most.TotalHours >= 1) parts.Add((time.Hours.ToString("00", CultureInfo.InvariantCulture), Said("hours")));
        parts.Add((time.Minutes.ToString("00", CultureInfo.InvariantCulture), Said("min")));
        parts.Add((time.Seconds.ToString("00", CultureInfo.InvariantCulture), Said("sec")));

        int box = parts.Max(part => Math.Max(part.Digits.Length + 4, CharacterWidth.Width(part.Name)));
        if (parts.Count * (box + 1) - 1 > width) return null;
        UiStyle strong = Strong(now, theme);
        List<Row> rows = [[], [], [], []];
        for (int i = 0; i < parts.Count; i++)
        {
            List<Row> frame = RowKit.Frame([RowKit.Of(parts[i].Digits, strong).Aligned(box - 4, TextAlignment.Center)], box, look.Frame, null, theme);
            for (int y = 0; y < 4; y++)
            {
                if (i > 0) rows[y].Put(y == 1 ? ":" : " ", strong);
                rows[y].Put(y < frame.Count && y < 3 ? frame[y].Pad(box) : RowKit.Of(y == 3 ? parts[i].Name : string.Empty, theme.MutedStyle).Aligned(box, TextAlignment.Center));
            }
        }

        Row name = Name(now, theme, theme.TextStyle);
        return name.Count > 0 ? [name.Cut(width), .. rows] : rows;
    }

    private List<Row>? RingRow(in Moment now, int width, UiTheme theme)
    {
        if (width < RingColumns) return null;
        const double Middle = RingRows * 2 - 0.5, Outside = RingRows * 2, Thick = 3.2;
        double part = now.Part;
        var ring = new DotCanvas(RingColumns, RingRows);
        for (int y = 0; y < RingRows * 4; y++)
        {
            for (int x = 0; x < RingColumns * 2; x++)
            {
                double away = Math.Sqrt((x - Middle) * (x - Middle) + (y - Middle) * (y - Middle)), at = Turn(x - Middle, y - Middle);
                // A countdown empties from the top on, as the hand of a clock goes. What is gone stays as a thin line.
                bool on = part > 0 && (now.Total is null ? at < part : at >= 1 - part);
                if (away <= Outside && away > Outside - Thick && (on || Math.Abs(away - Outside + Thick / 2) < 0.7)) ring.Set(x, y);
            }
        }

        var canvas = new ChartCanvas(RingColumns, RingRows);
        UiColor color = ToneOf(now).Color(theme);
        for (int y = 0; y < RingRows; y++)
        {
            for (int x = 0; x < RingColumns; x++)
            {
                if (ring.Glyph(x, y) is not (var glyph and not '\0')) continue;
                double at = Turn(x * 2 + 0.5 - Middle, y * 4 + 1.5 - Middle);
                canvas.Put(x, y, glyph, part > 0 && (now.Total is null ? at < part : at >= 1 - part) ? color : theme.Border);
            }
        }

        string text = Small(now);
        bool inside = text.Length <= RingColumns - 6;
        if (inside) canvas.PutText((RingColumns - text.Length) / 2, RingRows / 2, text, Strong(now, theme));
        Row name = Name(now, theme, theme.TextStyle).Cut(width);
        int block = Math.Max(RingColumns, Math.Max(name.Columns(), inside ? 0 : text.Length));
        if (block > width) return null;
        var rows = new List<Row>(RingRows + 2);
        for (int y = RingRows - 1; y >= 0; y--) rows.Add(canvas.Row(y).Aligned(block, TextAlignment.Center));
        if (!inside) rows.Add(RowKit.Of(text, Strong(now, theme)).Aligned(block, TextAlignment.Center));
        if (name.Count > 0) rows.Add(name.Aligned(block, TextAlignment.Center));
        return rows;

        // Which part of a turn it is from the top to this place, with the clock.
        static double Turn(double x, double y) => (Math.Atan2(x, y) / (2 * Math.PI) + 1) % 1;
    }

    // ------------------------------------------------------------------ large digits

    private List<Row>? DigitRows(in Moment now, int width, TimeCounterStyle look, UiTheme theme)
    {
        // A countdown has the places of its whole time, everything else two digits for the minutes.
        string text = Clock(Whole(now));
        text = now.Total is { } total ? text.PadLeft(Clock(total).Length) : text.PadLeft(ShortTime + (_tenths ? 2 : 0), '0');
        if (_tenths) text = text[..^2] + "." + text[^1]; // the comma of some languages would hang below the line
        BannerShape shape = theme.Glyphs == ThemeGlyphs.Ascii || look.Ascii ? BannerShape.Ascii : look.Letters.Shape;
        if (Press(shape, text, width) is not { } press) return null;

        List<Row> rows = Large(press, text, look.Letters.Gradient, Strong(now, theme).Bold(false), theme);
        Row name = Name(now, theme, theme.TextStyle);
        return name.Count > 0 ? [name.Cut(width), .. rows] : rows;
    }

    /// <summary>The largest size that fits, or null.</summary>
    private static DotPress? Press(BannerShape shape, string text, int width)
    {
        bool fine = shape is BannerShape.Halves or BannerShape.Shadow or BannerShape.Braille;
        var press = new DotPress(fine ? DotFont.Big : DotFont.Small, shape, BannerSpacing.Normal);
        if (Columns(press, text) <= width) return press;
        press = fine ? new DotPress(DotFont.Small, shape == BannerShape.Braille ? shape : BannerShape.Halves, BannerSpacing.Normal)
            : new DotPress(DotFont.Small, shape, BannerSpacing.Normal) { Narrow = true };
        return Columns(press, text) <= width ? press : null;
    }

    /// <summary>The columns of the widest digit. Every digit gets as many, so nothing moves when a 1 follows a 0.</summary>
    private static int Place(DotPress press)
    {
        int widest = 0;
        for (char digit = '0'; digit <= '9'; digit++) widest = Math.Max(widest, press.Width(digit.ToString()));
        return widest;
    }

    private static int Gap(DotPress press) => press.Width("00") - 2 * press.Width("0");

    private static bool IsDigit(char c) => c == ' ' || char.IsAsciiDigit(c);

    private static int Columns(DotPress press, string text)
    {
        int place = Place(press), columns = (text.Length - 1) * Gap(press);
        foreach (char c in text) columns += IsDigit(c) ? place : press.Width(c.ToString());
        return columns;
    }

    /// <summary>A clock has its colon in the middle of the digits, and not on the line as in a text.</summary>
    private static (BannerCell[][] Cells, int Top) Colon(BannerCell[][] cells, int height) => (height, cells.Length) switch
    {
        (5, 4) => ([cells[0], cells[1], cells[3]], 1),
        (3, 2) when cells[0][0].Text == "⠛" => (Array.ConvertAll(cells, row => Array.ConvertAll(row, cell => cell with { Text = "⣤" })), 0),
        _ => (cells, (height - cells.Length + 1) / 2),
    };

    private static List<Row> Large(DotPress press, string text, bool gradient, UiStyle color, UiTheme theme)
    {
        int digit = Place(press), gap = Gap(press), all = Columns(press, text), height = Math.Max(press.Draw("0").Length, press.Draw(":").Length), column = 0;
        var rows = new List<Row>(height);
        for (int y = 0; y < height; y++) rows.Add([]);
        foreach (char c in text)
        {
            BannerCell[][] cells = c == ' ' ? [] : press.Draw(c.ToString());
            int top = height - cells.Length; // all of them stand on the same line
            if (c == ':') (cells, top) = Colon(cells, height);
            int wide = cells.Length == 0 ? 0 : cells[0].Length, place = IsDigit(c) ? digit : wide, before = (place - wide) / 2;
            for (int y = 0; y < height; y++)
            {
                rows[y].Put(RowKit.Space(column == 0 ? before : gap + before), default);
                int from = y - top;
                for (int x = 0; x < wide; x++)
                {
                    BannerCell cell = from < 0 || from >= cells.Length ? new BannerCell(" ", BannerInk.None) : cells[from][x];
                    rows[y].Put(cell.Text, cell.Ink switch
                    {
                        BannerInk.None => default,
                        BannerInk.Shadow => theme.MutedStyle,
                        _ => gradient ? theme.Gradient.At((column + before + x) / (double)Math.Max(1, all - 1)) : color,
                    });
                }

                rows[y].Put(RowKit.Space(place - wide - before), default);
            }

            column += place + gap;
        }

        return rows;
    }
}
