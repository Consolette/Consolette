namespace Consolette;

/// <summary>Line-drawing glyphs used by frames, trees and charts.</summary>
public sealed record ThemeGlyphs
{
    /// <summary>A line from left to right.</summary>
    public required string Horizontal { get; init; }

    /// <summary>A line from top to bottom.</summary>
    public required string Vertical { get; init; }

    /// <summary>The upper left corner.</summary>
    public required string TopLeft { get; init; }

    /// <summary>The upper right corner.</summary>
    public required string TopRight { get; init; }

    /// <summary>The lower left corner.</summary>
    public required string BottomLeft { get; init; }

    /// <summary>The lower right corner.</summary>
    public required string BottomRight { get; init; }

    /// <summary>The left edge where a line goes to the right.</summary>
    public required string TeeRight { get; init; }

    /// <summary>The right edge where a line comes from the left.</summary>
    public required string TeeLeft { get; init; }

    /// <summary>The upper edge where a line goes down.</summary>
    public required string TeeTop { get; init; }

    /// <summary>The lower edge where a line comes from above.</summary>
    public required string TeeBottom { get; init; }

    /// <summary>A branch with others below it.</summary>
    public required string TreeBranch { get; init; }

    /// <summary>The last branch.</summary>
    public required string TreeEnd { get; init; }

    /// <summary>The line beside branches that go on below.</summary>
    public required string TreeLine { get; init; }

    /// <summary>A box that is not chosen.</summary>
    public required string CheckBoxEmpty { get; init; }

    /// <summary>A box that is chosen.</summary>
    public required string CheckBoxChecked { get; init; }

    /// <summary>A circle that is not chosen.</summary>
    public required string RadioEmpty { get; init; }

    /// <summary>The circle that is chosen.</summary>
    public required string RadioSelected { get; init; }

    /// <summary>Plain ASCII fallback: works on every terminal and font.</summary>
    public static ThemeGlyphs Ascii { get; } = new()
    {
        Horizontal = "-",
        Vertical = "|",
        TopLeft = "+",
        TopRight = "+",
        BottomLeft = "+",
        BottomRight = "+",
        TeeRight = "+",
        TeeLeft = "+",
        TeeTop = "+",
        TeeBottom = "+",
        TreeBranch = "+",
        TreeEnd = "-",
        TreeLine = "|",
        CheckBoxEmpty = "[ ]",
        CheckBoxChecked = "[x]",
        RadioEmpty = "( )",
        RadioSelected = "(*)",
    };

    /// <summary>Rounded Unicode box drawing (default).</summary>
    public static ThemeGlyphs Unicode { get; } = new()
    {
        Horizontal = "─",
        Vertical = "│",
        TopLeft = "╭",
        TopRight = "╮",
        BottomLeft = "╰",
        BottomRight = "╯",
        TeeRight = "├",
        TeeLeft = "┤",
        TeeTop = "┬",
        TeeBottom = "┴",
        TreeBranch = "├",
        TreeEnd = "└",
        TreeLine = "│",
        CheckBoxEmpty = "☐",
        CheckBoxChecked = "☑",
        RadioEmpty = "◯",
        RadioSelected = "◉",
    };
}
