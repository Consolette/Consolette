namespace Consolette;

/// <summary>
/// A switch for a setting: <c>bool dark = new Toggle("Dark mode").Default(true).Ask();</c>. Space turns it, the left arrow
/// turns it off and the right arrow on. The short way is <c>UI.Toggle("Dark mode")</c>. For a question that needs a clear
/// yes or no there is <see cref="Confirm"/>, and for many switches there is <see cref="Toggles"/>.
/// </summary>
public sealed partial class Toggle : Prompt<Toggle, bool>
{
    private ToggleStyle? _look;
    private string? _ownOn, _ownOff;
    private bool _value;

    /// <summary>Creates the question.</summary>
    public Toggle(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public Toggle(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Sets the words for on and off: <c>.Words("dark", "light")</c>.</summary>
    public Toggle Words(StyledLine on, StyledLine off)
    {
        _ownOn = on.Or(string.Empty) is { Length: > 0 } yes ? yes : null;
        _ownOff = off.Or(string.Empty) is { Length: > 0 } no ? no : null;
        return this;
    }

    private string _on => _ownOn ?? Said("on");

    private string _off => _ownOff ?? Said("off");

    /// <summary>Applies a preset from <see cref="ToggleStyles"/>.</summary>
    public Toggle Style(ToggleStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>True when the switch is on now.</summary>
    public bool IsOn => _value;

    private ToggleStyle SwitchLook => _look ?? ToggleStyles.Line;

    private protected override PromptStyle OwnLook => SwitchLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => SwitchLook.Ascii || base.IsAscii;

    private protected override string Aside => string.Empty;

    private protected override void DefaultChanged(bool value) => _value = value;

    private protected override void Clear() => _value = HasDefault && DefaultValue;

    private protected override PasteUse Paste => PasteUse.Line;

    private protected override (string Key, string What)[] ChangesWith => [("Space", "switch")];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: return Set(false);
            case ConsoleKey.RightArrow: return Set(true);
            case ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.Tab when !InForm: return Set(!_value);
        }

        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        return key.KeyChar switch
        {
            ' ' => Set(!_value),
            'y' or 'Y' or '1' => Set(true),
            'n' or 'N' or '0' => Set(false),
            var c => Letter(c) is { } on && Set(on),
        };
    }

    private protected override bool Clicked(UiClick click) => click.Item == 0 && Set(!_value);

    private protected override int WheelSteps => 0;

    private bool Set(bool on)
    {
        _value = on;
        return true;
    }

    /// <summary>The first letter of a word, when the words start with different letters: d for "dark", l for "light".</summary>
    private bool? Letter(char typed)
    {
        (char on, char off, typed) = (char.ToUpperInvariant(_on[0]), char.ToUpperInvariant(_off[0]), char.ToUpperInvariant(typed));
        return on == off ? null : typed == on ? true : typed == off ? false : null;
    }

    private protected override bool TryRead(out bool answer, out string problem)
    {
        (answer, problem) = (_value, string.Empty);
        return true;
    }

    private protected override Row Describe(bool answer, UiTheme theme) =>
        RowKit.Of(answer ? _on : _off, answer ? SwitchLook.Tone.Style(theme).Bold(false) : theme.MutedStyle);

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0 && HasDefault) return null;
        if (ToggleText.Read(line, _on, _off) is not { } on) return Said($"Please write {_on} or {_off}.");
        _value = on;
        return null;
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Row picture = Clickable(ToggleText.Picture(SwitchLook, _value, _on, _off, theme));
        return With(theme, field: room => picture.Columns() <= room ? [.. picture] : Clickable(ToggleText.Word(SwitchLook, _value, _on, _off, theme, room)), fieldRoom: picture.Columns(),
            keys: room => PromptLook.Keys(room, string.Empty, theme, ("Space", "switch"), ("Enter", "take")));

        Row Clickable(Row row) => UiScreen.TakesClicks(this) ? ClickMap.Mark(row, this, 0) : row;
    }
}

/// <summary>What <see cref="Toggle"/> and <see cref="Toggles"/> share.</summary>
internal static class ToggleText
{
    public static Row Picture(ToggleStyle look, bool on, string onWord, string offWord, UiTheme theme)
    {
        UiStyle color = (on ? look.Tone : look.OffTone).Style(theme).Bold(false);
        if (look.Buttons)
        {
            return PromptLook.Button(offWord, !on, theme, look.OffTone).Put(PromptLook.Button(onWord, on, theme, look.Tone));
        }

        string sign = on ? look.On : look.Off;
        Row row = look.Filled ? RowKit.Of("▐", color).Put(sign, RowKit.Filled(color.Foreground).Bold()).Put("▌", color) : RowKit.Of(sign, color.Bold(on));
        if (!look.Words) return row;
        // Both words get the same room, so nothing moves.
        int wide = Math.Max(CharacterWidth.Width(onWord), CharacterWidth.Width(offWord));
        return row.Put("  ", default).Put(new Row().Put(on ? onWord : offWord, on ? color : theme.MutedStyle).Pad(wide));
    }

    public static Row Word(ToggleStyle look, bool on, string onWord, string offWord, UiTheme theme, int room) =>
        RowKit.Of(RowKit.Shorten(on ? onWord : offWord, room), (on ? look.Tone : look.OffTone).Style(theme).Bold(false));

    /// <summary>on, yes, true and 1, or the word of the program.</summary>
    public static bool? Read(string text, string on, string off) =>
        string.Equals(text, on, StringComparison.OrdinalIgnoreCase) ? true
        : string.Equals(text, off, StringComparison.OrdinalIgnoreCase) ? false
        : text.ToUpperInvariant() switch { "ON" => true, "OFF" => false, _ => Answers.YesOrNo(text) };
}
