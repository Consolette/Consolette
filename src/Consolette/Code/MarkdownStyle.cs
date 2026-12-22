using System.Globalization;

namespace Consolette;

/// <summary>The look of a <see cref="Markdown"/> text. Make your own with a <c>with</c> expression.</summary>
public sealed record MarkdownStyle
{
    /// <summary>How the headings look.</summary>
    public MarkdownHeading Heading { get; init; } = MarkdownHeading.Underlined;

    /// <summary>The headings have numbers: 1, 1.1, 1.2.</summary>
    public bool Numbered { get; init; }

    /// <summary>The text stands a bit to the right of the headings.</summary>
    public bool Indented { get; init; }

    /// <summary>The look of code.</summary>
    public CodeStyle Code { get; init; } = CodeStyles.Bar;

    /// <summary>The look of tables.</summary>
    public TableStyle Table { get; init; } = TableStyles.Rounded;

    /// <summary>The look of notes, tips and warnings.</summary>
    public CalloutStyle Callout { get; init; } = CalloutStyles.Bar;

    /// <summary>The look of flow charts: a block of code with the name "mermaid".</summary>
    public FlowChartStyle Flow { get; init; } = FlowChartStyles.Rounded;

    /// <summary>One sign for every level of a list.</summary>
    public string Bullets { get; init; } = "•◦▸";

    /// <summary>The sign on the left side of a quote.</summary>
    public char QuoteBar { get; init; } = '│';

    /// <summary>The character of lines between two parts.</summary>
    public char Line { get; init; } = '─';

    /// <summary>A frame around the text, with the first heading as its title, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Markdown"/> text.</summary>
public static class MarkdownStyles
{
    /// <summary>Lines below the headings, like a web page. The default.</summary>
    public static MarkdownStyle Page { get; } = new();

    /// <summary>Few lines, much room.</summary>
    public static MarkdownStyle Quiet { get; } = new()
    {
        Heading = MarkdownHeading.Bold,
        Indented = true,
        Code = CodeStyles.Plain,
        Table = TableStyles.Airy,
        Callout = CalloutStyles.Quiet,
        Bullets = "·",
        Line = '·',
    };

    /// <summary>Headings on a filled background.</summary>
    public static MarkdownStyle Banner { get; } = new() { Heading = MarkdownHeading.Filled, Code = CodeStyles.Filled, Table = TableStyles.Filled, Callout = CalloutStyles.HeavyBar, QuoteBar = '▌' };

    /// <summary>A title in the middle and quiet tables, like a book.</summary>
    public static MarkdownStyle Book { get; } = new() { Heading = MarkdownHeading.Centered, Code = CodeStyles.Lines, Table = TableStyles.Book, Callout = CalloutStyles.Lines, Bullets = "–·" };

    /// <summary>Numbers in front of the headings.</summary>
    public static MarkdownStyle Numbered { get; } = new() { Heading = MarkdownHeading.Bold, Numbered = true, Code = CodeStyles.Numbered, Table = TableStyles.Square, Callout = CalloutStyles.Box };

    /// <summary>The signs of the source stay in front of the headings.</summary>
    public static MarkdownStyle Source { get; } = new() { Heading = MarkdownHeading.Signs, Code = CodeStyles.Plain, Table = TableStyles.Markdown, Bullets = "-", QuoteBar = '>' };

    /// <summary>Headings in the colors of the gradient.</summary>
    public static MarkdownStyle Gradient { get; } = new() { Heading = MarkdownHeading.Gradient, Code = CodeStyles.Editor, Table = TableStyles.Gradient, Callout = CalloutStyles.Box, Bullets = "◆◇▸", QuoteBar = '┃', Line = '━' };

    /// <summary>A rounded frame with the first heading as its title.</summary>
    public static MarkdownStyle Pane { get; } = new() { Heading = MarkdownHeading.Bold, Frame = PaneStyles.Rounded };

    /// <summary>ASCII characters only.</summary>
    public static MarkdownStyle Ascii { get; } = new() { Bullets = "*-+", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<MarkdownStyle> All { get; } = [Page, Quiet, Banner, Book, Numbered, Source, Gradient, Pane, Ascii];
}
