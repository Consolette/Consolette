using Consolette.Style;

namespace Consolette.Progress;

/// <summary>
/// The visual language of a <see cref="Spinner"/>: frame set and emphasis.
/// Immutable — make your own variant with a <c>with</c> expression.
/// Colors left null come from the active theme, so presets work everywhere.
/// </summary>
public sealed record SpinnerStyle
{
    /// <summary>Animation frames; null = the component default (braille dots).</summary>
    public string[]? Frames { get; init; }

    /// <summary>Bold spinner glyph.</summary>
    public bool Bold { get; init; }

    /// <summary>Accent color for the spinner glyph (default), or the color of the text.</summary>
    public bool Accent { get; init; } = true;

    /// <summary>Muted color for the label.</summary>
    public bool MutedLabel { get; init; }

    /// <summary>Explicit glyph color; overrides <see cref="Accent"/>. Null = theme.</summary>
    public UiColor? Color { get; init; }

}

/// <summary>
/// Ready-made <see cref="SpinnerStyle"/> presets, each with its own frame set or
/// emphasis so they render visibly differently. All work in every theme; the
/// ASCII presets render identically on terminals without Unicode.
/// </summary>
public static class SpinnerStyles
{
    internal static string[] DefaultFrames { get; } = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];

    /// <summary>A few dots go around. The default.</summary>
    public static SpinnerStyle Default { get; } = new();

    /// <summary>A gap goes around in a block of dots.</summary>
    public static SpinnerStyle Dots { get; } = new()
    {
        Frames = ["⣾", "⣽", "⣻", "⢿", "⡿", "⣟", "⣯", "⣷"],
    };

    /// <summary>Bold braille dots.</summary>
    public static SpinnerStyle DotsBold { get; } = new()
    {
        Frames = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"],
        Bold = true,
    };

    /// <summary>Classic line spinner (| / - \).</summary>
    public static SpinnerStyle Line { get; } = new()
    {
        Frames = ["|", "/", "-", "\\"],
    };

    /// <summary>A sign goes from left to right and back. ASCII characters only.</summary>
    public static SpinnerStyle Ascii { get; } = new()
    {
        Frames = ["[=   ]", "[ =  ]", "[  = ]", "[   =]", "[  = ]", "[ =  ]"],
    };

    /// <summary>Arrow cycle.</summary>
    public static SpinnerStyle Arrow { get; } = new()
    {
        Frames = ["←", "↖", "↑", "↗", "→", "↘", "↓", "↙"],
    };

    /// <summary>Circle cycle.</summary>
    public static SpinnerStyle Circle { get; } = new()
    {
        Frames = ["◐", "◓", "◑", "◒"],
    };

    /// <summary>Pinwheel cycle.</summary>
    public static SpinnerStyle Pinwheel { get; } = new()
    {
        Frames = ["▹▹▹▹▹", "▸▹▹▹▹", "▹▸▹▹▹", "▹▹▸▹▹", "▹▹▹▸▹", "▹▹▹▹▸"],
    };

    /// <summary>Dot cycle (◐◓◑◒ style, filled).</summary>
    public static SpinnerStyle Dot { get; } = new()
    {
        Frames = ["●", "●", "●", "○"],
    };

    /// <summary>Block cycle.</summary>
    public static SpinnerStyle Block { get; } = new()
    {
        Frames = ["▉", "▊", "▋", "▌", "▍", "▎", "▏", "▎", "▍", "▌", "▋", "▊", "▉"],
    };

    /// <summary>Moon cycle.</summary>
    public static SpinnerStyle Moon { get; } = new()
    {
        Frames = ["🌑", "🌒", "🌓", "🌔", "🌕", "🌖", "🌗", "🌘"],
    };

    /// <summary>Bouncing ball.</summary>
    public static SpinnerStyle Bounce { get; } = new()
    {
        Frames = ["⚪", "⚪", "⚪", "🔴", "⚪", "⚪", "⚪", "🔴"],
    };

    /// <summary>Triangle cycle.</summary>
    public static SpinnerStyle Triangle { get; } = new()
    {
        Frames = ["◢", "◣", "◤", "◥"],
    };

    /// <summary>Square cycle.</summary>
    public static SpinnerStyle Square { get; } = new()
    {
        Frames = ["◰", "◳", "◲", "◱"],
    };

    /// <summary>Quarter circle cycle.</summary>
    public static SpinnerStyle Quarter { get; } = new()
    {
        Frames = ["◷", "◶", "◵", "◴"],
    };

    /// <summary>Star cycle.</summary>
    public static SpinnerStyle Star { get; } = new()
    {
        Frames = ["✶", "✸", "✹", "✺", "✹", "✷"],
    };

    /// <summary>Ice cycle.</summary>
    public static SpinnerStyle Ice { get; } = new()
    {
        Frames = ["🌌", "🌃", "🌆", "🌇", "🌆", "🌃", "🌌"],
    };

    /// <summary>Weather cycle.</summary>
    public static SpinnerStyle Weather { get; } = new()
    {
        Frames = ["☀", "☀", "☁", "☁", "⛅", "☁", "☂", "⛈"],
    };

    /// <summary>Blinking box.</summary>
    public static SpinnerStyle Blink { get; } = new()
    {
        Frames = ["▰", "▰", "▰", "▱", "▱", "▱"],
    };

    /// <summary>Two-frame simple (plain terminals).</summary>
    public static SpinnerStyle Simple { get; } = new()
    {
        Frames = ["◡", "◠"],
    };

    /// <summary>Every preset, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<SpinnerStyle> All { get; } =
    [
        Default, Dots, DotsBold, Line, Ascii, Arrow, Circle, Pinwheel, Dot, Block, Moon,
        Bounce, Triangle, Square, Quarter, Star, Ice, Weather, Blink, Simple,
    ];
}