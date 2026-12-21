namespace Consolette;

/// <summary>What the last line of a <see cref="Pager"/> looks like.</summary>
public enum PagerLine
{
    /// <summary>A filled band with the place, the search and the keys.</summary>
    Band,

    /// <summary>A thin line with the place and the keys in it.</summary>
    Rule,

    /// <summary>A line that gets longer the further the user reads.</summary>
    Progress,

    /// <summary>Only the text, for a part of a window. The line is there while the user looks for something.</summary>
    None,
}

/// <summary>
/// The look of a <see cref="Pager"/>. Presets are in <see cref="PagerStyles"/>; make your own with
/// <c>PagerStyles.Framed with { Numbers = true }</c>.
/// </summary>
public sealed record PagerStyle
{
    /// <summary>What the last line looks like.</summary>
    public PagerLine Line { get; init; }

    /// <summary>A frame around the text with the title in its line, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>A number before every line.</summary>
    public bool Numbers { get; init; }

    /// <summary>A thin bar at the right side that shows the visible part.</summary>
    public bool ScrollBar { get; init; }

    /// <summary>The text stands in the middle and is at most so many columns wide, because long lines are hard to read. 0: as wide as the window.</summary>
    public int PageWidth { get; init; }

    /// <summary>The color of the title, the frame and the progress.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Pager"/>.</summary>
public static class PagerStyles
{
    /// <summary>The text, a scroll bar and a filled band below. The default.</summary>
    public static PagerStyle Band { get; } = new() { ScrollBar = true };

    /// <summary>A thin line above and below, nothing else.</summary>
    public static PagerStyle Lines { get; } = new() { Line = PagerLine.Rule };

    /// <summary>A frame with the title in its line.</summary>
    public static PagerStyle Framed { get; } = new() { Frame = PaneStyles.Rounded, ScrollBar = true };

    /// <summary>A number before every line, for logs and code.</summary>
    public static PagerStyle Numbered { get; } = new() { Numbers = true };

    /// <summary>A narrow page in the middle of the window, for texts to read.</summary>
    public static PagerStyle Page { get; } = new() { PageWidth = 72, Line = PagerLine.Progress };

    /// <summary>A line below the text gets longer the further the user reads.</summary>
    public static PagerStyle Progress { get; } = new() { Line = PagerLine.Progress };

    /// <summary>A card on the quiet color of the theme.</summary>
    public static PagerStyle Card { get; } = new() { Frame = PaneStyles.Card, Line = PagerLine.Rule, Tone = Tone.Info };

    /// <summary>Only the text and a scroll bar, for a part of a window.</summary>
    public static PagerStyle Bare { get; } = new() { Line = PagerLine.None, ScrollBar = true };

    /// <summary>ASCII characters only.</summary>
    public static PagerStyle Ascii { get; } = new() { Line = PagerLine.Rule, Numbers = true, ScrollBar = true, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<PagerStyle> All { get; } = [Band, Lines, Framed, Numbered, Page, Progress, Card, Bare, Ascii];
}
