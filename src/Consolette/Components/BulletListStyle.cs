namespace Consolette;

/// <summary>The look of a <see cref="BulletList"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record BulletListStyle
{
    /// <summary>
    /// The mark of every level; the last one is for all deeper levels too. A mark with 1, a, A, i or I counts: "1.", "a)", "(i)".
    /// "1.1" has the numbers of all levels.
    /// </summary>
    public IReadOnlyList<string> Marks { get; init; } = ["•", "◦", "▪"];

    /// <summary>The marks for items that are done and for the ones that are not.</summary>
    public (string Done, string Open) Checks { get; init; } = ("✓", "○");

    /// <summary>Every item gets a check mark, also when nobody said if it is done.</summary>
    public bool ChecksAll { get; init; }

    /// <summary>Lines lead from item to item, instead of marks.</summary>
    public bool Lines { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    internal string MarkOf(int level) => Marks.Count == 0 ? string.Empty : Marks[Math.Min(level, Marks.Count - 1)];
}

/// <summary>Ready-made looks for a <see cref="BulletList"/>.</summary>
public static class BulletListStyles
{
    /// <summary>Points. The default.</summary>
    public static BulletListStyle Points { get; } = new();

    /// <summary>Short lines, for a quiet list.</summary>
    public static BulletListStyle Dashes { get; } = new() { Marks = ["–"] };

    /// <summary>1. 2. 3., and letters in the second level.</summary>
    public static BulletListStyle Numbers { get; } = new() { Marks = ["1.", "a.", "i."] };

    /// <summary>1, 1.1, 1.1.1: the numbers of all levels, for the parts of a document.</summary>
    public static BulletListStyle Outline { get; } = new() { Marks = ["1.1"] };

    /// <summary>a) b) c)</summary>
    public static BulletListStyle Letters { get; } = new() { Marks = ["a)", "1)", "i)"] };

    /// <summary>I. II. III.</summary>
    public static BulletListStyle Roman { get; } = new() { Marks = ["I.", "A.", "1."] };

    /// <summary>Boxes to tick off.</summary>
    public static BulletListStyle Checks { get; } = new() { Checks = ("■", "□"), ChecksAll = true };

    /// <summary>Arrows, for things to do or to look at.</summary>
    public static BulletListStyle Arrows { get; } = new() { Marks = ["→", "›"] };

    /// <summary>Lines from item to item, like a tree.</summary>
    public static BulletListStyle Lines { get; } = new() { Lines = true };

    /// <summary>ASCII characters only.</summary>
    public static BulletListStyle Ascii { get; } = new() { Marks = ["-", "*", "+"], Checks = ("[x]", "[ ]"), Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<BulletListStyle> All { get; } = [Points, Dashes, Numbers, Outline, Letters, Roman, Checks, Arrows, Lines, Ascii];
}
