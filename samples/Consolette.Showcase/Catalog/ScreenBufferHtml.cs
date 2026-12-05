using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// Renders a ScreenBuffer to HTML: one pre element, one span per run of cells
/// that share a style. Every color comes from the UiTheme, so the page shows
/// exactly the colors the terminal would.
/// </summary>
public static class ScreenBufferHtml
{
    /// <summary>Converts a buffer to an HTML fragment (a pre element).
    /// Empty rows at the end and trailing spaces on every row are cut, so the
    /// preview has no empty space. Cells without a color use the theme's text
    /// color, never a fixed one.</summary>
    public static string ToHtml(ScreenBuffer buffer, UiTheme theme)
    {
        // Trim: find the last row that has any content.
        int lastRow = -1;
        for (int y = buffer.Height - 1; y >= 0; y--)
        {
            for (int x = 0; x < buffer.Width; x++)
            {
                Cell cell = buffer.ReadCell(x, y);
                if (cell.Rune != default && cell.Rune != (Rune)' ') { lastRow = y; break; }
            }
            if (lastRow >= 0) break;
        }

        var html = new StringBuilder();
        html.Append('<');
        html.Append("pre class=\"term\" style=\"");
        html.Append(Escape(PageBackground(theme)));
        html.Append(";--term-bg:");
        html.Append(theme.IsLight ? "#f6f8fa" : "#0d1117");
        html.Append(";\">");

        for (int row = 0; row <= lastRow; row++)
        {
            // Trailing spaces of this row are cut too.
            int lastCol = -1;
            for (int x = buffer.Width - 1; x >= 0; x--)
            {
                Cell cell = buffer.ReadCell(x, row);
                if (cell.Rune != default && cell.Rune != (Rune)' ') { lastCol = x; break; }
            }
            int col = 0;
            UiStyle? runStyle = null;
            var runText = new StringBuilder();
            while (col <= lastCol)
            {
                Cell cell = buffer.ReadCell(col, row);
                UiStyle style = cell.IsContinuation ? (runStyle ?? UiStyle.Plain) : cell.Style;
                // The second cell of a wide character has no text of its own.
                string text = cell.IsContinuation ? string.Empty : cell.Rune == default ? " " : cell.Rune.ToString();

                if (runStyle is null || !style.Equals(runStyle.Value))
                {
                    AppendRun(html, runText, runStyle, theme);
                    runStyle = style;
                    runText.Clear();
                }
                runText.Append(text);
                col++;
            }
            AppendRun(html, runText, runStyle, theme);
            if (row < lastRow) html.Append('\n');
        }

        html.Append("</");
        html.Append("pre>");
        return html.ToString();
    }

    private static void AppendRun(StringBuilder html, StringBuilder text, UiStyle? style, UiTheme theme)
    {
        if (text.Length == 0) return;
        if (style is null || style.Equals(UiStyle.Plain))
        {
            // Unstyled text: the pre itself paints the theme's text color.
            html.Append(Escape(text.ToString()));
            return;
        }
        html.Append('<');
        html.Append("span style=\"");
        html.Append(Escape(Attribute(style.Value, theme)));
        html.Append("\">");
        html.Append(Escape(text.ToString()));
        html.Append("</");
        html.Append("span>");
    }

    /// <summary>Inline CSS for a style. Cells without a color use the theme's text color.</summary>
    internal static string Attribute(UiStyle style, UiTheme theme)
    {
        var css = new StringBuilder();
        UiColor fg = style.Foreground;
        UiColor bg = style.Background;
        // Every span carries a resolved color: its own, or the theme's text color
        // for runs that never had one. The pre paints the same color underneath.
        // A color too close to what is behind it (the theme's text color on the
        // page, or the span's own background) is darkened or lightened until it
        // reads, so every pair stays readable on every theme.
        string bgColor = bg.Kind != ColorKind.None
            ? ColorCss(bg, theme.IsLight)
            : (theme.IsLight ? "#f6f8fa" : "#0d1117");
        string fgColor = fg.Kind == ColorKind.None
            ? ColorCss(theme.Text, theme.IsLight)
            : ColorCss(fg, theme.IsLight);
        if (TooClose(fgColor, bgColor))
        {
            fgColor = ColorCss(theme.Text, theme.IsLight);
            if (TooClose(fgColor, bgColor))
                fgColor = Luminance(bgColor) > 0.4 ? "#111111" : "#f0f0f0";
        }
        css.Append("color:");
        css.Append(fgColor);
        css.Append(';');

        css.Append("background:");
        if (bg.Kind != ColorKind.None)
        {
            css.Append(bgColor);
        }
        else
        {
            css.Append("var(--term-bg,");
            css.Append(theme.IsLight ? "#f6f8fa" : "#0d1117");
            css.Append(')');
        }
        css.Append(';');

        if (style.IsBold) css.Append("font-weight:700;");
        if (style.IsDim) css.Append("opacity:.65;");
        if (style.IsItalic) css.Append("font-style:italic;");
        if (style.IsUnderline || style.IsOverline) css.Append("text-decoration:underline;");
        if (style.IsReverse)
        {
            // Swap: use background as color and vice versa. Approximate by inverting.
            css.Append("filter:invert(1);");
        }
        return css.ToString();
    }

    /// <summary>Inline CSS for the pre element itself: page background from the theme.</summary>
    private static string PageBackground(UiTheme theme) =>
        "background:" + (theme.IsLight ? "#f6f8fa" : "#0d1117") + ";" +
        "color:" + ColorCss(theme.Text, theme.IsLight) + ";";

    /// <summary>Maps a UiColor to CSS. Ansi16 uses a fixed palette, Ansi256 a generated table, Rgb directly.</summary>
    internal static string ColorCss(UiColor color) => ColorCss(color, isLight: false);

    /// <summary>Theme-aware mapping: on light themes, dark terminal colors get brighter variants.</summary>
    internal static string ColorCss(UiColor color, bool isLight)
    {
        return color.Kind switch
        {
            ColorKind.Ansi16 => Ansi16Hex(color.Index, isLight),
            ColorKind.Ansi256 => Ansi256Hex(color.Index, isLight),
            ColorKind.Rgb => $"#{color.R:X2}{color.G:X2}{color.B:X2}",
            _ => "#e6edf3",
        };
    }

    private static readonly string[] Ansi16Palette =
    [
        "#000000", "#c91b00", "#00d700", "#d7d700", "#0000ee", "#d700d7", "#00d7d7", "#d0d0d0",
        "#808080", "#ff6c60", "#5afd5a", "#fefdc2", "#5c5cff", "#ff77ff", "#6affff", "#ffffff",
    ];

    /// <summary>Brighter variants used on light backgrounds, so dark terminal
    /// colors still read on a light page.</summary>
    private static readonly string[] Ansi16PaletteLight =
    [
        "#000000", "#a40000", "#007200", "#9c7a00", "#0000c8", "#9c00a4", "#008080", "#555555",
        "#808080", "#c00000", "#008b00", "#8b7000", "#2222dd", "#c040c0", "#008b8b", "#333333",
    ];

    private static double Luminance(string hex)
    {
        int r = Convert.ToInt32(hex.Substring(1, 2), 16);
        int g = Convert.ToInt32(hex.Substring(3, 2), 16);
        int b = Convert.ToInt32(hex.Substring(5, 2), 16);
        double Lum(double v) { v /= 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lum(r) + 0.7152 * Lum(g) + 0.0722 * Lum(b);
    }

    /// <summary>True when two colors are too close for text to read (contrast under 2.5).</summary>
    private static bool TooClose(string a, string b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05) < 2.5;
    }

    private static string Ansi16Hex(byte index) => Ansi16Hex(index, isLight: false);

    private static string Ansi16Hex(byte index, bool isLight)
    {
        string color = (isLight ? Ansi16PaletteLight : Ansi16Palette)[index & 0x0F];
        // Bright white on a dark page is unreadable on the accent colors too,
        // so the light palette wins there as well.
        return color;
    }

    private static string Ansi256Hex(byte index) => Ansi256Hex(index, isLight: false);

    private static string Ansi256Hex(byte index, bool isLight)
    {
        if (index < 16) return Ansi16Hex(index, isLight);
        if (index <= 231)
        {
            int i = index - 16;
            int r = i / 36;
            int g = (i / 6) % 6;
            int b = i % 6;
            return $"#{Scale(r):X2}{Scale(g):X2}{Scale(b):X2}";
        }
        int gray = 8 + (index - 232) * 10;
        return $"#{gray:X2}{gray:X2}{gray:X2}";

        static string Scale(int v) => v == 0 ? "00" : (v * 40).ToString("x2");
    }

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}