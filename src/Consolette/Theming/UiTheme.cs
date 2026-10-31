using Consolette.Style;

namespace Consolette.Theming;

/// <summary>
/// A complete visual language: one accent color plus semantic colors, and the
/// line glyphs used for frames. Themes are immutable; switching is one line
/// (<see cref="ThemeManager.Current"/> or passing a theme to any control).
/// </summary>
public sealed class UiTheme
{
    /// <summary>Primary accent: headings, focus, links, active elements.</summary>
    public required UiColor Accent { get; init; }

    /// <summary>Secondary accent for subtle highlights and charts.</summary>
    public required UiColor AccentDim { get; init; }

    public required UiColor Success { get; init; }
    public required UiColor Warning { get; init; }
    public required UiColor Error { get; init; }

    /// <summary>Muted text: labels, hints, de-emphasized content.</summary>
    public required UiColor Muted { get; init; }

    /// <summary>Normal body text. Defaults adapt for light terminals.</summary>
    public required UiColor Text { get; init; }

    /// <summary>Whether this theme suits a light terminal background.</summary>
    public bool IsLight { get; init; }

    /// <summary>Line-drawing glyph set.</summary>
    public required ThemeGlyphs Glyphs { get; init; }

    /// <summary>Accent color as a style.</summary>
    public UiStyle AccentStyle => UiStyle.Plain.WithForeground(Accent).WithBold();

    /// <summary>Plain body text style.</summary>
    public UiStyle TextStyle => UiStyle.Plain.WithForeground(Text);

    /// <summary>Muted style for hints and secondary content.</summary>
    public UiStyle MutedStyle => UiStyle.Plain.WithForeground(Muted).WithDim();

    /// <summary>Style for headings: accent + bold.</summary>
    public UiStyle HeadingStyle => AccentStyle;

    /// <summary>Style for error messages.</summary>
    public UiStyle ErrorStyle => UiStyle.Plain.WithForeground(Error);

    /// <summary>Style for success messages.</summary>
    public UiStyle SuccessStyle => UiStyle.Plain.WithForeground(Success);

    /// <summary>Style for warning messages.</summary>
    public UiStyle WarningStyle => UiStyle.Plain.WithForeground(Warning);

    /// <summary>Creates an ASCII-only variant of this theme (no box-drawing glyphs).</summary>
    public UiTheme WithAsciiGlyphs() => new()
    {
        Accent = Accent,
        AccentDim = AccentDim,
        Success = Success,
        Warning = Warning,
        Error = Error,
        Muted = Muted,
        Text = Text,
        IsLight = IsLight,
        Glyphs = ThemeGlyphs.Ascii,
    };
}

/// <summary>Line-drawing glyphs used by frames, trees and charts.</summary>
public sealed record ThemeGlyphs
{
    public required string Horizontal { get; init; }
    public required string Vertical { get; init; }
    public required string TopLeft { get; init; }
    public required string TopRight { get; init; }
    public required string BottomLeft { get; init; }
    public required string BottomRight { get; init; }
    public required string TeeRight { get; init; }
    public required string TeeLeft { get; init; }
    public required string TeeTop { get; init; }
    public required string TeeBottom { get; init; }
    public required string TreeBranch { get; init; }
    public required string TreeEnd { get; init; }
    public required string TreeLine { get; init; }
    public required string CheckBoxEmpty { get; init; }
    public required string CheckBoxChecked { get; init; }
    public required string RadioEmpty { get; init; }
    public required string RadioSelected { get; init; }

    /// <summary>Plain ASCII fallback: works on every terminal and font.</summary>
    public static ThemeGlyphs Ascii { get; } = new()
    {
        Horizontal = "-",
        Vertical = "|",
        TopLeft = "+",
        TopRight = "+",
        BottomLeft = "+",
        BottomRight = "+",
        TeeRight = "+",
        TeeLeft = "+",
        TeeTop = "+",
        TeeBottom = "+",
        TreeBranch = "+",
        TreeEnd = "-",
        TreeLine = "|",
        CheckBoxEmpty = "[ ]",
        CheckBoxChecked = "[x]",
        RadioEmpty = "( )",
        RadioSelected = "(*)",
    };

    /// <summary>Rounded Unicode box drawing (default).</summary>
    public static ThemeGlyphs Unicode { get; } = new()
    {
        Horizontal = "─",
        Vertical = "│",
        TopLeft = "╭",
        TopRight = "╮",
        BottomLeft = "╰",
        BottomRight = "╯",
        TeeRight = "├",
        TeeLeft = "┤",
        TeeTop = "┬",
        TeeBottom = "┴",
        TreeBranch = "├",
        TreeEnd = "└",
        TreeLine = "│",
        CheckBoxEmpty = "☐",
        CheckBoxChecked = "☑",
        RadioEmpty = "◯",
        RadioSelected = "◉",
    };
}