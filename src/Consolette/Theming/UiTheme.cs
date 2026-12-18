namespace Consolette;

/// <summary>
/// A complete visual language: colors for every meaning, colors for charts, a gradient and the line glyphs.
/// Switch with <c>UI.Theme = UiThemes.Nord</c>. Make your own from one color with <c>UiTheme.From("#ff8800")</c>
/// or from a built-in one: <c>UiThemes.Aurora with { Accent = "#ff8800" }</c>.
/// </summary>
public sealed partial record UiTheme
{
    private readonly UiColor? _info, _border, _surface, _selection;
    private readonly IReadOnlyList<UiColor>? _series;
    private readonly Gradient? _gradient;

    /// <summary>The name, for lists of themes.</summary>
    public string Name { get; init; } = "Custom";

    /// <summary>Primary accent: headings, focus, links, active elements.</summary>
    public required UiColor Accent { get; init; }

    /// <summary>Second accent: subtle highlights and the second series of a chart.</summary>
    public required UiColor Secondary { get; init; }

    /// <summary>Something that worked.</summary>
    public required UiColor Success { get; init; }

    /// <summary>Something that can become a problem.</summary>
    public required UiColor Warning { get; init; }

    /// <summary>Something that went wrong.</summary>
    public required UiColor Error { get; init; }

    /// <summary>Neutral information. Without a value it is <see cref="Secondary"/>.</summary>
    public UiColor Info { get => _info ?? Secondary; init => _info = value; }

    /// <summary>Muted text: labels, hints, de-emphasized content.</summary>
    public required UiColor Muted { get; init; }

    /// <summary>Normal body text.</summary>
    public required UiColor Text { get; init; }

    /// <summary>The background that the colors are made for. Only full screens and web pages paint it.</summary>
    public UiColor Background { get; init; }

    /// <summary>Lines and frames. Without a value it is <see cref="Muted"/>.</summary>
    public UiColor Border { get => _border ?? Muted; init => _border = value; }

    /// <summary>The background of cards, header bands and every second row.</summary>
    public UiColor Surface
    {
        get => _surface ?? (IsLight ? UiColor.Rgb(236, 238, 242) : UiColor.Rgb(38, 42, 52));
        init => _surface = value;
    }

    /// <summary>The background of what is selected.</summary>
    public UiColor Selection
    {
        get => _selection ?? (IsLight ? UiColor.Rgb(214, 224, 240) : UiColor.Rgb(56, 62, 78));
        init => _selection = value;
    }

    /// <summary>Colors for the parts and series of charts, in their order.</summary>
    public IReadOnlyList<UiColor> Series
    {
        get => _series ?? [Accent, Success, Warning, Info, Error, Secondary];
        init => _series = value;
    }

    /// <summary>The gradient for looks that use one.</summary>
    public Gradient Gradient { get => _gradient ?? new Gradient(Accent, Secondary); init => _gradient = value; }

    /// <summary>Whether this theme suits a light terminal background.</summary>
    public bool IsLight { get; init; }

    /// <summary>Line-drawing glyph set.</summary>
    public ThemeGlyphs Glyphs { get; init; } = ThemeGlyphs.Unicode;

    /// <summary>Accent color as a style.</summary>
    public UiStyle AccentStyle => UiStyle.Plain.Color(Accent).Bold();

    /// <summary>Plain body text style.</summary>
    public UiStyle TextStyle => Text;

    /// <summary>Muted style for hints and secondary content.</summary>
    public UiStyle MutedStyle => Muted;

    /// <summary>Style of lines and frames.</summary>
    public UiStyle BorderStyle => Border;

    /// <summary>Style for headings: accent + bold.</summary>
    public UiStyle HeadingStyle => AccentStyle;

    /// <summary>Style for error messages.</summary>
    public UiStyle ErrorStyle => Error;

    /// <summary>Style for success messages.</summary>
    public UiStyle SuccessStyle => Success;

    /// <summary>Style for warning messages.</summary>
    public UiStyle WarningStyle => Warning;

    /// <summary>Style for neutral information.</summary>
    public UiStyle InfoStyle => Info;

    /// <summary>The color of a chart series. After the last color it starts again.</summary>
    public UiColor SeriesColor(int index) => Series[index % Series.Count];

    /// <summary>Creates an ASCII-only variant of this theme (no box-drawing glyphs).</summary>
    public UiTheme WithAsciiGlyphs() => this with { Glyphs = ThemeGlyphs.Ascii };

    /// <summary>
    /// A whole theme from one color, for example the color of your company: <c>UiTheme.From("#ff8800")</c>.
    /// The color is made lighter or darker until text in it can be read well on the background.
    /// </summary>
    public static UiTheme From(UiColor accent, bool light = false) => From(accent, light ? "#fbfbfd" : "#14161c", light ? "#22262e" : "#e4e7ee", light);

    /// <summary>
    /// A whole theme from one color and the background that it is for: <c>UiTheme.From("#ff8800", "#10203a")</c>. The background says
    /// whether the theme is light or dark.
    /// </summary>
    public static UiTheme From(UiColor accent, UiColor background)
    {
        if (background.Kind == ColorKind.None) return From(accent);
        bool light = AutoTheme.IsLightColor(background);
        // The softer text color, as long as it can be read very well.
        UiColor text = light ? "#22262e" : "#e4e7ee", most = light ? UiColor.Rgb(0, 0, 0) : UiColor.Rgb(255, 255, 255);
        return From(accent, background, Contrast(text, background) >= 7 ? text : most, light);
    }

    private static UiTheme From(UiColor accent, UiColor background, UiColor text, bool light)
    {
        UiColor Readable(UiColor color) => UiTheme.Readable(color, background, text, 4.5);
        UiColor main = Readable(accent), second = Readable(accent.Mix(light ? "#0f766e" : "#5eead4", 0.45));
        return new UiTheme
        {
            Name = "Custom",
            IsLight = light,
            Background = background,
            Surface = background.Mix(main, 0.10),
            Selection = background.Mix(main, 0.24),
            Border = background.Mix(text, 0.36),
            Text = text,
            Muted = Readable(background.Mix(text, 0.55)),
            Accent = main,
            Secondary = second,
            Success = Readable(light ? "#15803d" : "#4ade80"),
            Warning = Readable(light ? "#a16207" : "#facc15"),
            Error = Readable(light ? "#b91c1c" : "#f87171"),
            Info = Readable(light ? "#0369a1" : "#38bdf8"),
        };
    }

    /// <summary>Moves a color towards the text color until it can be read well enough on the background.</summary>
    internal static UiColor Readable(UiColor color, UiColor background, UiColor text, double contrast)
    {
        for (int step = 0; step < 20 && Contrast(color, background) < contrast; step++) color = color.Mix(text, 0.12);
        return color;
    }

    /// <summary>How well one color can be read on another, from 1 (not at all) to 21. Normal text needs 4.5.</summary>
    public static double Contrast(UiColor text, UiColor background)
    {
        static double Light(UiColor color)
        {
            var (r, g, b) = color.ToRgb();
            static double Part(byte v) => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Part(r) + 0.7152 * Part(g) + 0.0722 * Part(b);
        }

        double a = Light(text) + 0.05, c = Light(background) + 0.05;
        return Math.Max(a, c) / Math.Min(a, c);
    }
}

/// <summary>Line-drawing glyphs used by frames, trees and charts.</summary>
public sealed record ThemeGlyphs
{
    /// <summary>A line from left to right.</summary>
    public required string Horizontal { get; init; }

    /// <summary>A line from top to bottom.</summary>
    public required string Vertical { get; init; }

    /// <summary>The upper left corner.</summary>
    public required string TopLeft { get; init; }

    /// <summary>The upper right corner.</summary>
    public required string TopRight { get; init; }

    /// <summary>The lower left corner.</summary>
    public required string BottomLeft { get; init; }

    /// <summary>The lower right corner.</summary>
    public required string BottomRight { get; init; }

    /// <summary>The left edge where a line goes to the right.</summary>
    public required string TeeRight { get; init; }

    /// <summary>The right edge where a line comes from the left.</summary>
    public required string TeeLeft { get; init; }

    /// <summary>The upper edge where a line goes down.</summary>
    public required string TeeTop { get; init; }

    /// <summary>The lower edge where a line comes from above.</summary>
    public required string TeeBottom { get; init; }

    /// <summary>A branch with others below it.</summary>
    public required string TreeBranch { get; init; }

    /// <summary>The last branch.</summary>
    public required string TreeEnd { get; init; }

    /// <summary>The line beside branches that go on below.</summary>
    public required string TreeLine { get; init; }

    /// <summary>A box that is not chosen.</summary>
    public required string CheckBoxEmpty { get; init; }

    /// <summary>A box that is chosen.</summary>
    public required string CheckBoxChecked { get; init; }

    /// <summary>A circle that is not chosen.</summary>
    public required string RadioEmpty { get; init; }

    /// <summary>The circle that is chosen.</summary>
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
