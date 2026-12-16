using Consolette.Rendering;

namespace Consolette;

public sealed partial record UiTheme
{
    /// <summary>The dark and the light theme of a pair. Null: this theme is always the same.</summary>
    private (UiTheme Dark, UiTheme Light)? Pair { get; init; }

    /// <summary>
    /// This theme, and on the other kind of background one that belongs to it: <c>UI.Theme = UiThemes.Mocha.Auto()</c> is
    /// Mocha in a dark terminal and Latte in a light one. A theme without a partner gets one with the same accent color.
    /// </summary>
    public UiTheme Auto() => Auto(AutoTheme.PartnerOf(this));

    /// <summary>
    /// This theme or the other one, whichever fits the background of the terminal:
    /// <c>UI.Theme = UiThemes.Nord.Auto(UiThemes.Paper)</c>. One of them is for light terminals, the other for dark ones.
    /// </summary>
    public UiTheme Auto(UiTheme other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.IsLight == IsLight) throw new ArgumentException($"One theme has to be light and the other dark, but \"{Name}\" and \"{other.Name}\" are both {(IsLight ? "light" : "dark")}.", nameof(other));
        UiTheme self = this with { Pair = null };
        other = other with { Pair = null };
        self = AutoTheme.BuiltIn(self);
        other = AutoTheme.BuiltIn(other);
        return this with { Pair = IsLight ? (other, self) : (self, other) };
    }

    /// <summary>True for a theme that has a light and a dark form and waits for the terminal to choose one.</summary>
    internal bool IsAuto => Pair is not null;

    /// <summary>The form of this theme for a light or a dark background.</summary>
    internal UiTheme For(bool light)
    {
        if (Pair is not { } pair) return this;
        (UiTheme same, UiTheme other) = IsLight ? (pair.Light, pair.Dark) : (pair.Dark, pair.Light);
        if (light == IsLight) return this with { Pair = null } == same ? same : this with { Pair = null };
        // What was changed with a "with" expression after Auto() holds for the other form too.
        if (Accent != same.Accent) other = From(Accent, light) with { Name = Name };
        return Glyphs == same.Glyphs ? other : other with { Glyphs = Glyphs };
    }
}

/// <summary>Finds out whether the terminal is light or dark, and which themes belong together.</summary>
internal static class AutoTheme
{
    private static readonly Lock Gate = new();
    private static (bool Light, UiColor Background)? _found;

    /// <summary>The default theme: Aurora in a dark terminal, Daybreak in a light one.</summary>
    public static UiTheme Default { get; } = UiThemes.Aurora.Auto();

    public static UiTheme PartnerOf(UiTheme theme)
    {
        (UiTheme, UiTheme)[] pairs =
        [
            (UiThemes.Aurora, UiThemes.Daybreak), (UiThemes.Mocha, UiThemes.Latte), (UiThemes.TokyoNight, UiThemes.TokyoDay),
            (UiThemes.Gruvbox, UiThemes.GruvboxLight), (UiThemes.RosePine, UiThemes.RosePineDawn),
            (UiThemes.SolarizedDark, UiThemes.SolarizedLight), (UiThemes.GitHubDark, UiThemes.GitHubLight),
            (UiThemes.ContrastDark, UiThemes.Contrast),
        ];
        foreach ((UiTheme dark, UiTheme light) in pairs)
        {
            if (theme == dark) return light;
            if (theme == light) return dark;
        }

        return UiTheme.From(theme.Accent, light: !theme.IsLight) with { Name = theme.Name, Glyphs = theme.Glyphs };
    }

    /// <summary>The object of the list when the theme is a built-in one, so a menu of themes finds it.</summary>
    public static UiTheme BuiltIn(UiTheme theme) => UiThemes.All.FirstOrDefault(known => known == theme) ?? theme;

    /// <summary>Whether the background of the terminal is light. Null: nobody knows, and dark is the better guess.</summary>
    public static bool? IsLight => _found is { } found ? found.Light : null;

    /// <summary>The background, when the terminal has said it.</summary>
    public static UiColor Background => _found?.Background ?? UiColor.None;

    /// <summary>
    /// Looks once: at the variable CONSOLETTE_BACKGROUND, then it asks the terminal, then at COLORFGBG. Returns false while
    /// it cannot be known yet, for example when a question is just reading the keys.
    /// </summary>
    public static bool TryFind(out bool light)
    {
        light = false;
        lock (Gate)
        {
            if (_looked)
            {
                light = _found?.Light ?? false;
                return true;
            }

            if (TerminalDetection.Env("CONSOLETTE_BACKGROUND") is { } wanted && (wanted.Equals("light", StringComparison.OrdinalIgnoreCase) || wanted.Equals("dark", StringComparison.OrdinalIgnoreCase)))
            {
                light = wanted.Equals("light", StringComparison.OrdinalIgnoreCase);
                _found = (light, UiColor.None);
            }
            else if (UiOutput.Console.IsInteractive || UiOutput.Error.IsInteractive || UiOutput.Console.Colors != ColorMode.None || TerminalQuestion.Test is not null)
            {
                if (TerminalSession.IsActive || PromptTerminal.IsBusy) return false;
                if (TerminalQuestion.AskBackground() is { Background: { Kind: not ColorKind.None } color })
                {
                    light = IsLightColor(color);
                    _found = (light, color);
                }
                else if (FromVariable(TerminalDetection.Env("COLORFGBG")) is { } said)
                {
                    light = said;
                    _found = (light, UiColor.None);
                }
            }

            _looked = true;
            return true;
        }
    }

    private static bool _looked;

    /// <summary>Light is a background on which black can be read better than white.</summary>
    internal static bool IsLightColor(UiColor color) =>
        UiTheme.Contrast(UiColor.Rgb(0, 0, 0), color) > UiTheme.Contrast(UiColor.Rgb(255, 255, 255), color);

    /// <summary>"15;0" or "0;default;15": the last part is the number of the background color.</summary>
    internal static bool? FromVariable(string? value) =>
        value is not null && int.TryParse(value[(value.LastIndexOf(';') + 1)..], out int color) && color is >= 0 and <= 15 ? color == 7 || color > 8 : null;

    /// <summary>For tests: looks again the next time.</summary>
    internal static void Forget()
    {
        lock (Gate) (_found, _looked) = (null, false);
        ThemeManager.Refresh();
    }
}
