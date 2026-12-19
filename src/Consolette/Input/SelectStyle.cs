namespace Consolette;

/// <summary>
/// The look of a list to choose from. Presets are in <see cref="SelectStyles"/>; make your own with
/// <c>SelectStyles.Pointer with { Pointer = "→ " }</c>.
/// </summary>
public sealed record SelectStyle
{
    /// <summary>Stands before the item the user is on.</summary>
    public string Pointer { get; init; } = "❯ ";

    /// <summary>Stands before all other items. Shorter ones are filled with blanks.</summary>
    public string Rest { get; init; } = "";

    /// <summary>The item the user is on is a filled row.</summary>
    public bool Filled { get; init; }

    /// <summary>The item the user is on has the quiet selection color of the theme behind it.</summary>
    public bool Soft { get; init; }

    /// <summary>A round sign before every item of a <see cref="Select{T}"/>: the chosen one and the others. Null: none.</summary>
    public (string On, string Off)? Radio { get; init; }

    /// <summary>The signs of a <see cref="MultiSelect{T}"/>: chosen, not chosen, and a group with some chosen items.</summary>
    public (string On, string Off, string Some) Checks { get; init; } = ("■", "□", "▣");

    /// <summary>The items stand beside each other instead of below each other when there is room.</summary>
    public bool Inline { get; init; }

    /// <summary>Every item has a number, and typing the number chooses it.</summary>
    public bool Numbers { get; init; }

    /// <summary>The second text of every item stands in a row of its own below the name.</summary>
    public bool TextBelow { get; init; }

    /// <summary>The empty rows between two items.</summary>
    public int Gap { get; init; }

    /// <summary>The look of the question above the list. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>The color of the item the user is on.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for lists.</summary>
public static class SelectStyles
{
    /// <summary>An arrow before the item. The default.</summary>
    public static SelectStyle Pointer { get; } = new();

    /// <summary>A line at the left side, thick beside the item the user is on.</summary>
    public static SelectStyle Bar { get; } = new() { Pointer = "┃ ", Rest = "│ " };

    /// <summary>A filled row.</summary>
    public static SelectStyle Filled { get; } = new() { Pointer = "", Filled = true };

    /// <summary>A quiet background behind the row.</summary>
    public static SelectStyle Soft { get; } = new() { Pointer = "▸ ", Soft = true };

    /// <summary>A round sign before every item.</summary>
    public static SelectStyle Radio { get; } = new() { Pointer = "", Radio = ("◉", "○"), Checks = ("◉", "○", "◎") };

    /// <summary>Numbers: typing one chooses the item.</summary>
    public static SelectStyle Numbered { get; } = new() { Numbers = true };

    /// <summary>A frame around the list, the question stands in its line.</summary>
    public static SelectStyle Boxed { get; } = new() { Question = PromptStyles.Boxed };

    /// <summary>The items stand beside each other, for a few short ones. A list that does not fit becomes rows.</summary>
    public static SelectStyle Inline { get; } = new() { Inline = true, Checks = ("✓", "·", "–") };

    /// <summary>A lot of space: the name, the second text below it, an empty row, and a bar beside the item the user is on.</summary>
    public static SelectStyle Cards { get; } = new() { Pointer = "▌ ", TextBelow = true, Gap = 1 };

    /// <summary>The name and the second text below it, without empty rows, and a quiet background behind both.</summary>
    public static SelectStyle Notes { get; } = new() { Pointer = "◆ ", TextBelow = true, Soft = true, Checks = ("✓", "·", "–") };

    /// <summary>ASCII characters only.</summary>
    public static SelectStyle Ascii { get; } = new()
    {
        Pointer = "> ",
        Checks = ("[x]", "[ ]", "[-]"),
        Question = PromptStyles.Ascii,
        Ascii = true,
    };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SelectStyle> All { get; } = [Pointer, Bar, Filled, Soft, Radio, Numbered, Boxed, Inline, Cards, Notes, Ascii];
}
