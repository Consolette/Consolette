using Consolette.Style;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// Ready-made table looks. Every preset is a distinct <see cref="TableStyle"/>
/// and renders differently from all the others in the same table. Colors are
/// left null so every preset picks up the active theme automatically; ASCII
/// fallback comes from <see cref="TableStyle.Ascii"/> or <c>Table.WithAscii()</c>.
/// Make your own variant with <c>with</c>: <c>TableStyles.Rounded with { Zebra = true }</c>.
/// </summary>
public static class TableStyles
{
    /// <summary>The airy default: bold accent header over a dim rule, no frame, generous spacing.</summary>
    public static TableStyle Airy { get; } = new() { Spacious = true };

    /// <summary>Bare header and rows with no decoration at all.</summary>
    public static TableStyle Borderless { get; } = new() { Frame = TableFrame.None, Spacious = false };

    /// <summary>Markdown pipes: header, separator row, pipe-aligned cells. Pastes into docs.</summary>
    public static TableStyle Markdown { get; } = new() { Frame = TableFrame.None, Markdown = true, Spacious = false };

    /// <summary>Light rounded box around the whole table.</summary>
    public static TableStyle Rounded { get; } = new() { Frame = TableFrame.Rounded, ColumnLines = true };

    /// <summary>Rounded box with alternating row backgrounds.</summary>
    public static TableStyle RoundedZebra { get; } = new() { Frame = TableFrame.Rounded, Zebra = true, ColumnLines = true };

    /// <summary>Heavy box: thick border for emphasis.</summary>
    public static TableStyle Heavy { get; } = new() { Frame = TableFrame.Heavy, ColumnLines = true };

    /// <summary>Heavy box with a filled header band and zebra rows.</summary>
    public static TableStyle HeavyBand { get; } = new() { Frame = TableFrame.Heavy, HeaderBand = true, Zebra = true, ColumnLines = true };

    /// <summary>Double-line box: formal, report-like.</summary>
    public static TableStyle Double { get; } = new() { Frame = TableFrame.Double, ColumnLines = true };

    /// <summary>Double-line box with a filled header band.</summary>
    public static TableStyle DoubleBand { get; } = new() { Frame = TableFrame.Double, HeaderBand = true, ColumnLines = true };

    /// <summary>Classic +---+ ASCII frame for terminals without Unicode.</summary>
    public static TableStyle AsciiBox { get; } = new() { Frame = TableFrame.Ascii, Ascii = true };

    /// <summary>Classic +---+ ASCII frame, compact rows.</summary>
    public static TableStyle AsciiCompact { get; } = new() { Frame = TableFrame.Ascii, Ascii = true, Compact = true, Spacious = false };

    /// <summary>Alternating row backgrounds, no frame.</summary>
    public static TableStyle Zebra { get; } = new() { Frame = TableFrame.None, Zebra = true };

    /// <summary>Rounded box, row lines between every row, filled header band.</summary>
    public static TableStyle RoundedLines { get; } = new() { Frame = TableFrame.Rounded, RowLines = true, HeaderBand = true, ColumnLines = true };

    /// <summary>Filled header band only: bold header row, airy rows.</summary>
    public static TableStyle HeaderBand { get; } = new() { Frame = TableFrame.None, HeaderBand = true };

    /// <summary>Accent bar down the left edge of every row.</summary>
    public static TableStyle AccentBar { get; } = new() { Frame = TableFrame.None, AccentBar = true };

    /// <summary>Rounded box with an accent bar.</summary>
    public static TableStyle RoundedAccent { get; } = new() { Frame = TableFrame.Rounded, AccentBar = true };

    /// <summary>Single-line rows, no padding, muted header: maximum data density.</summary>
    public static TableStyle Compact { get; } = new() { Frame = TableFrame.None, Compact = true, Spacious = false, HeaderColor = UiColor.Ansi256(244) };

    /// <summary>Compact rows inside a rounded box.</summary>
    public static TableStyle CompactRounded { get; } = new() { Frame = TableFrame.Rounded, Compact = true, Spacious = false, ColumnLines = true };

    /// <summary>Every row is its own rounded card.</summary>
    public static TableStyle Cards { get; } = new() { Frame = TableFrame.None, Cards = true };

    /// <summary>Card rows with alternating backgrounds.</summary>
    public static TableStyle CardsZebra { get; } = new() { Frame = TableFrame.None, Cards = true, Zebra = true };

    /// <summary>Report look: heavy header, strong totals rule, totals footer.</summary>
    public static TableStyle Report { get; } = new() { Frame = TableFrame.Heavy, HeaderBand = true, ReportTotals = true };

    /// <summary>Report look with rounded corners, heavy header band and zebra rows.</summary>
    public static TableStyle ReportRounded { get; } = new() { Frame = TableFrame.Rounded, ReportTotals = true, Zebra = true, HeaderBand = true, ColumnLines = true };

    /// <summary>The airy default spelled out: generous rows AND row lines, for <c>with</c>-based customization.</summary>
    public static TableStyle Spacious { get; } = new() { Frame = TableFrame.Airy, Spacious = true, RowLines = true };

    /// <summary>Every preset, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<TableStyle> All { get; } =
    [
        Airy, Borderless, Markdown, Rounded, RoundedZebra, Heavy, HeavyBand, Double,
        DoubleBand, AsciiBox, AsciiCompact, Zebra, RoundedLines, HeaderBand, AccentBar,
        RoundedAccent, Compact, CompactRounded, Cards, CardsZebra, Report, ReportRounded, Spacious,
    ];
}