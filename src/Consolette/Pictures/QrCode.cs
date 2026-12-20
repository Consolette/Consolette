using Consolette.Rendering;

namespace Consolette;

/// <summary>What a <see cref="QrCode"/> is made of.</summary>
public enum QrShape
{
    /// <summary>Half blocks: one column and half a row for every module.</summary>
    Half,

    /// <summary>Two columns and one row for every module.</summary>
    Block,

    /// <summary>Two <c>#</c> for every module.</summary>
    Letter,
}

/// <summary>The look of a <see cref="QrCode"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record QrStyle
{
    /// <summary>What the modules are made of.</summary>
    public QrShape Shape { get; init; } = QrShape.Half;

    /// <summary>The dark modules have the main color of the theme, as dark as a camera needs it.</summary>
    public bool Tinted { get; init; }

    /// <summary>The dark modules have the colors of this gradient, as dark as a camera needs them.</summary>
    public Gradient? Gradient { get; init; }

    /// <summary>Light modules on a dark background. Phones can read it, a few old readers cannot.</summary>
    public bool Inverse { get; init; }

    /// <summary>A frame around the code.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="QrCode"/>.</summary>
public static class QrStyles
{
    /// <summary>Half blocks, small and square. The default.</summary>
    public static QrStyle HalfBlocks { get; } = new();

    /// <summary>Twice as large, for a projector or a screen far away.</summary>
    public static QrStyle Blocks { get; } = new() { Shape = QrShape.Block };

    /// <summary>In the main color of the theme.</summary>
    public static QrStyle Tinted { get; } = new() { Tinted = true };

    /// <summary>With colors that flow.</summary>
    public static QrStyle Neon { get; } = new() { Gradient = Gradient.Neon };

    /// <summary>Light on dark.</summary>
    public static QrStyle Inverse { get; } = new() { Inverse = true };

    /// <summary>In a frame.</summary>
    public static QrStyle Framed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>ASCII characters only.</summary>
    public static QrStyle Ascii { get; } = new() { Shape = QrShape.Letter, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<QrStyle> All { get; } = [HalfBlocks, Blocks, Tinted, Neon, Inverse, Framed, Ascii];
}

/// <summary>
/// A QR code that a phone can read from the screen: <c>new QrCode("https://example.com").Caption("Scan me")</c>. It is as small as
/// the text allows. In a window that is too narrow it says how many columns it needs, because half a code cannot be read.
/// </summary>
public sealed partial class QrCode : UiBlock<QrCode>
{
    private readonly string _text;
    private QrMatrix? _matrix;
    private QrLevel? _level;
    private QrStyle _style = QrStyles.HalfBlocks;
    private StyledLine? _caption;
    private int _quiet = 4;

    /// <summary>A code for an address or another text of up to 2953 bytes.</summary>
    public QrCode(string text) => _text = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>
    /// How much of the code can be dirty or covered. If a better level needs no more room, it is used. Without this it is
    /// <see cref="QrLevel.Medium"/>, and <see cref="QrLevel.Low"/> for a text that is too long for it.
    /// </summary>
    public QrCode Level(QrLevel level)
    {
        (_level, _matrix) = (level, null);
        return this;
    }

    /// <summary>Applies a preset from <see cref="QrStyles"/>.</summary>
    public QrCode Style(QrStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Writes a text below the code.</summary>
    public QrCode Caption(StyledLine caption)
    {
        _caption = caption;
        return this;
    }

    /// <summary>The empty edge around the code in modules. Readers want 4, most of them also take 2.</summary>
    public QrCode Quiet(int modules)
    {
        _quiet = Math.Clamp(modules, 0, 20);
        return this;
    }

    /// <summary>The modules, made once.</summary>
    internal QrMatrix Matrix => _matrix ??= QrMatrix.Encode(_text, _level);

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        QrStyle style = theme.Glyphs == ThemeGlyphs.Ascii ? QrStyles.Ascii : _style;
        PaneStyle? frame = style.Frame;
        // First a smaller edge, down to one module, then the look that needs less.
        foreach (QrStyle look in style.Shape == QrShape.Block ? new[] { style, style with { Shape = QrShape.Half } } : [style])
        {
            foreach (int quiet in new[] { _quiet, 2, 1 }.Where(q => q <= _quiet && (q > 1 || q == _quiet || look.Shape != QrShape.Block)).Distinct())
            {
                int modules = Matrix.Size + 2 * quiet, columns = look.Shape == QrShape.Half ? modules : 2 * modules;
                int rows = look.Shape == QrShape.Half ? (modules + 1) / 2 : modules;
                for (int edge = frame is null ? 0 : 1; edge >= 0; edge--)
                {
                    int around = edge * 4, below = _caption is null ? 0 : 1;
                    if (columns + around > width || (height > 0 && rows + around + below > height)) continue;
                    List<Row> all = Draw(look, quiet, theme);
                    if (edge == 1) all = RowKit.Frame(all, columns + around, frame!, null, theme);
                    if (_caption is not null)
                    {
                        foreach (Row line in TextLayout.Wrap(_caption.Row(theme, theme.MutedStyle), columns + around)) all.Add(line.Aligned(columns + around, TextAlignment.Center));
                    }

                    return all;
                }
            }
        }

        int least = (Matrix.Size + 2) * (style.Shape == QrShape.Letter ? 2 : 1);
        string why = least > width ? $"This QR code needs {least} columns." : $"This QR code needs {(style.Shape == QrShape.Letter ? least : (least + 1) / 2)} rows.";
        return [.. RowKit.Wrap(why, theme.WarningStyle, width), .. RowKit.Wrap(_text, theme.TextStyle, width)];
    }

    private List<Row> Draw(QrStyle look, int quiet, UiTheme theme)
    {
        QrMatrix code = Matrix;
        UiColor page = ScreenText.PageColor(theme), paper = UiColor.Rgb(255, 255, 255);
        UiColor black = Deep(page), light = theme.IsLight ? page : paper;
        if (look.Inverse) light = theme.IsLight ? paper : theme.Text;
        int size = code.Size, all = size + 2 * quiet;
        bool plain = PlainText.IsActive;

        // Without colors only ink and no ink are left. On a dark screen the ink is light, so the light modules are written.
        bool inkIsDark = theme.IsLight ^ look.Inverse;

        UiColor Ink(int x, int y)
        {
            double place = Math.Clamp((x + y - 2.0 * quiet) / (2 * size - 2), 0, 1);
            UiColor color = look.Gradient is { } colors ? colors.At(place) : look.Tinted ? theme.Accent : black;
            return color == black ? black : Deep(color);
        }

        // The color of a module, and if it is written with ink.
        (UiColor Color, bool Ink) At(int x, int y)
        {
            bool dark = code[x - quiet, y - quiet];
            if (look.Inverse) return dark ? (light, !theme.IsLight) : (theme.IsLight ? black : page, theme.IsLight);
            return dark ? (Ink(x, y), inkIsDark) : (light, !inkIsDark);
        }

        var rows = new List<Row>();
        for (int y = 0; y < all; y += look.Shape == QrShape.Half ? 2 : 1)
        {
            var row = new Row();
            for (int x = 0; x < all; x++)
            {
                (UiColor top, bool ink) = At(x, y);
                if (look.Shape == QrShape.Letter)
                {
                    row.Put(ink ? "##" : "  ", UiStyle.Plain.Color(top).On(top));
                    continue;
                }

                if (look.Shape == QrShape.Block)
                {
                    row.Put(ink ? "██" : "  ", ink ? UiStyle.Plain.Color(top) : UiStyle.Plain.On(top));
                    continue;
                }

                if (y + 1 >= all)
                {
                    // The last half row lies outside of the code.
                    row.Put(ink ? "▀" : " ", ink ? UiStyle.Plain.Color(top) : plain ? UiStyle.Plain : UiStyle.Plain.On(top));
                    continue;
                }

                (UiColor bottom, bool inkBelow) = At(x, y + 1);
                if (ink && inkBelow && top == bottom) row.Put("█", UiStyle.Plain.Color(top));
                else if (ink && inkBelow) row.Put(plain ? "█" : "▀", UiStyle.Plain.Color(top).On(bottom));
                else if (ink) row.Put("▀", UiStyle.Plain.Color(top).On(bottom));
                else if (inkBelow) row.Put("▄", UiStyle.Plain.Color(bottom).On(top));
                else if (top == bottom) row.Put(" ", UiStyle.Plain.On(top));
                else row.Put(plain ? " " : "▀", UiStyle.Plain.Color(top).On(bottom));
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>The same color, dark enough that a camera sees the difference to white.</summary>
    private static UiColor Deep(UiColor color)
    {
        var (r, g, b) = color.ToRgb();
        for (int i = 0; i < 20 && 0.299 * r + 0.587 * g + 0.114 * b > 100; i++) (r, g, b) = ((byte)(r * 0.88), (byte)(g * 0.88), (byte)(b * 0.88));
        return UiColor.Rgb(r, g, b);
    }
}
