namespace Consolette;

/// <summary>The background of a chip.</summary>
public enum ChipFill
{
    /// <summary>Only the text has a color.</summary>
    None,

    /// <summary>A quiet background in the color of the text.</summary>
    Soft,

    /// <summary>A strong background.</summary>
    Strong,
}

/// <summary>The look of <see cref="Chips"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ChipsStyle
{
    /// <summary>The background.</summary>
    public ChipFill Fill { get; init; }

    /// <summary>A frame around every chip, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>The text in front of every chip.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text behind every chip.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>The text between two chips.</summary>
    public string Between { get; init; } = " ";

    /// <summary>A line below every chip, or null.</summary>
    public char? Under { get; init; }

    /// <summary>The empty rows between two rows of chips.</summary>
    public int Gap { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    internal int Rows => Frame is not null ? 3 : Under is not null ? 2 : 1;
}

/// <summary>Ready-made looks for <see cref="Chips"/>.</summary>
public static class ChipsStyles
{
    /// <summary>Colored text on a quiet background. The default.</summary>
    public static ChipsStyle Soft { get; } = new() { Fill = ChipFill.Soft, Open = "▐", Close = "▌", Gap = 1 };

    /// <summary>Filled with a strong color.</summary>
    public static ChipsStyle Filled { get; } = new() { Fill = ChipFill.Strong, Open = "▐", Close = "▌", Gap = 1 };

    /// <summary>A frame around every chip.</summary>
    public static ChipsStyle Framed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>Like buttons that stand a bit higher than the page.</summary>
    public static ChipsStyle Raised { get; } = new() { Fill = ChipFill.Strong, Open = "█", Close = "█", Under = '▀' };

    /// <summary>A colored line below every word.</summary>
    public static ChipsStyle Underlined { get; } = new() { Under = '▔', Between = "  " };

    /// <summary>Between round brackets.</summary>
    public static ChipsStyle Round { get; } = new() { Open = "❨ ", Close = " ❩" };

    /// <summary>A number sign in front, like topics on the web.</summary>
    public static ChipsStyle Hash { get; } = new() { Open = "#", Between = "  " };

    /// <summary>Only words, with a dot between two of them.</summary>
    public static ChipsStyle Quiet { get; } = new() { Between = " · " };

    /// <summary>ASCII characters only.</summary>
    public static ChipsStyle Ascii { get; } = new() { Open = "[", Close = "]", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ChipsStyle> All { get; } = [Soft, Filled, Framed, Raised, Underlined, Round, Hash, Quiet, Ascii];
}
