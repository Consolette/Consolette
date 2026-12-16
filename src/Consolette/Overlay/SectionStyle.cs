namespace Consolette;

/// <summary>How a <see cref="Section"/> is drawn.</summary>
public enum SectionShape
{
    /// <summary>A sign and the title. The content is moved in a little.</summary>
    Plain,

    /// <summary>A line goes from the title to the right side.</summary>
    Line,

    /// <summary>A line at the left side of the content.</summary>
    Rail,

    /// <summary>The title is a row with a quiet background, the sign stands at its end.</summary>
    Band,

    /// <summary>A frame. Several sections share its lines.</summary>
    Card,
}

/// <summary>The look of a <see cref="Section"/> and an <see cref="Accordion"/>. Presets are in <see cref="SectionStyles"/>.</summary>
public sealed record SectionStyle
{
    /// <summary>How it is drawn.</summary>
    public SectionShape Shape { get; init; }

    /// <summary>The sign of a closed section.</summary>
    public string Closed { get; init; } = "▸";

    /// <summary>The sign of an open section.</summary>
    public string Opened { get; init; } = "▾";

    /// <summary>The color of the signs, and of the title that the user is on.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Section"/> and an <see cref="Accordion"/>.</summary>
public static class SectionStyles
{
    /// <summary>A small arrow before the title. The default.</summary>
    public static SectionStyle Arrow { get; } = new();

    /// <summary>A line goes from the title to the right side.</summary>
    public static SectionStyle Line { get; } = new() { Shape = SectionShape.Line };

    /// <summary>A line at the left side of the content.</summary>
    public static SectionStyle Rail { get; } = new() { Shape = SectionShape.Rail, Closed = "◇", Opened = "◆" };

    /// <summary>The title is a row with a quiet background.</summary>
    public static SectionStyle Band { get; } = new() { Shape = SectionShape.Band, Closed = "▾", Opened = "▴" };

    /// <summary>A frame. Several sections share its lines.</summary>
    public static SectionStyle Card { get; } = new() { Shape = SectionShape.Card };

    /// <summary>Plus and minus, like in a tree.</summary>
    public static SectionStyle Plus { get; } = new() { Shape = SectionShape.Rail, Closed = "⊞", Opened = "⊟" };

    /// <summary>ASCII characters only.</summary>
    public static SectionStyle Ascii { get; } = new() { Closed = "[+]", Opened = "[-]", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SectionStyle> All { get; } = [Arrow, Line, Rail, Band, Card, Plus, Ascii];
}
