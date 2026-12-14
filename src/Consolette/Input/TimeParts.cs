using System.Globalization;

namespace Consolette;

/// <summary>
/// A time that is changed part by part: hours, minutes, seconds and AM or PM. The questions for a time and for a day with
/// a time use it.
/// </summary>
internal sealed class TimeParts
{
    private const int Day = 86_400, LastSecond = Day - 1;

    private enum Part { Hour, Minute, Second, Half }

    private int _value, _min, _max = LastSecond, _step = 1, _typed;
    private bool _isTyping, _wentOn;

    /// <summary>The hours go from 1 to 12, with AM and PM.</summary>
    public bool Twelve { get; set; }

    public bool HasSeconds { get; set; }

    public int Step { get => _step; set => _step = Math.Clamp(value, 1, 720); }

    /// <summary>The number of the part that the keys change.</summary>
    public int At { get; private set; }

    public TimeOnly Value
    {
        get => TimeOf(_value);
        set => (_value, _isTyping) = (Seconds(value), false);
    }

    /// <summary>The first and the last possible time. From 22:00 to 6:00 goes over midnight.</summary>
    public void Range(TimeOnly from, TimeOnly to) => (_min, _max) = (Seconds(from), Seconds(to));

    private bool IsFree => _min == 0 && _max >= LastSecond - 59;

    private Part[] Parts => (HasSeconds, Twelve) switch
    {
        (true, true) => [Part.Hour, Part.Minute, Part.Second, Part.Half],
        (true, false) => [Part.Hour, Part.Minute, Part.Second],
        (false, true) => [Part.Hour, Part.Minute, Part.Half],
        _ => [Part.Hour, Part.Minute],
    };

    private static int Seconds(TimeOnly time) => (int)(time.Ticks / TimeSpan.TicksPerSecond);

    private static TimeOnly TimeOf(int seconds) => new(seconds * TimeSpan.TicksPerSecond);

    private bool IsAllowed(int seconds) => _min <= _max ? seconds >= _min && seconds <= _max : seconds >= _min || seconds <= _max;

    /// <summary>The start for a clock time: without seconds, on the next step, inside the range.</summary>
    public TimeOnly Near(TimeOnly time)
    {
        int seconds = Seconds(time);
        if (!HasSeconds) seconds -= seconds % 60;
        int step = _step * 60;
        if (_step > 1) seconds = (seconds + step - 1) / step * step % Day;
        return TimeOf(IsAllowed(seconds) ? seconds : _min);
    }

    public void GoTo(int part) => (At, _isTyping) = (Math.Clamp(part, 0, Parts.Length - 1), false);

    /// <summary>Why the time cannot be the answer, or null.</summary>
    public string? Problem
    {
        get
        {
            if (!IsAllowed(_value)) return $"Please choose a time from {Text(TimeOf(_min))} to {Text(TimeOf(_max))}";
            int step = _step * 60, rest = _value % step;
            if (_step == 1 || rest == 0 || _value == _min || _value == _max) return null;
            return $"Please choose a time in steps of {_step} minutes, for example {Text(TimeOf(_value - rest))} or {Text(TimeOf((_value - rest + step) % Day))}";
        }
    }

    // ------------------------------------------------------------------ keys

    /// <summary>Uses one key. Returns false when it means nothing here, so that the arrows can leave the time.</summary>
    public bool Use(ConsoleKeyInfo key)
    {
        bool wentOn = _wentOn;
        _wentOn = false;
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: return Go(-1);
            case ConsoleKey.RightArrow: return Go(1);
            case ConsoleKey.UpArrow: return Change(1);
            case ConsoleKey.DownArrow: return Change(-1);
            case ConsoleKey.PageUp: return Set(Next(_value, Part.Hour, 1));
            case ConsoleKey.PageDown: return Set(Next(_value, Part.Hour, -1));
            case ConsoleKey.Home when !IsFree: return Set(_min);
            case ConsoleKey.End when !IsFree: return Set(_max);
            case ConsoleKey.Home: return Set(0);
            case ConsoleKey.End: return Set((HasSeconds ? LastSecond : LastSecond - 59) / (_step * 60) * (_step * 60));
        }

        char c = key.KeyChar;
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        if (char.IsAsciiDigit(c)) return Type(c - '0');
        if (c is ':' or '.' or ' ') return wentOn || Go(1); // in "7:05" the 7 has already gone on to the minutes
        if (!Twelve || c is not ('a' or 'A' or 'p' or 'P')) return false;
        return Set(_value % (Day / 2) + (c is 'p' or 'P' ? Day / 2 : 0));
    }

    private bool Go(int by)
    {
        int to = At + by;
        _isTyping = false;
        if (to < 0 || to >= Parts.Length) return false;
        At = to;
        return true;
    }

    private bool Set(int seconds)
    {
        (_value, _isTyping) = (seconds, false);
        return true;
    }

    private bool Change(int direction) => Set(Next(_value, Parts[At], direction));

    /// <summary>One step of a part up or down. After 23:59 comes 0:00, but a range has an end.</summary>
    private int Next(int seconds, Part part, int direction)
    {
        int size = part switch { Part.Hour => 3600, Part.Minute => _step * 60, Part.Second => 1, _ => Day / 2 };
        int to = seconds + direction * size;
        if (part == Part.Minute && _step > 1)
        {
            // From 14:07 the first step goes to 14:15 or to 14:00.
            int rest = seconds % size;
            if (rest > 0) to = direction > 0 ? seconds - rest + size : seconds - rest;
        }

        if (!IsFree && _min <= _max) return Math.Clamp(to, _min, _max);
        to = (to % Day + Day) % Day;
        return IsAllowed(to) ? to : direction > 0 ? _max : _min;
    }

    /// <summary>Types a digit into the part. When no other digit can follow, the next part comes by itself.</summary>
    private bool Type(int digit)
    {
        Part part = Parts[At];
        if (part == Part.Half) return false;
        int most = part == Part.Hour ? Twelve ? 12 : 23 : 59;
        int number = _isTyping ? _typed * 10 + digit : digit;
        if (number > most)
        {
            // "27": the hour is 2, and the 7 belongs to the minutes.
            if (!Go(1)) number = digit;
            else return Type(digit);
        }

        bool full = _isTyping || number * 10 > most;
        int clock = _value;
        int hour = clock / 3600, minute = clock / 60 % 60, second = clock % 60;
        switch (part)
        {
            case Part.Hour when Twelve: hour = number % 12 + (hour >= 12 ? 12 : 0); break;
            case Part.Hour: hour = number; break;
            case Part.Minute: minute = number; break;
            default: second = number; break;
        }

        _value = hour * 3600 + minute * 60 + second;
        (_typed, _isTyping) = (number, true);
        if (full)
        {
            _wentOn = Go(1);
            _isTyping = false;
        }

        return true;
    }

    // ------------------------------------------------------------------ texts

    public string Text(TimeOnly time)
    {
        string text = Twelve ? $"{(time.Hour + 11) % 12 + 1}:{time.Minute:00}" : $"{time.Hour:00}:{time.Minute:00}";
        if (HasSeconds) text += $":{time.Second:00}";
        return Twelve ? text + (time.Hour < 12 ? " AM" : " PM") : text;
    }

    public string Text() => Text(Value);

    private string TextOf(int seconds, Part part) => part switch
    {
        Part.Hour when Twelve => ((seconds / 3600 + 11) % 12 + 1).ToString(CultureInfo.InvariantCulture).PadLeft(2),
        Part.Hour => (seconds / 3600).ToString("00", CultureInfo.InvariantCulture),
        Part.Minute => (seconds / 60 % 60).ToString("00", CultureInfo.InvariantCulture),
        Part.Second => (seconds % 60).ToString("00", CultureInfo.InvariantCulture),
        _ => seconds < Day / 2 ? "AM" : "PM",
    };

    // ------------------------------------------------------------------ pictures

    /// <summary>The time in one row. The part that the keys change is filled. It has always the same width, so nothing jumps.</summary>
    public Row Line(UiTheme theme, bool active, Tone tone, int room)
    {
        if (!active || room < Parts.Length * 5 - 1) return RowKit.Of(Text(), tone.Style(theme).WithBold(active));
        var row = new Row();
        UiStyle color = tone.Style(theme).WithBold(false);
        for (int i = 0; i < Parts.Length; i++)
        {
            if (i > 0) row.Put(Parts[i] == Part.Half ? " " : ":", theme.MutedStyle);
            string text = TextOf(_value, Parts[i]);
            if (i == At) row.Put("▐", color).Put(text, RowKit.Filled(color.Foreground).Bold()).Put("▌", color);
            else row.Put($" {text} ", theme.TextStyle);
        }

        return row;
    }

    /// <summary>The rows of the picture, or null when the look is only one line or when there is no room for it.</summary>
    public List<Row>? Picture(TimePickerStyle look, UiTheme theme, bool active, int room, int rows)
    {
        int line = Parts.Length * 5 - 1;
        bool ascii = look.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        return look.Shape switch
        {
            TimePickerShape.Boxes when rows >= 3 && room >= Parts.Length * 7 - 1 => Boxes(theme, active, look.Tone),
            TimePickerShape.Wheel when rows >= 3 && room >= line + 4 => Wheel(theme, active, look.Tone, rows >= 5 ? 2 : 1),
            TimePickerShape.Big when rows >= 4 && !ascii => Big(theme, active, look.Tone, room),
            TimePickerShape.Dial when rows >= 5 && room >= 12 && !ascii => Dial(theme, look.Tone, Math.Min(Math.Min(rows, 9), room / 2)),
            TimePickerShape.Day when rows >= 2 && room >= 25 => Across(theme, active, look.Tone, room),
            _ => null,
        };
    }

    private List<Row> Boxes(UiTheme theme, bool active, Tone tone)
    {
        Row top = [], middle = [], bottom = [];
        for (int i = 0; i < Parts.Length; i++)
        {
            bool here = active && i == At;
            UiStyle line = here ? tone.Style(theme).WithBold(false) : theme.BorderStyle;
            if (i > 0)
            {
                top.Put(" ", default);
                middle.Put(Parts[i] == Part.Half ? " " : ":", theme.MutedStyle);
                bottom.Put(" ", default);
            }

            top.Put(here ? "┏━━━━┓" : "╭────╮", line);
            middle.Put(here ? "┃ " : "│ ", line).Put(TextOf(_value, Parts[i]), here ? tone.Style(theme).WithBold() : theme.TextStyle).Put(here ? " ┃" : " │", line);
            bottom.Put(here ? "┗━━━━┛" : "╰────╯", line);
        }

        return [top, middle, bottom];
    }

    /// <summary>The higher values stand above, because the arrow up goes there.</summary>
    private List<Row> Wheel(UiTheme theme, bool active, Tone tone, int around)
    {
        var rows = new List<Row>();
        UiStyle color = tone.Style(theme).WithBold(false);
        for (int y = around; y >= -around; y--)
        {
            if (y == 0)
            {
                Row chosen = active ? Line(theme, true, tone, int.MaxValue) : RowKit.Of($" {Text()} ", theme.TextStyle);
                rows.Add(RowKit.Of("▸ ", color).Put(chosen.On(theme.Selection)).Put(" ◂", color));
                continue;
            }

            Row row = RowKit.Of("  ", default);
            for (int i = 0; i < Parts.Length; i++)
            {
                int value = _value;
                for (int step = 0; step < Math.Abs(y); step++) value = Next(value, Parts[i], Math.Sign(y));
                // At the end of a range nothing comes any more.
                int before = _value;
                for (int step = 1; step < Math.Abs(y); step++) before = Next(before, Parts[i], Math.Sign(y));
                bool none = value == before || (Parts[i] == Part.Half && Math.Abs(y) > 1);
                UiStyle style = Math.Abs(y) > 1 ? theme.BorderStyle : active && i == At ? theme.TextStyle : theme.MutedStyle;
                row.Put(i > 0 ? "  " : " ", default).Put(none ? "  " : TextOf(value, Parts[i]), style).Put(" ", default);
            }

            rows.Add(row);
        }

        return rows;
    }

    private List<Row>? Big(UiTheme theme, bool active, Tone tone, int room)
    {
        List<Row>[] letters = [.. Parts.Select(part => new Banner(TextOf(_value, part).Trim()).Font(BannerFonts.Small).Color(Tone.Default).RowsFor(40))];
        List<Row> colon = new Banner(":").Font(BannerFonts.Small).Color(Tone.Muted).RowsFor(20);
        int height = letters.Max(rows => rows.Count);
        var picture = new List<Row>();
        for (int y = 0; y <= height; y++)
        {
            var row = new Row();
            for (int i = 0; i < letters.Length; i++)
            {
                bool here = active && i == At;
                int wide = Math.Max(Parts[i] == Part.Half ? 0 : 7, RowKit.Widest(letters[i]));
                if (i > 0) row.Put(y < colon.Count && Parts[i] != Part.Half ? new Row().Put(" ", default).Put(colon[y]).Pad(3) : RowKit.Of("   ", default));
                if (y == height) row.Put(RowKit.Repeat(here ? '▔' : ' ', wide), tone.Style(theme).WithBold(false));
                else row.Put(new Row().Put(letters[i][y]).Pad(wide).OnStyle(here ? tone.Style(theme).WithBold(false) : theme.TextStyle));
            }

            picture.Add(row);
        }

        return RowKit.Widest(picture) > room ? null : picture;
    }

    /// <summary>A clock with hands, drawn with fine dots.</summary>
    private List<Row> Dial(UiTheme theme, Tone tone, int rows)
    {
        // Every character has two dots beside each other and four below each other, so the picture is round.
        double middle = (rows * 4 - 1) / 2.0;
        var ring = new DotCanvas(rows * 2, rows);
        var hours = new DotCanvas(rows * 2, rows);
        var minutes = new DotCanvas(rows * 2, rows);
        for (int i = 0; i < 240; i++) Dot(ring, i / 240.0, middle);
        for (int i = 0; i < 12; i++) Ray(ring, i / 12.0, middle - (i % 3 == 0 ? 3 : 1.5), middle);
        Ray(hours, _value % (Day / 2) / (Day / 2.0), 0, middle * 0.5);
        Ray(minutes, _value % 3600 / 3600.0, 0, middle * 0.78);
        var picture = new List<Row>();
        for (int y = rows - 1; y >= 0; y--)
        {
            var row = new Row();
            for (int x = 0; x < rows * 2; x++)
            {
                (char hour, char minute, char edge) = (hours.Glyph(x, y), minutes.Glyph(x, y), ring.Glyph(x, y));
                char all = (char)(hour | minute | edge);
                row.Put(all == '\0' ? " " : all.ToString(), hour != '\0' ? tone.Style(theme).WithBold() : minute != '\0' ? theme.TextStyle : theme.BorderStyle);
            }

            picture.Add(row);
        }

        return picture;

        void Dot(DotCanvas canvas, double turn, double away) =>
            canvas.Set((int)Math.Round(middle + Math.Sin(turn * 2 * Math.PI) * away), (int)Math.Round(middle + Math.Cos(turn * 2 * Math.PI) * away));

        void Ray(DotCanvas canvas, double turn, double from, double to)
        {
            for (double away = from; away <= to; away += 0.5) Dot(canvas, turn, away);
        }
    }

    /// <summary>The day from 0 to 24. The light part is the day, and what is outside of the range is only a thin line.</summary>
    private List<Row> Across(UiTheme theme, bool active, Tone tone, int room)
    {
        int cell = Math.Clamp((room - 1) / 24, 1, 2), size = 24 * cell + 1;
        int at = (int)Math.Round(_value / (double)Day * (size - 1));
        var line = new Row();
        for (int x = 0; x < size; x++)
        {
            int second = Math.Min(LastSecond, (int)((long)x * Day / (size - 1)));
            double light = Math.Clamp((1 - Math.Cos(second / (double)Day * 2 * Math.PI)) * 0.75 - 0.25, 0, 1);
            if (x == at) line.Put("●", tone.Style(theme).WithBold(active));
            else if (IsAllowed(second)) line.Put("━", theme.Info.Mix(theme.Warning, light));
            else line.Put("┄", theme.BorderStyle);
        }

        var scale = new Row();
        for (int hour = 0; hour <= 24; hour += 6)
        {
            string text = !Twelve ? hour.ToString(CultureInfo.InvariantCulture) : $"{(hour + 11) % 12 + 1}{(hour % 24 < 12 ? "am" : "pm")}";
            scale.Pad(Math.Clamp(hour * cell - (hour is 0 ? 0 : text.Length / 2), 0, size - text.Length)).Put(text, theme.MutedStyle);
        }

        return [line, scale];
    }
}
