using System.Globalization;

namespace Consolette;

/// <summary>The look of a <see cref="Timeline"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record TimelineStyle
{
    /// <summary>The sign of an entry.</summary>
    public char Sign { get; init; } = '●';

    /// <summary>Another sign for the last entry, or null.</summary>
    public char? LastSign { get; init; }

    /// <summary>The line between two signs.</summary>
    public char Line { get; init; } = '│';

    /// <summary>An empty row between two entries.</summary>
    public bool Gap { get; init; } = true;

    /// <summary>The columns of the sign and the space behind it.</summary>
    internal int SignWidth => Quiet ? 0 : Branch ? 3 : 2 + (Wide ? 1 : 0);

    /// <summary>More space between sign and text.</summary>
    public bool Wide { get; init; }

    /// <summary>Every entry is a branch of the line, without a sign.</summary>
    public bool Branch { get; init; }

    /// <summary>One row for every entry, short details stand behind the title.</summary>
    public bool Inline { get; init; }

    /// <summary>The line stands in the middle, the texts left and right of it in turns.</summary>
    public bool Sides { get; init; }

    /// <summary>A frame around every entry, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>From left to right.</summary>
    public bool Horizontal { get; init; }

    /// <summary>Only times and texts, without line and signs.</summary>
    public bool Quiet { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Timeline"/>.</summary>
public static class TimelineStyles
{
    /// <summary>A thin line with a dot for every entry. The default.</summary>
    public static TimelineStyle Line { get; } = new();

    /// <summary>Empty circles on a dotted line. The last one is filled.</summary>
    public static TimelineStyle Hollow { get; } = new() { Sign = '○', LastSign = '●', Line = '┊' };

    /// <summary>Squares on a thick line.</summary>
    public static TimelineStyle Heavy { get; } = new() { Sign = '■', Line = '┃', Wide = true };

    /// <summary>One row for every entry.</summary>
    public static TimelineStyle Compact { get; } = new() { Line = '▎', Inline = true, Gap = false };

    /// <summary>A double line with a branch to every entry.</summary>
    public static TimelineStyle Double { get; } = new() { Line = '║', Branch = true };

    /// <summary>The line in the middle, texts left and right in turns.</summary>
    public static TimelineStyle Sides { get; } = new() { Sides = true };

    /// <summary>Every entry in a frame with its time.</summary>
    public static TimelineStyle Cards { get; } = new() { Frame = PaneStyles.Rounded, Gap = false };

    /// <summary>From left to right, below each other when the window is narrow.</summary>
    public static TimelineStyle Horizontal { get; } = new() { Horizontal = true };

    /// <summary>Only times and texts.</summary>
    public static TimelineStyle Quiet { get; } = new() { Quiet = true, Gap = false };

    /// <summary>ASCII characters only.</summary>
    public static TimelineStyle Ascii { get; } = new() { Sign = '*', Line = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<TimelineStyle> All { get; } = [Line, Hollow, Heavy, Compact, Double, Sides, Cards, Horizontal, Quiet, Ascii];
}
