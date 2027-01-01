namespace Consolette;

/// <summary>
/// Asks for a time: <c>new TimePicker("Start").Step(15).Ask()</c>. The arrows go from hours to minutes and change them, and
/// digits type the time. The short way is <c>UI.PickTime("Start")</c>.
/// </summary>
public sealed partial class TimePicker : Prompt<TimePicker, TimeOnly>
{
    private readonly TimeParts _time = new();
    private TimePickerStyle? _look;
    private TimeOnly? _start;
    private bool _begun;

    /// <summary>Creates the question.</summary>
    public TimePicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public TimePicker(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The minutes go in steps of so many: <c>Step(15)</c> gives 14:00, 14:15, 14:30 and so on.</summary>
    public TimePicker Step(int minutes)
    {
        _time.Step = minutes;
        return this;
    }

    /// <summary>Sets the first and the last time that can be chosen. From 22:00 to 6:00 goes over midnight.</summary>
    public TimePicker Range(TimeOnly from, TimeOnly to)
    {
        _time.Range(from, to);
        return this;
    }

    /// <summary>The hours go from 1 to 12, with AM and PM.</summary>
    public TimePicker AmPm(bool on = true)
    {
        _time.Twelve = on;
        return this;
    }

    /// <summary>Asks for the seconds too.</summary>
    public TimePicker Seconds(bool on = true)
    {
        _time.HasSeconds = on;
        return this;
    }

    /// <summary>Sets the time that is shown at the start. Without it this is the time of now.</summary>
    public TimePicker Start(TimeOnly time)
    {
        (_start, _begun) = (time, false);
        return this;
    }

    /// <summary>Applies a preset from <see cref="TimePickerStyles"/>.</summary>
    public TimePicker Style(TimePickerStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The time that is shown now.</summary>
    public TimeOnly Time => Begun().Value;

    private TimePickerStyle TimeLook => _look ?? TimePickerStyles.Simple;

    private protected override PromptStyle OwnLook => TimeLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => TimeLook.Ascii || base.IsAscii;

    private protected override string Aside => string.Empty;

    /// <summary>The start is only read when somebody looks, because the settings can come in any order.</summary>
    private TimeParts Begun()
    {
        if (_begun) return _time;
        _begun = true;
        _time.Value = _start ?? _time.Near(TimeOnly.FromDateTime(UI.Output.Clock.GetLocalNow().DateTime));
        _time.GoTo(0);
        return _time;
    }

    private protected override void DefaultChanged(TimeOnly value) => Start(value);

    private protected override void Clear() => _begun = false;

    private protected override PasteUse Paste => PasteUse.Line;

    private protected override (string Key, string What)[] ChangesWith => [("↑↓", "change")];

    private protected override IEnumerable<(string Key, string Text)> PartKeys => IsSpoken ? TimeParts.Keys : [];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (key.KeyChar is not ('n' or 'N') || key.Modifiers is ConsoleModifiers.Control or ConsoleModifiers.Alt) return Begun().Use(key);
        Begun().Value = _time.Near(TimeOnly.FromDateTime(UI.Output.Clock.GetLocalNow().DateTime));
        return true;
    }

    private protected override bool Clicked(UiClick click) => Begun().Click(click);

    private protected override bool TryRead(out TimeOnly answer, out string problem)
    {
        answer = Time;
        problem = HasDefault && answer == DefaultValue ? string.Empty : _time.Problem ?? string.Empty;
        return problem.Length == 0;
    }

    private protected override Row Describe(TimeOnly answer, UiTheme theme) => RowKit.Of(_time.Text(answer), theme.AccentStyle.Bold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        if (!DateText.TryTime(line, out TimeOnly time)) return Said("Please type a time like 14:30.");
        Begun().Value = time;
        return null;
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        TimeParts time = Begun();
        time.Owner = this;
        TimePickerStyle look = TimeLook;
        // Large digits, boxes and the wheel are the time itself, so it is not written a second time.
        bool alone = look.Shape is TimePickerShape.Boxes or TimePickerShape.Wheel or TimePickerShape.Big;
        return With(theme,
            field: alone ? null : room => time.Line(theme, active, look.Tone, room), fieldRoom: 9, openRows: 9,
            body: look.Shape == TimePickerShape.Line ? null : (room, rows) => Below(room, space => time.Picture(look, theme, active, space, rows)) ?? (alone ? Below(room, space => [time.Line(theme, active, look.Tone, space)])! : []),
            keys: room => PromptLook.Keys(room, string.Empty, theme, ("↑↓", "change"), ("←→", "next part"), ("Enter", "take"), ("0-9", "type"), ("n", "now")));
    }
}
