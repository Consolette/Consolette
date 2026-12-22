using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Consolette;

/// <summary>The look of a <see cref="KeyValueList"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record KeyValueListStyle
{
    /// <summary>The text between name and value, when there is no leader.</summary>
    public string Separator { get; init; } = "  ";

    /// <summary>The character that leads the eye from the name to the value, or null.</summary>
    public char? Leader { get; init; }

    /// <summary>The names end at the same column.</summary>
    public bool KeysRight { get; init; }

    /// <summary>A line between two rows.</summary>
    public bool RowLines { get; init; }

    /// <summary>A frame around the list, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="KeyValueList"/>.</summary>
public static class KeyValueListStyles
{
    /// <summary>Dots lead from the name to the value. The default.</summary>
    public static KeyValueListStyle Dots { get; } = new() { Leader = '·' };

    /// <summary>A colon after the name.</summary>
    public static KeyValueListStyle Colon { get; } = new() { Separator = ": " };

    /// <summary>Two columns, nothing else.</summary>
    public static KeyValueListStyle Plain { get; } = new() { Separator = "   " };

    /// <summary>A thin line between the rows.</summary>
    public static KeyValueListStyle Lines { get; } = new() { Separator = "   ", RowLines = true };

    /// <summary>A rounded frame.</summary>
    public static KeyValueListStyle Boxed { get; } = new() { Separator = "   ", Frame = PaneStyles.Rounded };

    /// <summary>The names on the right side of their column, a line before the values.</summary>
    public static KeyValueListStyle Right { get; } = new() { Separator = " │ ", KeysRight = true };

    /// <summary>ASCII characters only.</summary>
    public static KeyValueListStyle Ascii { get; } = new() { Leader = '.', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<KeyValueListStyle> All { get; } = [Dots, Colon, Plain, Lines, Boxed, Right, Ascii];
}
