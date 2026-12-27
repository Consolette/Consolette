namespace Consolette;

/// <summary>Built-in table looks. Every one follows the active theme.</summary>
public static class TableStyles
{
    /// <summary>The default: an accent header over a thin line, no frame.</summary>
    public static TableStyle Airy { get; } = TableStyle.Standard;

    /// <summary>Thin lines, round corners.</summary>
    public static TableStyle Rounded { get; } = new() { Outer = LineKind.Light, Round = true, ColumnLines = true };

    /// <summary>Round corners, every second row filled.</summary>
    public static TableStyle RoundedZebra { get; } = Rounded with { Zebra = true };

    /// <summary>Round corners, lines between all rows, header on a band.</summary>
    public static TableStyle RoundedLines { get; } = Rounded with { RowLines = true, HeaderBand = true };

    /// <summary>Round corners and an accent bar at the left, without column lines.</summary>
    public static TableStyle RoundedAccent { get; } = new() { Outer = LineKind.Light, Round = true, AccentBar = true };

    /// <summary>Round corners without column lines.</summary>
    public static TableStyle CompactRounded { get; } = new() { Outer = LineKind.Light, Round = true };

    /// <summary>The header is filled with the accent color, every second row with the card color.</summary>
    public static TableStyle Filled { get; } = new() { Head = LineKind.None, HeaderFill = true, Zebra = true };

    /// <summary>A round frame with a header that is filled with the accent color.</summary>
    public static TableStyle Solid { get; } = Rounded with { HeaderFill = true };

    /// <summary>Frame and header flow through the gradient of the theme.</summary>
    public static TableStyle Gradient { get; } = Rounded with { Gradient = true };

    /// <summary>A thick frame in the gradient of the theme, every second row filled.</summary>
    public static TableStyle Neon { get; } = new() { Outer = LineKind.Heavy, Head = LineKind.Heavy, Gradient = true, Zebra = true };

    /// <summary>Thin lines, square corners.</summary>
    public static TableStyle Square { get; } = new() { Outer = LineKind.Light, ColumnLines = true };

    /// <summary>Lines around every cell.</summary>
    public static TableStyle Grid { get; } = Square with { RowLines = true };

    /// <summary>Thick lines.</summary>
    public static TableStyle Heavy { get; } = new() { Outer = LineKind.Heavy, Inner = LineKind.Heavy, Head = LineKind.Heavy, ColumnLines = true };

    /// <summary>Thick lines, header on a band, every second row filled.</summary>
    public static TableStyle HeavyBand { get; } = Heavy with { HeaderBand = true, Zebra = true };

    /// <summary>Thin lines with a thick one under the header.</summary>
    public static TableStyle HeavyHead { get; } = Square with { Head = LineKind.Heavy };

    /// <summary>A thick frame with thin lines inside.</summary>
    public static TableStyle HeavyEdge { get; } = Square with { Outer = LineKind.Heavy };

    /// <summary>Double lines.</summary>
    public static TableStyle Double { get; } = new() { Outer = LineKind.Double, Inner = LineKind.Double, Head = LineKind.Double, ColumnLines = true };

    /// <summary>Double lines, header on a band.</summary>
    public static TableStyle DoubleBand { get; } = Double with { HeaderBand = true };

    /// <summary>Thin lines with a double one under the header.</summary>
    public static TableStyle DoubleHead { get; } = Square with { Head = LineKind.Double };

    /// <summary>A double frame with thin lines inside.</summary>
    public static TableStyle DoubleEdge { get; } = Square with { Outer = LineKind.Double };

    /// <summary>Dashed lines, round corners.</summary>
    public static TableStyle Dashed { get; } = new()
    {
        Outer = LineKind.Dashed,
        Inner = LineKind.Dashed,
        Head = LineKind.Dashed,
        Round = true,
        ColumnLines = true,
    };

    /// <summary>Dotted lines between all rows, no frame.</summary>
    public static TableStyle Dotted { get; } = new() { Inner = LineKind.Dotted, RowLines = true };

    /// <summary>Only the lines inside: between the columns and under the header.</summary>
    public static TableStyle Minimal { get; } = new() { ColumnLines = true };

    /// <summary>Horizontal lines only, one for every row.</summary>
    public static TableStyle Lines { get; } = new() { Outer = LineKind.Light, Sides = false, RowLines = true };

    /// <summary>Like a table in a book: thick lines above and below, a thin one under the header.</summary>
    public static TableStyle Book { get; } = new() { Outer = LineKind.Heavy, Sides = false, HeaderTone = Tone.Default };

    /// <summary>The header on a band, rows without lines.</summary>
    public static TableStyle HeaderBand { get; } = new() { HeaderBand = true };

    /// <summary>Every second row filled, no frame.</summary>
    public static TableStyle Zebra { get; } = new() { Zebra = true };

    /// <summary>An accent bar in front of every row.</summary>
    public static TableStyle AccentBar { get; } = new() { AccentBar = true };

    /// <summary>Header and rows, no lines at all.</summary>
    public static TableStyle Borderless { get; } = new() { Head = LineKind.None };

    /// <summary>As narrow as possible, with a quiet header.</summary>
    public static TableStyle Compact { get; } = new() { Compact = true, HeaderTone = Tone.Muted };

    /// <summary>An empty row between rows.</summary>
    public static TableStyle Spacious { get; } = new() { Spacious = true };

    /// <summary>Every row is a card of its own.</summary>
    public static TableStyle Cards { get; } = new() { Cards = true, Round = true };

    /// <summary>Cards, every second one filled.</summary>
    public static TableStyle CardsZebra { get; } = Cards with { Zebra = true };

    /// <summary>A thick frame, header on a band and a strong line above the totals.</summary>
    public static TableStyle Report { get; } = new() { Outer = LineKind.Heavy, Head = LineKind.Heavy, HeaderBand = true, ReportTotals = true };

    /// <summary>A round frame with bands and a strong line above the totals.</summary>
    public static TableStyle ReportRounded { get; } = Rounded with { ReportTotals = true, Zebra = true, HeaderBand = true };

    /// <summary>A Markdown table, ready to paste into a document.</summary>
    public static TableStyle Markdown { get; } = new() { Markdown = true, ColumnLines = true };

    /// <summary>ASCII characters only, with lines between the columns.</summary>
    public static TableStyle Ascii { get; } = Square with { Ascii = true };

    /// <summary>ASCII characters only, without lines between the columns.</summary>
    public static TableStyle AsciiCompact { get; } = new() { Outer = LineKind.Light, Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<TableStyle> All { get; } =
    [
        Airy, Rounded, RoundedZebra, RoundedLines, RoundedAccent, CompactRounded, Filled, Solid, Gradient, Neon,
        Square, Grid, Heavy, HeavyBand, HeavyHead, HeavyEdge, Double, DoubleBand, DoubleHead, DoubleEdge,
        Dashed, Dotted, Minimal, Lines, Book, HeaderBand, Zebra, AccentBar, Borderless, Compact, Spacious,
        Cards, CardsZebra, Report, ReportRounded, Markdown, Ascii, AsciiCompact,
    ];
}
