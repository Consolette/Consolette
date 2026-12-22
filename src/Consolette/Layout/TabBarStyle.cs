using Consolette.Rendering;

namespace Consolette;

/// <summary>The form of the open tab.</summary>
public enum TabShape
{
    /// <summary>Colored text.</summary>
    Text,

    /// <summary>Text on a filled background.</summary>
    Filled,

    /// <summary>A card that stands on the line, like in a folder.</summary>
    Folder,
}

/// <summary>The look of a <see cref="TabBar"/>.</summary>
public sealed record TabBarStyle
{
    /// <summary>The form of the open tab.</summary>
    public TabShape Shape { get; init; }

    /// <summary>What stands between two tabs.</summary>
    public string Separator { get; init; } = " ";

    /// <summary>What stands in front of the name of the open tab.</summary>
    public string Before { get; init; } = string.Empty;

    /// <summary>What stands behind the name of the open tab.</summary>
    public string After { get; init; } = string.Empty;

    /// <summary>What stands in front of the other names.</summary>
    public string OtherBefore { get; init; } = string.Empty;

    /// <summary>What stands behind the other names.</summary>
    public string OtherAfter { get; init; } = string.Empty;

    /// <summary>The line below the tabs, or '\0' for none.</summary>
    public char Under { get; init; } = '─';

    /// <summary>The line below the open tab, or '\0' for the same as everywhere.</summary>
    public char UnderSelected { get; init; }

    /// <summary>The line goes over the whole width.</summary>
    public bool Full { get; init; } = true;

    /// <summary>The color of the open tab.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The color of the line. Muted means the line color of the theme.</summary>
    public Tone LineTone { get; init; } = Tone.Muted;

    /// <summary>The open tab has the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Built-in looks for a <see cref="TabBar"/>.</summary>
public static class TabBarStyles
{
    /// <summary>The default: a thick line below the open tab, a thin one below the others.</summary>
    public static TabBarStyle Line { get; } = new() { UnderSelected = '━' };

    /// <summary>The open tab and its line have the gradient of the theme.</summary>
    public static TabBarStyle Gradient { get; } = new() { UnderSelected = '▔', Under = '▔', Gradient = true };

    /// <summary>The open tab is a card that stands on the line.</summary>
    public static TabBarStyle Folder { get; } = new() { Shape = TabShape.Folder };

    /// <summary>The open tab is filled, without a line.</summary>
    public static TabBarStyle Pills { get; } = new() { Shape = TabShape.Filled, Under = '\0' };

    /// <summary>A filled open tab that stands on a line of its color.</summary>
    public static TabBarStyle Block { get; } = new() { Shape = TabShape.Filled, Under = '▀', Separator = "", LineTone = Tone.Accent };

    /// <summary>Tabs with thin lines between them.</summary>
    public static TabBarStyle Divided { get; } = new() { Separator = "│", Shape = TabShape.Filled };

    /// <summary>A full circle for the open tab, empty ones for the others.</summary>
    public static TabBarStyle Dots { get; } = new() { Before = "● ", OtherBefore = "○ ", Under = '\0' };

    /// <summary>Angle marks around the open tab.</summary>
    public static TabBarStyle Marked { get; } = new() { Before = "< ", After = " >" };

    /// <summary>An arrow in front of the open tab.</summary>
    public static TabBarStyle Arrow { get; } = new() { Before = "► ", Separator = " · " };

    /// <summary>Brackets around the open tab, no line.</summary>
    public static TabBarStyle Brackets { get; } = new() { Before = "[ ", After = " ]", Under = '\0' };

    /// <summary>A double line, green for the open tab.</summary>
    public static TabBarStyle Double { get; } = new() { Under = '─', UnderSelected = '═', Tone = Tone.Success };

    /// <summary>ASCII characters only.</summary>
    public static TabBarStyle Ascii { get; } = new() { Before = "[", After = "]", Separator = "|", Under = '-', UnderSelected = '=', Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<TabBarStyle> All { get; } =
    [
        Line, Gradient, Folder, Pills, Block, Divided, Dots, Marked, Arrow, Brackets, Double, Ascii,
    ];
}
