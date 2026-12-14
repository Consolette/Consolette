namespace Consolette;

/// <summary>How the value of a <see cref="Slider"/> is shown.</summary>
public enum SliderShape
{
    /// <summary>A line with a knob.</summary>
    Line,

    /// <summary>A bar like the one of a <see cref="ProgressBar"/>.</summary>
    Bar,

    /// <summary>Steps that get higher, like the volume of a phone.</summary>
    Ramp,

    /// <summary>A line with a knob above a scale with numbers.</summary>
    Scale,

    /// <summary>The value stands above the knob and moves with it.</summary>
    Tag,

    /// <summary>A dial or a bar, drawn by a <see cref="Gauge"/>.</summary>
    Gauge,
}

/// <summary>The look of a <see cref="Slider"/>. Presets are in <see cref="SliderStyles"/>.</summary>
public sealed record SliderStyle
{
    /// <summary>How the value is shown.</summary>
    public SliderShape Shape { get; init; }

    /// <summary>The line up to the knob.</summary>
    public char Fill { get; init; } = '━';

    /// <summary>The line behind the knob.</summary>
    public char Rest { get; init; } = '─';

    /// <summary>The knob that the keys move.</summary>
    public char Knob { get; init; } = '●';

    /// <summary>The look of the bar, for <see cref="SliderShape.Bar"/>.</summary>
    public ProgressBarStyle Bar { get; init; } = ProgressBarStyles.Smooth;

    /// <summary>The look of the dial, for <see cref="SliderShape.Gauge"/>.</summary>
    public GaugeStyle Gauge { get; init; } = GaugeStyles.Arc;

    /// <summary>Without zones the color flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>The color of the filled part.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The largest number of columns of the line or the bar.</summary>
    public int Longest { get; init; } = 40;

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for sliders.</summary>
public static class SliderStyles
{
    /// <summary>A line with a knob. The default.</summary>
    public static SliderStyle Line { get; } = new();

    /// <summary>A solid bar with the value on it.</summary>
    public static SliderStyle Solid { get; } = new() { Shape = SliderShape.Gauge, Gauge = GaugeStyles.Solid with { Open = "▕", Close = "▏" } };

    /// <summary>A bar whose color flows through the gradient of the theme.</summary>
    public static SliderStyle Gradient { get; } = new() { Shape = SliderShape.Bar, Bar = ProgressBarStyles.Gradient };

    /// <summary>Slanted segments.</summary>
    public static SliderStyle Segments { get; } = new() { Shape = SliderShape.Bar, Bar = ProgressBarStyles.Segments };

    /// <summary>Steps that get higher, like the volume of a phone.</summary>
    public static SliderStyle Ramp { get; } = new() { Shape = SliderShape.Ramp, Gradient = true, Longest = 21 };

    /// <summary>A scale with numbers below the line.</summary>
    public static SliderStyle Scale { get; } = new() { Shape = SliderShape.Scale };

    /// <summary>The value stands above the knob and moves with it.</summary>
    public static SliderStyle Tag { get; } = new() { Shape = SliderShape.Tag, Knob = '◆' };

    /// <summary>A half circle that fills up.</summary>
    public static SliderStyle Dial { get; } = new() { Shape = SliderShape.Gauge, Gauge = GaugeStyles.Arc };

    /// <summary>A half circle with a needle, like in a car.</summary>
    public static SliderStyle Needle { get; } = new() { Shape = SliderShape.Gauge, Gauge = GaugeStyles.Needle };

    /// <summary>The line stands in a frame, the question in its border.</summary>
    public static SliderStyle Boxed { get; } = new() { Knob = '◉', Gradient = true, Question = PromptStyles.Boxed, Longest = 50 };

    /// <summary>ASCII characters only.</summary>
    public static SliderStyle Ascii { get; } = new() { Fill = '=', Rest = '-', Knob = 'O', Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SliderStyle> All { get; } = [Line, Solid, Gradient, Segments, Ramp, Scale, Tag, Dial, Needle, Boxed, Ascii];
}
