using Consolette.Style;

namespace Consolette.Theming;

/// <summary>
/// The built-in themes. Every theme shares one visual language; only the
/// palette and glyphs differ. Switching is one line:
/// <c>ThemeManager.Current = UiThemes.Aurora;</c>
/// </summary>
public static class UiThemes
{
    /// <summary>
    /// Cool blue accent on dark terminals. The default.
    /// </summary>
    public static UiTheme Aurora { get; } = new()
    {
        Accent = UiColor.Rgb(96, 165, 250),      // soft blue
        AccentDim = UiColor.Rgb(59, 110, 175),
        Success = UiColor.Rgb(74, 222, 128),     // green
        Warning = UiColor.Rgb(250, 204, 21),     // yellow
        Error = UiColor.Rgb(248, 113, 113),      // red
        Muted = UiColor.Rgb(148, 163, 184),      // slate
        Text = UiColor.Rgb(226, 232, 240),       // near-white
        IsLight = false,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Warm amber accent, dark terminals. High contrast, cozy.
    /// </summary>
    public static UiTheme Ember { get; } = new()
    {
        Accent = UiColor.Rgb(251, 146, 60),      // orange
        AccentDim = UiColor.Rgb(194, 100, 30),
        Success = UiColor.Rgb(134, 239, 172),
        Warning = UiColor.Rgb(253, 224, 71),
        Error = UiColor.Rgb(252, 129, 129),
        Muted = UiColor.Rgb(168, 162, 158),
        Text = UiColor.Rgb(245, 245, 244),
        IsLight = false,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Teal accent tuned for light terminals: darker text and colors so
    /// everything stays readable on a white background.
    /// </summary>
    public static UiTheme Lagoon { get; } = new()
    {
        Accent = UiColor.Rgb(13, 148, 136),      // teal-600
        AccentDim = UiColor.Rgb(15, 118, 110),
        Success = UiColor.Rgb(22, 163, 74),      // green-600
        Warning = UiColor.Rgb(202, 138, 4),      // yellow-600
        Error = UiColor.Rgb(220, 38, 38),        // red-600
        Muted = UiColor.Rgb(100, 116, 139),      // slate-500
        Text = UiColor.Rgb(30, 41, 59),          // slate-800
        IsLight = true,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Minimal palette: only ANSI 16-color indices, no true color. Looks
    /// identical on terminals with no color support beyond basic ANSI.
    /// </summary>
    public static UiTheme Classic { get; } = new()
    {
        Accent = UiColor.Ansi16(12),             // bright blue
        AccentDim = UiColor.Ansi16(4),
        Success = UiColor.Ansi16(10),            // bright green
        Warning = UiColor.Ansi16(11),            // bright yellow
        Error = UiColor.Ansi16(9),               // bright red
        Muted = UiColor.Ansi16(8),               // bright black
        Text = UiColor.Ansi16(15),               // bright white
        IsLight = false,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Green accent tuned for light terminals: calm, readable, print-like.
    /// </summary>
    public static UiTheme Meadow { get; } = new()
    {
        Accent = UiColor.Rgb(22, 101, 52),       // green-800
        AccentDim = UiColor.Rgb(21, 128, 61),    // green-700
        Success = UiColor.Rgb(22, 163, 74),      // green-600
        Warning = UiColor.Rgb(161, 98, 7),       // amber-700
        Error = UiColor.Rgb(185, 28, 28),        // red-700
        Muted = UiColor.Rgb(113, 128, 144),      // slate-500
        Text = UiColor.Rgb(28, 38, 32),          // near-black green
        IsLight = true,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Violet accent tuned for light terminals: soft, high-legibility palette.
    /// </summary>
    public static UiTheme Paper { get; } = new()
    {
        Accent = UiColor.Rgb(109, 40, 217),      // violet-700
        AccentDim = UiColor.Rgb(124, 58, 237),   // violet-600
        Success = UiColor.Rgb(21, 128, 61),      // green-700
        Warning = UiColor.Rgb(180, 83, 9),       // amber-600
        Error = UiColor.Rgb(190, 18, 60),        // rose-700
        Muted = UiColor.Rgb(120, 113, 128),      // slate-500
        Text = UiColor.Rgb(38, 32, 50),          // near-black violet
        IsLight = true,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Monochrome: text and structure in shades of gray. For terminals where
    /// color would be distracting, and as the ultimate ASCII-friendly theme.
    /// </summary>
    public static UiTheme Mono { get; } = new()
    {
        Accent = UiColor.Rgb(229, 231, 235),     // gray-200
        AccentDim = UiColor.Rgb(156, 163, 175),  // gray-400
        Success = UiColor.Rgb(209, 213, 219),    // gray-300
        Warning = UiColor.Rgb(156, 163, 175),    // gray-400
        Error = UiColor.Rgb(243, 244, 246),      // gray-100
        Muted = UiColor.Rgb(107, 114, 128),      // gray-500
        Text = UiColor.Rgb(229, 231, 235),       // gray-200
        IsLight = false,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Retro phosphor: green-on-black terminal classic, with amber highlights.
    /// </summary>
    public static UiTheme Phosphor { get; } = new()
    {
        Accent = UiColor.Rgb(51, 255, 51),       // phosphor green
        AccentDim = UiColor.Rgb(34, 170, 34),
        Success = UiColor.Rgb(85, 255, 85),
        Warning = UiColor.Rgb(255, 176, 0),      // amber
        Error = UiColor.Rgb(255, 85, 85),
        Muted = UiColor.Rgb(34, 136, 34),
        Text = UiColor.Rgb(170, 255, 170),
        IsLight = false,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// Solarized-inspired dark: warm cyan accent on a deep base, easy on the eyes.
    /// </summary>
    public static UiTheme Dune { get; } = new()
    {
        Accent = UiColor.Rgb(101, 173, 173),     // solarized cyan-ish
        AccentDim = UiColor.Rgb(80, 140, 140),
        Success = UiColor.Rgb(133, 153, 0),      // solarized green
        Warning = UiColor.Rgb(181, 137, 0),      // solarized yellow
        Error = UiColor.Rgb(220, 50, 47),        // solarized red
        Muted = UiColor.Rgb(101, 123, 131),      // solarized base01
        Text = UiColor.Rgb(147, 161, 161),       // solarized base0
        IsLight = false,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>
    /// High-contrast light: near-black text and strong accent on white.
    /// For bright environments and projectors.
    /// </summary>
    public static UiTheme Contrast { get; } = new()
    {
        Accent = UiColor.Rgb(0, 60, 180),        // strong blue
        AccentDim = UiColor.Rgb(30, 90, 200),
        Success = UiColor.Rgb(0, 110, 40),       // strong green
        Warning = UiColor.Rgb(150, 90, 0),       // strong amber
        Error = UiColor.Rgb(190, 0, 0),          // strong red
        Muted = UiColor.Rgb(90, 90, 90),         // gray
        Text = UiColor.Rgb(10, 10, 10),          // near-black
        IsLight = true,
        Glyphs = ThemeGlyphs.Unicode,
    };

    /// <summary>Every built-in theme, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<UiTheme> All { get; } =
    [
        Aurora, Ember, Lagoon, Classic, Meadow, Paper, Mono, Phosphor, Dune, Contrast,
    ];
}

/// <summary>
/// Holds the currently active theme. Controls read <see cref="Current"/> when
/// they render, so changing it takes effect immediately everywhere.
/// </summary>
public static class ThemeManager
{
    private static UiTheme _current = UiThemes.Aurora;

    /// <summary>The theme used by all controls. Set once at startup, or anytime.</summary>
    public static UiTheme Current
    {
        get => _current;
        set => _current = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Runs <paramref name="action"/> with a different theme active.</summary>
    public static IDisposable Use(UiTheme theme)
    {
        UiTheme previous = _current;
        _current = theme ?? throw new ArgumentNullException(nameof(theme));
        return new Restore(previous);
    }

    private sealed class Restore(UiTheme previous) : IDisposable
    {
        public void Dispose() => _current = previous;
    }
}