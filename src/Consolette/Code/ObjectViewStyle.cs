using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

/// <summary>The look of an <see cref="ObjectView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ObjectStyle
{
    /// <summary>How the object is written down.</summary>
    public DataShape Shape { get; init; } = DataShape.Tree;

    /// <summary>Thin lines show which rows belong together.</summary>
    public bool Guides { get; init; }

    /// <summary>What fits into one row stays in one row.</summary>
    public bool Compact { get; init; }

    /// <summary>A frame around the object, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for an <see cref="ObjectView"/>.</summary>
public static class ObjectStyles
{
    /// <summary>A tree with the values in one column. The default.</summary>
    public static ObjectStyle Tree { get; } = new();

    /// <summary>A tree where small objects stay in one row.</summary>
    public static ObjectStyle Compact { get; } = new() { Compact = true };

    /// <summary>With braces, like C#.</summary>
    public static ObjectStyle Braces { get; } = new() { Shape = DataShape.Braces };

    /// <summary>With braces and thin lines between them.</summary>
    public static ObjectStyle Guides { get; } = new() { Shape = DataShape.Braces, Guides = true };

    /// <summary>Only names and values, no lines.</summary>
    public static ObjectStyle Outline { get; } = new() { Shape = DataShape.Outline };

    /// <summary>The whole way to every value in one row, good for searching.</summary>
    public static ObjectStyle Paths { get; } = new() { Shape = DataShape.Paths };

    /// <summary>A frame with the type as its title.</summary>
    public static ObjectStyle Pane { get; } = new() { Shape = DataShape.Outline, Frame = PaneStyles.Rounded };

    /// <summary>A tree of ASCII characters only.</summary>
    public static ObjectStyle Ascii { get; } = new() { Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ObjectStyle> All { get; } = [Tree, Compact, Braces, Guides, Outline, Paths, Pane, Ascii];
}
