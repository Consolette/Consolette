using System.Globalization;
using System.Numerics;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Asks for a number with a line and a knob: <c>new Slider("Volume").Range(0, 100).Step(5).Unit("%").Ask()</c>. The arrows
/// move the knob, and digits type the value. The short way is <c>UI.Slide("Volume", 0, 100)</c>.
/// </summary>
public sealed class Slider : SliderPrompt<Slider, int, int>
{
    /// <summary>Creates the question. The range is 0 to 100.</summary>
    public Slider(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public Slider(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The value where the knob stands.</summary>
    public int Value => To;

    private protected override int Answered(int from, int to) => to;

    private protected override (int From, int To) Parts(int answer) => (answer, answer);
}

/// <summary>Asks for a number of any type with a line and a knob: <c>new Slider&lt;double&gt;("Zoom").Range(0.5, 3).Step(0.25)</c>.</summary>
public sealed class Slider<T> : SliderPrompt<Slider<T>, T, T> where T : struct, INumber<T>
{
    /// <summary>Creates the question. The range is 0 to 100.</summary>
    public Slider(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public Slider(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The value where the knob stands.</summary>
    public T Value => To;

    private protected override T Answered(T from, T to) => to;

    private protected override (T From, T To) Parts(T answer) => (answer, answer);
}

/// <summary>
/// A slider with two knobs, for a smallest and a largest value: <c>(int from, int to) = new RangeSlider("Price").Range(0, 500).Ask();</c>.
/// Tab or Space goes to the other knob. The short way is <c>UI.SlideRange("Price", 0, 500)</c>.
/// </summary>
public sealed class RangeSlider : SliderPrompt<RangeSlider, int, (int From, int To)>
{
    /// <summary>Creates the question. The range is 0 to 100.</summary>
    public RangeSlider(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public RangeSlider(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Sets the two values for a user who only presses Enter, and for a program that runs without a terminal.</summary>
    public RangeSlider Default(int from, int to) => Default((from, to));

    private protected override bool IsSpan => true;

    private protected override (int From, int To) Answered(int from, int to) => (from, to);

    private protected override (int From, int To) Parts((int From, int To) answer) => answer;
}

/// <summary>A slider with two knobs for numbers of any type.</summary>
public sealed class RangeSlider<T> : SliderPrompt<RangeSlider<T>, T, (T From, T To)> where T : struct, INumber<T>
{
    /// <summary>Creates the question. The range is 0 to 100.</summary>
    public RangeSlider(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public RangeSlider(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Sets the two values for a user who only presses Enter, and for a program that runs without a terminal.</summary>
    public RangeSlider<T> Default(T from, T to) => Default((from, to));

    private protected override bool IsSpan => true;

    private protected override (T From, T To) Answered(T from, T to) => (from, to);

    private protected override (T From, T To) Parts((T From, T To) answer) => answer;
}

/// <summary>The base of the questions with a line and one or two knobs.</summary>
public abstract partial class SliderPrompt<TSelf, T, TResult> : Prompt<TSelf, TResult>
    where TSelf : SliderPrompt<TSelf, T, TResult>
    where T : struct, INumber<T>
{
    // Everything is counted with decimal, because 0.1 + 0.2 is 0.3 there. This is the largest number that it can hold safely.
    private const decimal Largest = 1e20m;

    private static readonly bool Decimals = T.CreateSaturating(0.5) != T.Zero;

    private readonly LineEditor _typed = new() { OneWord = true };
    private decimal _low, _high = 100, _step, _from, _to;
    private bool _placed, _onFirst;
    private (decimal From, Tone Tone)[] _zones = [];
    private (string Low, string High) _ends = (string.Empty, string.Empty);
    private Func<T, string>? _show;
    private string _unit = string.Empty;
    private SliderStyle? _look;

    private protected SliderPrompt(StyledLine? label, IInputReader? reader) : base(label, reader) => _typed.Allows = MayType;

    // ------------------------------------------------------------------ settings

    /// <summary>Sets the smallest and the largest value. The default is 0 to 100.</summary>
    public TSelf Range(T smallest, T largest)
    {
        (_low, _high) = (Exact(smallest), Exact(largest));
        if (_high < _low) (_low, _high) = (_high, _low);
        return (TSelf)this;
    }

    /// <summary>
    /// Sets how much one key press changes the value. Then only these steps can be the answer, also when the user types
    /// a number. Without it a step is 1, or a round number that fits the range.
    /// </summary>
    public TSelf Step(T step)
    {
        _step = Math.Abs(Exact(step));
        return (TSelf)this;
    }

    /// <summary>Shows a unit behind the value, for example "%" or "GB".</summary>
    public TSelf Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return (TSelf)this;
    }

    /// <summary>
    /// The value from which on another color counts: <c>.Zones((70, Tone.Warning), (90, Tone.Error))</c>.
    /// Everything below the first zone is good.
    /// </summary>
    public TSelf Zones(params (T From, Tone Tone)[] zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        _zones = [.. zones.Select(zone => (Exact(zone.From), zone.Tone)).OrderBy(zone => zone.Item1)];
        return (TSelf)this;
    }

    /// <summary>Writes a word at each end of the line: <c>.Ends("quiet", "loud")</c>.</summary>
    public TSelf Ends(StyledLine low, StyledLine high)
    {
        _ends = (low.Plain(), high.Plain());
        return (TSelf)this;
    }

    /// <summary>Says which text to show for a value: <c>.Show(x => x == 0 ? "off" : $"{x} min")</c>.</summary>
    public TSelf Show(Func<T, StyledLine> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _show = value => text(value).Plain();
        return (TSelf)this;
    }

    /// <summary>Applies a preset from <see cref="SliderStyles"/>.</summary>
    public TSelf Style(SliderStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return (TSelf)this;
    }

    /// <summary>Looks like a progress bar: <c>.Style(ProgressBarStyles.Beads)</c>.</summary>
    public TSelf Style(ProgressBarStyle bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        return Style(new SliderStyle { Shape = SliderShape.Bar, Bar = bar, Ascii = bar.Ascii });
    }

    /// <summary>Looks like a gauge: <c>.Style(GaugeStyles.Thermometer)</c>.</summary>
    public TSelf Style(GaugeStyle gauge)
    {
        ArgumentNullException.ThrowIfNull(gauge);
        return Style(new SliderStyle { Shape = SliderShape.Gauge, Gauge = gauge, Ascii = gauge.Ascii });
    }

    // ------------------------------------------------------------------ state

    private protected virtual bool IsSpan => false;

    private protected abstract TResult Answered(T from, T to);

    private protected abstract (T From, T To) Parts(TResult answer);

    private protected T To
    {
        get
        {
            Place();
            return Number(_to);
        }
    }

    private SliderStyle SlideLook => _look ?? SliderStyles.Line;

    private protected override PromptStyle OwnLook => SlideLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => SlideLook.Ascii || base.IsAscii;

    private protected override string Aside => string.Empty;

    private static decimal Exact(T value) => Math.Clamp(decimal.CreateSaturating(value), -Largest, Largest);

    private static T Number(decimal value) => T.CreateSaturating(value);

    /// <summary>The knobs get their places when somebody looks, because the settings can come in any order.</summary>
    private void Place()
    {
        if (_placed) return;
        _placed = true;
        (T from, T to) = HasDefault ? Parts(DefaultValue) : (Number(_low), Number(IsSpan ? _high : _low));
        (_from, _to) = (Inside(Exact(from)), Inside(Exact(to)));
        if (IsSpan && _from > _to) (_from, _to) = (_to, _from);
    }

    private decimal Inside(decimal value) => Math.Clamp(value, _low, _high);

    /// <summary>One key press: the step of the program, or a round number so that the whole way takes about a hundred of them.</summary>
    private decimal OneStep
    {
        get
        {
            if (_step > 0) return _step;
            decimal wide = _high - _low, step = 1;
            if (wide <= 0 || (wide <= 200 && (!Decimals || wide >= 20))) return 1;
            // 1, 2 or 5 with any number of zeros.
            while (step > 1e-8m && step * 100 > wide) step /= 10;
            while (step * 1000 <= wide) step *= 10;
            return step * 100 >= wide ? step : step * 200 >= wide ? step * 2 : step * 500 >= wide ? step * 5 : step * 10;
        }
    }

    /// <summary>With Shift the knob goes ten steps, but never more than a fifth of the way.</summary>
    private int ManySteps => (int)Math.Clamp(Math.Floor((_high - _low) / OneStep / 5), 1, 10);

    private protected override void DefaultChanged(TResult value) => _placed = false;

    private protected override void Clear()
    {
        (_placed, _onFirst) = (false, false);
        _typed.Set(string.Empty);
    }

    // ------------------------------------------------------------------ keys

    private protected override PasteUse Paste => PasteUse.Line;

    // Tab goes to the next field or part, so where it stands among others the other end has the space bar.
    private protected override (string Key, string What)[] ChangesWith => IsSpan ? [("←→", "change"), ("Space", "other end")] : [("←→", "change")];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Place();
        int steps = (key.Modifiers & (ConsoleModifiers.Shift | ConsoleModifiers.Control)) != 0 ? ManySteps : 1;
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: return Move(-steps);
            case ConsoleKey.RightArrow: return Move(steps);
            case ConsoleKey.UpArrow when !InForm: return Move(steps);
            case ConsoleKey.DownArrow when !InForm: return Move(-steps);
            case ConsoleKey.PageUp: return Move(ManySteps);
            case ConsoleKey.PageDown: return Move(-ManySteps);
            case ConsoleKey.Home: return Set(_low);
            case ConsoleKey.End: return Set(_high);
            case ConsoleKey.Tab when IsSpan && !InForm: return Turn();
            case ConsoleKey.Backspace when _typed.Text.Length > 0: return Typed(key);
        }

        char c = key.KeyChar;
        if (c == ' ') return IsSpan && Turn();
        if (c == '+') return Move(1);
        if (c == '-' && (_low >= 0 || _typed.Text.Length > 0)) return Move(-1);
        return c > ' ' && (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) == 0 && MayType(c, _typed) && Typed(key);
    }

    private bool MayType(char c, LineEditor typed) => c switch
    {
        '-' => typed.Cursor == 0 && !typed.Text.StartsWith('-') && _low < 0,
        _ => typed.Length < 40 && (KeyBurst.IsPasted || NumberText.IsPart(c, Decimals)),
    };

    private bool Typed(ConsoleKeyInfo key)
    {
        _typed.Press(key);
        // The knob follows as long as the number is a possible one.
        if (Read(_typed.Text) is { } value && value >= _low && value <= _high && (Decimals || value == Math.Floor(value))) Put(value);
        return true;
    }

    // Also a whole number is read with its decimal places, so that 2.5 gets a message.
    private static decimal? Read(string text) => NumberText.TryRead(text, decimals: true, positive: false, out decimal value, out _) ? value : null;

    private bool Turn()
    {
        _onFirst = !_onFirst;
        _typed.Set(string.Empty);
        return true;
    }

    private bool Set(decimal value)
    {
        _typed.Set(string.Empty);
        Put(value);
        return true;
    }

    /// <summary>One knob never goes over the other one.</summary>
    private void Put(decimal value)
    {
        if (!IsSpan) _to = value;
        else if (_onFirst) _from = Math.Min(value, _to);
        else _to = Math.Max(value, _from);
    }

    /// <summary>The knob goes to the place of a click, on the next step. With two knobs it is the nearer one.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (_typed.Click(click)) return true;
        if (click.Item is SliderPicture.FirstKnob or SliderPicture.LastKnob && !click.IsBehind)
        {
            if (_onFirst != (click.Item == SliderPicture.FirstKnob)) Turn();
            return true;
        }

        if (SliderPicture.PlaceOf(click) is not { } place) return false;
        Place();
        decimal value = _low + (_high - _low) * (decimal)place, step = OneStep;
        if (place is > 0 and < 1) value = Inside(Origin + Math.Round((value - Origin) / step, MidpointRounding.AwayFromZero) * step);
        decimal toFirst = Math.Abs(value - _from), toLast = Math.Abs(value - _to);
        if (IsSpan && (toFirst != toLast || _from == _to)) _onFirst = _from == _to ? value < _from : toFirst < toLast;
        return Set(value);
    }

    /// <summary>From a value between two steps the first key goes to the next step.</summary>
    private bool Move(int steps)
    {
        decimal step = OneStep, start = Origin, now = _onFirst ? _from : _to, place = (now - start) / step;
        decimal to = start + (steps > 0 ? Math.Floor(place) : Math.Ceiling(place)) * step + steps * step;
        return Set(Inside(to));
    }

    /// <summary>Steps of the program count from the smallest value. The round ones count from 0.</summary>
    private decimal Origin => _step > 0 ? _low : 0;

    /// <summary>Why this value cannot be the answer, or null.</summary>
    private string? Why(decimal value)
    {
        if (value < _low || value > _high) return Said($"Please choose a number from {TextOf(_low)} to {TextOf(_high)}");
        if (!Decimals && value != Math.Floor(value)) return Said("Please choose a whole number");
        if (_step == 0 || value == _low || value == _high) return null;
        if (HasDefault && Parts(DefaultValue) is var (from, to) && (value == Exact(from) || value == Exact(to))) return null;
        decimal below = _low + Math.Floor((value - _low) / _step) * _step;
        return below == value ? null : Said($"Please choose {TextOf(below)} or {TextOf(Inside(below + _step))}");
    }

    private protected override bool TryRead(out TResult answer, out string problem)
    {
        Place();
        answer = Answered(Number(_from), Number(_to));
        problem = _typed.Text.Length == 0 ? string.Empty
            : Read(_typed.Text) is not { } typed ? Said("Please type a number")
            : Why(typed) ?? (IsSpan && _onFirst && typed > _to ? Said($"Please choose {TextOf(_to)} or less") : IsSpan && !_onFirst && typed < _from ? Said($"Please choose {TextOf(_from)} or more") : string.Empty);
        if (problem.Length == 0 && Why(_from) is { } first && IsSpan) problem = first;
        if (problem.Length == 0 && Why(_to) is { } last) problem = last;
        return problem.Length == 0;
    }

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0 && HasDefault) return null;
        Place();
        string[] parts = IsSpan ? line.Split([' ', ';', '…', '–'], StringSplitOptions.RemoveEmptyEntries) : [_unit.Length > 0 && line.EndsWith(_unit, StringComparison.OrdinalIgnoreCase) ? line[..^_unit.Length] : line];
        if (IsSpan && (parts.Length != 2 || Read(parts[0]) is null || Read(parts[1]) is null)) return Said("Please write two numbers with a space between them.");
        if (parts.Length == 0 || Read(parts[0]) is not { } first) return Said("Please type a number.");
        decimal second = IsSpan ? Read(parts[1])!.Value : first;
        if ((Why(first) ?? Why(second)) is { } problem) return problem + ".";
        (_from, _to) = first <= second ? (first, second) : (second, first);
        return null;
    }

    // ------------------------------------------------------------------ texts and the picture

    /// <summary>All values have as many decimal places as the step, so nothing moves.</summary>
    private string TextOf(decimal value, bool withUnit = true)
    {
        if (_show is not null) return RowKit.Clean(_show(Number(value)).ReplaceLineEndings(" "));
        int places = Math.Max(Places(OneStep), Places(value) is var own && (value - Origin) % OneStep != 0 ? own : 0);
        string number = value.ToString("N" + Math.Min(places, 8).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return _unit.Length == 0 || !withUnit ? number : _unit is "%" or "°" ? number + _unit : number + " " + _unit;
    }

    private static int Places(decimal value)
    {
        int places = 0;
        for (value = Math.Abs(value); places < 8 && value != Math.Floor(value); places++) value = (value - Math.Floor(value)) * 10;
        return places;
    }

    private string Text => TextOf(_from, _to);

    /// <summary>"120 – 340 €": the unit stands only once.</summary>
    private string TextOf(decimal from, decimal to) => IsSpan ? $"{TextOf(from, withUnit: false)} – {TextOf(to)}" : TextOf(to);

    private int TextWidth
    {
        get
        {
            // Room for the longest value, so the line stands still.
            int longest = Math.Max(CharacterWidth.Width(TextOf(_low, _low)), CharacterWidth.Width(TextOf(_high, _high)));
            return Math.Max(CharacterWidth.Width(Text), longest);
        }
    }

    private protected override Row Describe(TResult answer, UiTheme theme)
    {
        (T from, T to) = Parts(answer);
        return RowKit.Of(TextOf(Exact(from), Exact(to)), theme.AccentStyle.Bold(false));
    }

    private double PartOf(decimal value) => _high <= _low ? 0 : (double)((value - _low) / (_high - _low));

    private SliderPicture Picture(SliderStyle look, UiTheme theme, bool active) => new(look, theme, active)
    {
        From = PartOf(_from),
        To = PartOf(_to),
        IsSpan = IsSpan,
        OnFirst = _onFirst,
        Zones = [.. _zones.Select(zone => (PartOf(zone.From), zone.Tone))],
        Ends = look.Shape == SliderShape.Scale ? (string.Empty, string.Empty) : _ends,
        Value = Text,
        ValueWidth = TextWidth,
        Owner = UiScreen.TakesClicks(this) ? this : null,
        Marks = look.Shape == SliderShape.Scale ? Marks() : [],
    };

    /// <summary>The texts of the scale: the two ends, and round places between them.</summary>
    private List<(double, string)> Marks()
    {
        var marks = new List<(double, string)>();
        if (_high <= _low) return marks;
        int parts = 4;
        // With only a few steps every one of them has its number.
        decimal steps = (_high - _low) / OneStep;
        if (steps is >= 1 and <= 10 && steps == Math.Floor(steps)) parts = (int)steps;
        for (int i = 0; i <= parts; i++)
        {
            decimal value = _low + (_high - _low) * i / parts;
            if (!Decimals && value != Math.Floor(value)) continue;
            string text = i == 0 && _ends.Low.Length > 0 ? _ends.Low : i == parts && _ends.High.Length > 0 ? _ends.High : TextOf(value);
            marks.Add((i / (double)parts, text));
        }

        return marks;
    }

    private Row TypedRow(UiTheme theme, bool active, int room, SliderPicture picture)
    {
        // The line stays where it is, only the number becomes a field.
        Row row = picture.OneRow(room);
        Row typed = _typed.Show(Math.Max(1, Math.Min(room, Math.Max(TextWidth, _typed.Text.Length + 1))), active, theme.TextStyle, theme.MutedStyle, Caret.Style(theme));
        int line = row.Columns() - TextWidth;
        return line <= 0 ? typed : row.Take(0, line).Put(typed);
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Place();
        _typed.Owner = this;
        SliderStyle look = SlideLook;
        // A dial has only one hand.
        if (IsSpan && look.Shape == SliderShape.Gauge) look = look with { Shape = look.Gauge.Shape == GaugeShape.Bar ? SliderShape.Bar : SliderShape.Line, Bar = ProgressBarStyles.Solid };
        SliderPicture picture = Picture(look, theme, active);
        Row Field(int room) => _typed.Text.Length > 0 ? TypedRow(theme, active, room, picture) : picture.OneRow(room);
        Row ValueField(int room) => _typed.Text.Length > 0 ? _typed.Show(room, active, theme.TextStyle, theme.MutedStyle, Caret.Style(theme)) : RowKit.Of(RowKit.Shorten(Text, room), picture.Strong);

        Func<int, Row> keys = room => IsSpan
            ? PromptLook.Keys(room, string.Empty, theme, ("←→", "change"), (InForm ? "Space" : "Tab", "other end"), ("Enter", "take"), ("Shift+←→", "faster"), ("0-9", "type"))
            : PromptLook.Keys(room, string.Empty, theme, ("←→", "change"), ("Enter", "take"), ("Shift+←→", "faster"), ("0-9", "type"));

        return look.Shape switch
        {
            SliderShape.Scale => With(theme, field: ValueField, fieldRoom: TextWidth, keys: keys,
                body: (room, rows) => Below(room, space => picture.WithScale(space, rows)) ?? Below(room, space => space < 5 ? [] : [picture.OneRow(space, withValue: false)])!),
            SliderShape.Tag => With(theme, field: _typed.Text.Length > 0 ? ValueField : null, fieldRoom: TextWidth, keys: keys,
                body: (room, rows) => Below(room, space => picture.WithTag(space, rows)) ?? Below(room, space => [Field(space)])!),
            SliderShape.Gauge when look.Gauge.Shape == GaugeShape.Bar => With(theme, fieldRoom: 20 + TextWidth, keys: keys,
                field: room => _typed.Text.Length > 0 || room < 12 ? ValueField(room) : Dial(look.Gauge, room, 1)![0]),
            SliderShape.Gauge => With(theme, field: _typed.Text.Length > 0 ? ValueField : null, fieldRoom: TextWidth, keys: keys, openRows: 10,
                body: (room, rows) => Below(room, space => Dial(look.Gauge, space, rows)) ?? Below(room, space => [Field(space)])!),
            _ => With(theme, field: Field, fieldRoom: Math.Min(look.Longest, 20) + TextWidth, keys: keys),
        };
    }

    private List<Row>? Dial(GaugeStyle look, int room, int rows)
    {
        // The dial writes the number itself, so a text of the program would be lost there. It stands below the dial.
        bool round = look.Shape is GaugeShape.Arc or GaugeShape.Needle or GaugeShape.Thermometer;
        int below = look.Shape == GaugeShape.Thermometer ? 5 : 1;
        if (_show is not null && look.Shape != GaugeShape.Arc) below++;
        int high = round ? Math.Min(6, rows - below) : 0;
        if (round && (high < 3 || room < 12)) return null;
        var gauge = new Gauge(_show is null ? string.Empty : Text, (double)_to).Range((double)_low, (double)_high).Style(look).Unit(_unit is "%" or "°" || _unit.Length == 0 ? _unit : " " + _unit)
            .Zones([.. _zones.Select(zone => ((double)zone.From, zone.Tone))]);
        gauge.Owner = UiScreen.TakesClicks(this) ? this : null;
        if (high > 0) gauge.Height(high);
        List<Row> picture = gauge.RowsFor(room);
        return picture.Count <= rows ? picture : null;
    }
}
