using System.Globalization;

namespace Consolette;

/// <summary>How the parts of a <see cref="TextPath"/> are drawn.</summary>
public enum PathLook
{
    /// <summary>Folders and name in two colors.</summary>
    Colored,

    /// <summary>Muted folders and a bright name.</summary>
    Quiet,

    /// <summary>Every folder in its own color.</summary>
    Colorful,

    /// <summary>Every part on a filled background.</summary>
    Chips,

    /// <summary>In the colors of the gradient of the theme.</summary>
    Gradient,

    /// <summary>First the name, then the folder.</summary>
    NameFirst,

    /// <summary>Every part in its own row.</summary>
    Stairs,
}

/// <summary>The look of a <see cref="TextPath"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record PathStyle
{
    /// <summary>How the parts are drawn.</summary>
    public PathLook Look { get; init; }

    /// <summary>The sign between the parts, or null for the sign of the path.</summary>
    public string? Separator { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="TextPath"/>.</summary>
public static class PathStyles
{
    /// <summary>Folders and name in two colors. The default.</summary>
    public static PathStyle Colored { get; } = new();

    /// <summary>Muted folders and a bright name.</summary>
    public static PathStyle Quiet { get; } = new() { Look = PathLook.Quiet };

    /// <summary>Arrows between the parts, like the way to a page.</summary>
    public static PathStyle Crumbs { get; } = new() { Separator = " › " };

    /// <summary>Every folder in its own color.</summary>
    public static PathStyle Colorful { get; } = new() { Look = PathLook.Colorful };

    /// <summary>Every part on a filled background.</summary>
    public static PathStyle Chips { get; } = new() { Look = PathLook.Chips };

    /// <summary>In the colors of the gradient of the theme.</summary>
    public static PathStyle Gradient { get; } = new() { Look = PathLook.Gradient };

    /// <summary>First the name, then the folder.</summary>
    public static PathStyle NameFirst { get; } = new() { Look = PathLook.NameFirst };

    /// <summary>Every part in its own row, one step below the other.</summary>
    public static PathStyle Stairs { get; } = new() { Look = PathLook.Stairs };

    /// <summary>ASCII characters only.</summary>
    public static PathStyle Ascii { get; } = new() { Separator = " > ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<PathStyle> All { get; } = [Colored, Quiet, Crumbs, Colorful, Chips, Gradient, NameFirst, Stairs, Ascii];
}
