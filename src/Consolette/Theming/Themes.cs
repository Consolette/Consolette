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