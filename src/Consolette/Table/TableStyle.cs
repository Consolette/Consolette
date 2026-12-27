namespace Consolette;

/// <summary>
/// The look of a <see cref="Table"/>: which lines it has, how they look, and what is filled with color.
/// Take a preset from <see cref="TableStyles"/> or change one with <c>with</c>:
/// <c>TableStyles.Rounded with { RowLines = true, Zebra = true }</c>. Lines of any kind can be mixed, the
/// corners always fit. Colors that are null come from the active theme.
/// </summary>
public sealed record TableStyle
{
    /// <summary>The style that a table has at the start. It is not in <see cref="TableStyles"/>, so a program that shows one table does not make all of them.</summary>
    internal static readonly TableStyle Standard = new();

    /// <summary>The frame around the table.</summary>
    public LineKind Outer { get; init; }

    /// <summary>The lines between columns and rows, when they are switched on.</summary>
    public LineKind Inner { get; init; } = LineKind.Light;

    /// <summary>The line under the header and above the footer.</summary>
    public LineKind Head { get; init; } = LineKind.Light;

    /// <summary>Lines between the columns.</summary>
    public bool ColumnLines { get; init; }

    /// <summary>Lines between the rows.</summary>
    public bool RowLines { get; init; }

    /// <summary>Round corners.</summary>
    public bool Round { get; init; }

    /// <summary>False: the frame has only a line above and below, no sides.</summary>
    public bool Sides { get; init; } = true;

    /// <summary>Every second row has the card color of the theme.</summary>
    public bool Zebra { get; init; }

    /// <summary>The header stands on the card color of the theme.</summary>
    public bool HeaderBand { get; init; }

    /// <summary>The header stands on the accent color.</summary>
    public bool HeaderFill { get; init; }

    /// <summary>An accent bar in front of every row.</summary>
    public bool AccentBar { get; init; }

    /// <summary>One space between columns instead of two.</summary>
    public bool Compact { get; init; }

    /// <summary>An empty row between rows.</summary>
    public bool Spacious { get; init; }

    /// <summary>Every row is a card of its own.</summary>
    public bool Cards { get; init; }

    /// <summary>A strong line above the footer, and the footer in the accent color.</summary>
    public bool ReportTotals { get; init; }

    /// <summary>A Markdown table, ready to paste into a document.</summary>
    public bool Markdown { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    /// <summary>Frame and header flow through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>The color of the header text.</summary>
    public Tone HeaderTone { get; init; } = Tone.Accent;

    /// <summary>The color of the lines; null = the line color of the theme.</summary>
    public UiColor? FrameColor { get; init; }

    /// <summary>The color of the header; null = <see cref="HeaderTone"/>.</summary>
    public UiColor? HeaderColor { get; init; }

    /// <summary>The color of the accent bar; null = the accent of the theme.</summary>
    public UiColor? AccentColor { get; init; }

    /// <summary>The background of every second row; null = the card color of the theme.</summary>
    public UiColor? ZebraColor { get; init; }
}
