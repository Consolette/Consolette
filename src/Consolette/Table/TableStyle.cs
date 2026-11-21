using Consolette.Style;

namespace Consolette;

/// <summary>
/// The visual language of a <see cref="Table"/>: which frame to draw, whether
/// rows alternate, how the header is presented, and which colors to use.
/// Immutable — make your own variant with a <c>with</c> expression:
/// <c>TableStyles.Rounded with { RowLines = true, Zebra = true }</c>.
/// Colors left null come from the active theme, so presets work everywhere.
/// </summary>
public sealed record TableStyle
{
    /// <summary>Frame family: none, plain, rounded, heavy, double, ascii.</summary>
    public TableFrame Frame { get; init; } = TableFrame.Airy;

    /// <summary>Draw a line between data rows.</summary>
    public bool RowLines { get; init; }

    /// <summary>Alternate row background for scanability.</summary>
    public bool Zebra { get; init; }

    /// <summary>Render the header as a filled band (reverse video).</summary>
    public bool HeaderBand { get; init; }

    /// <summary>Draw an accent bar on the left edge of every row.</summary>
    public bool AccentBar { get; init; }

    /// <summary>Single-line rows with no padding: maximum rows per screen.</summary>
    public bool Compact { get; init; }

    /// <summary>Extra space above and below each row (the airy default).</summary>
    public bool Spacious { get; init; }

    /// <summary>Render each row as its own card (frame per row).</summary>
    public bool Cards { get; init; }

    /// <summary>Render a totals footer with a strong rule above it.</summary>
    public bool ReportTotals { get; init; }

    /// <summary>Markdown-style table: header, | separator, no frame.</summary>
    public bool Markdown { get; init; }

    /// <summary>Force the ASCII glyph set regardless of the theme.</summary>
    public bool Ascii { get; init; }

    /// <summary>Draw the line under the header of an open (unframed) table.</summary>
    public bool HeaderRule { get; init; } = true;

    /// <summary>Draw vertical lines between columns (requires a frame).</summary>
    public bool ColumnLines { get; init; }

    /// <summary>Explicit frame color; null = theme muted color.</summary>
    public UiColor? FrameColor { get; init; }

    /// <summary>Explicit header color; null = theme accent.</summary>
    public UiColor? HeaderColor { get; init; }

    /// <summary>Explicit accent-bar color; null = theme accent.</summary>
    public UiColor? AccentColor { get; init; }

    /// <summary>Explicit zebra background; null = theme-appropriate dim.</summary>
    public UiColor? ZebraColor { get; init; }
}

/// <summary>Frame families available to <see cref="TableStyle.Frame"/>.</summary>
public enum TableFrame
{
    /// <summary>The airy default: header over a dim rule, no vertical bars.</summary>
    Airy,

    /// <summary>No frame at all.</summary>
    None,

    /// <summary>Light box-drawing frame.</summary>
    Rounded,

    /// <summary>Heavy box-drawing frame.</summary>
    Heavy,

    /// <summary>Double-line frame.</summary>
    Double,

    /// <summary>Classic ASCII frame (+---+).</summary>
    Ascii,
}
