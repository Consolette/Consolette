namespace Consolette;

/// <summary>The look of a <see cref="ColorPicker"/>. Presets are in <see cref="ColorPickerStyles"/>.</summary>
public sealed record ColorPickerStyle
{
    /// <summary>The character that a color is painted with.</summary>
    public char Sign { get; init; } = '█';

    /// <summary>The columns of one color.</summary>
    public int Wide { get; init; } = 2;

    /// <summary>The rows of one color.</summary>
    public int High { get; init; } = 1;

    /// <summary>The empty columns between two colors.</summary>
    public int Gap { get; init; } = 1;

    /// <summary>The names stand on the colors.</summary>
    public bool Names { get; init; }

    /// <summary>One row for every color, with its name and its number.</summary>
    public bool List { get; init; }

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a color picker.</summary>
public static class ColorPickerStyles
{
    /// <summary>Small blocks with a space between them. The default.</summary>
    public static ColorPickerStyle Blocks { get; } = new();

    /// <summary>Round dots, like paint.</summary>
    public static ColorPickerStyle Dots { get; } = new() { Sign = '●', Wide = 1, Gap = 2 };

    /// <summary>Large tiles in two rows.</summary>
    public static ColorPickerStyle Tiles { get; } = new() { Wide = 5, High = 2 };

    /// <summary>The names stand on the colors.</summary>
    public static ColorPickerStyle Chips { get; } = new() { Names = true };

    /// <summary>One row for every color, with its name and its number.</summary>
    public static ColorPickerStyle List { get; } = new() { List = true, Wide = 4 };

    /// <summary>The colors touch each other.</summary>
    public static ColorPickerStyle Smooth { get; } = new() { Wide = 4, Gap = 0 };

    /// <summary>Lying bars in a frame, the question in its line.</summary>
    public static ColorPickerStyle Boxed { get; } = new() { Sign = '▬', Wide = 3, Question = PromptStyles.Boxed };

    /// <summary>ASCII characters only.</summary>
    public static ColorPickerStyle Ascii { get; } = new() { Sign = '#', Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ColorPickerStyle> All { get; } = [Blocks, Dots, Tiles, Chips, List, Smooth, Boxed, Ascii];
}
