using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Consolette;

/// <summary>The look of a <see cref="JsonView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record JsonStyle
{
    /// <summary>How the data is written down.</summary>
    public DataShape Shape { get; init; }

    /// <summary>Thin lines show which rows belong together.</summary>
    public bool Guides { get; init; }

    /// <summary>What fits into one row stays in one row.</summary>
    public bool Compact { get; init; }

    /// <summary>A number in front of every row.</summary>
    public bool Numbers { get; init; }

    /// <summary>A frame around the data, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="JsonView"/>.</summary>
public static class JsonStyles
{
    /// <summary>JSON in colors. The default.</summary>
    public static JsonStyle Colored { get; } = new();

    /// <summary>A tree without braces and quotes around names.</summary>
    public static JsonStyle Tree { get; } = new() { Shape = DataShape.Tree };

    /// <summary>Thin lines show where a group starts and ends.</summary>
    public static JsonStyle Guides { get; } = new() { Guides = true };

    /// <summary>What fits into one row stays in one row.</summary>
    public static JsonStyle Compact { get; } = new() { Compact = true };

    /// <summary>Only names and values, no signs.</summary>
    public static JsonStyle Outline { get; } = new() { Shape = DataShape.Outline };

    /// <summary>The whole way to every value in one row, good for searching.</summary>
    public static JsonStyle Paths { get; } = new() { Shape = DataShape.Paths };

    /// <summary>A rounded frame, with the title in it.</summary>
    public static JsonStyle Pane { get; } = new() { Frame = PaneStyles.Rounded, Compact = true };

    /// <summary>A number in front of every row.</summary>
    public static JsonStyle Numbered { get; } = new() { Numbers = true };

    /// <summary>A tree of ASCII characters only.</summary>
    public static JsonStyle Ascii { get; } = new() { Shape = DataShape.Tree, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<JsonStyle> All { get; } = [Colored, Tree, Guides, Compact, Outline, Paths, Pane, Numbered, Ascii];
}
