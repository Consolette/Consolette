namespace Consolette;

/// <summary>The form of a <see cref="TimeCounter"/>.</summary>
public enum TimeCounterShape
{
    /// <summary>One line: a sign, the text and the time.</summary>
    Text,

    /// <summary>A bar in one row. It empties in a countdown, else it fills once in a minute.</summary>
    Bar,

    /// <summary>Very large digits.</summary>
    Digits,

    /// <summary>A ring around the time, like the bar.</summary>
    Ring,

    /// <summary>A box for the hours, the minutes and the seconds.</summary>
    Boxes,

    /// <summary>A frame with the time and a bar.</summary>
    Card,

    /// <summary>A label on a filled background.</summary>
    Pill,
}

/// <summary>The look of a <see cref="TimeCounter"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record TimeCounterStyle
{
    /// <summary>The form.</summary>
    public TimeCounterShape Shape { get; init; }

    /// <summary>The sign that moves before the text while it runs. Null: a sign that stands still.</summary>
    public SpinnerStyle? Spinner { get; init; } = SpinnerStyles.Dots;

    /// <summary>How large digits are drawn.</summary>
    public BannerStyle Letters { get; init; } = BannerStyles.Half;

    /// <summary>The frame of a card and of the boxes.</summary>
    public PaneStyle Frame { get; init; } = PaneStyles.Rounded;

    /// <summary>The character of the filled part of a bar.</summary>
    public char Full { get; init; } = '━';

    /// <summary>The character of the rest of a bar.</summary>
    public char Empty { get; init; } = '─';

    /// <summary>The text before the bar.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text behind the bar.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="TimeCounter"/>.</summary>
public static class TimeCounterStyles
{
    /// <summary>One line: a moving sign, the text and the time. The default.</summary>
    public static TimeCounterStyle Text { get; } = new();

    /// <summary>A thin bar between the text and the time.</summary>
    public static TimeCounterStyle Bar { get; } = new() { Shape = TimeCounterShape.Bar };

    /// <summary>Very large digits, to read from far away.</summary>
    public static TimeCounterStyle Digits { get; } = new() { Shape = TimeCounterShape.Digits };

    /// <summary>Large digits of small dots, with the gradient of the theme.</summary>
    public static TimeCounterStyle Dots { get; } = new() { Shape = TimeCounterShape.Digits, Letters = BannerStyles.Braille with { Gradient = true } };

    /// <summary>A ring around the time.</summary>
    public static TimeCounterStyle Ring { get; } = new() { Shape = TimeCounterShape.Ring };

    /// <summary>A box for the hours, the minutes and the seconds.</summary>
    public static TimeCounterStyle Boxes { get; } = new() { Shape = TimeCounterShape.Boxes };

    /// <summary>A frame with the text as its title.</summary>
    public static TimeCounterStyle Card { get; } = new() { Shape = TimeCounterShape.Card };

    /// <summary>A label with the time on a filled background.</summary>
    public static TimeCounterStyle Pill { get; } = new() { Shape = TimeCounterShape.Pill };

    /// <summary>ASCII characters only.</summary>
    public static TimeCounterStyle Ascii { get; } = new() { Shape = TimeCounterShape.Bar, Spinner = SpinnerStyles.Line, Full = '#', Empty = '-', Open = "[", Close = "]", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<TimeCounterStyle> All { get; } = [Text, Bar, Digits, Dots, Ring, Boxes, Card, Pill, Ascii];
}
