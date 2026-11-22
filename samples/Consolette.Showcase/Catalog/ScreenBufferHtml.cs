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
    /// <summary>Converts a buffer to an HTML fragment (a pre element).</summary>
    public static string ToHtml(ScreenBuffer buffer, UiTheme theme)
    {
        var html = new StringBuilder();
        html.Append('<');
        html.Append("pre class=\"term\" style=\"");
        html.Append(Escape(PageBackground(theme)));
        html.Append("\">");

        int row = 0;
        while (row < buffer.Height)
        {
            int col = 0;
            UiStyle? runStyle = null;
            var runText = new StringBuilder();

            while (col < buffer.Width)
            {
                Cell cell = buffer.ReadCell(col, row);
                UiStyle style = cell.IsContinuation ? (runStyle ?? UiStyle.Plain) : cell.Style;
                string text = cell.Rune == default ? " " : cell.Rune.ToString();

                if (runStyle is null || !style.Equals(runStyle.Value))
                {
                    AppendRun(html, runText, runStyle);
                    runStyle = style;
                    runText.Clear();
                }
                runText.Append(text);
                col++;
            }
            AppendRun(html, runText, runStyle);
            html.Append("\n");
            row++;
        }

        html.Append("</");
        html.Append("pre>");
        return html.ToString();
    }

    private static void AppendRun(StringBuilder html, StringBuilder text, UiStyle? style)
    {
        if (text.Length == 0) return;
        if (style is null || style.Equals(UiStyle.Plain))
        {
            html.Append(Escape(text.ToString()));
            return;
        }
        html.Append('<');
        html.Append("span style=\"");
        html.Append(Escape(Attribute(style.Value)));
        html.Append("\">");
        html.Append(Escape(text.ToString()));
        html.Append("</");
        html.Append("span>");
    }

    /// <summary>Inline CSS for a style, with the terminal-default text color from the theme.</summary>
    internal static string Attribute(UiStyle style)
    {
        var css = new StringBuilder();
        UiColor fg = style.Foreground;
        UiColor bg = style.Background;
        if (fg.Kind == ColorKind.None)
        {
            // Terminal default text color: pick a color that reads on the page background.
            css.Append("color:");
            css.Append(DefaultTextHex());
            css.Append(';');
        }
        else
        {
            css.Append("color:");
            css.Append(ColorCss(fg));
            css.Append(';');
        }

        if (bg.Kind != ColorKind.None)
        {
            css.Append("background:");
            css.Append(ColorCss(bg));
            css.Append(';');
        }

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
        "color:" + ColorCss(theme.Text) + ";";

    private static string DefaultTextHex() => "#e6edf3";

    /// <summary>Maps a UiColor to CSS. Ansi16 uses a fixed palette, Ansi256 a generated table, Rgb directly.</summary>
    internal static string ColorCss(UiColor color)
    {
        return color.Kind switch
        {
            ColorKind.Ansi16 => Ansi16Hex(color.Index),
            ColorKind.Ansi256 => Ansi256Hex(color.Index),
            ColorKind.Rgb => $"#{color.R:X2}{color.G:X2}{color.B:X2}",
            _ => "#e6edf3",
        };
    }

    private static readonly string[] Ansi16Palette =
    [
        "#000000", "#c91b00", "#00d700", "#d7d700", "#0000ee", "#d700d7", "#00d7d7", "#d0d0d0",
        "#808080", "#ff6c60", "#5afd5a", "#fefdc2", "#5c5cff", "#ff77ff", "#6affff", "#ffffff",
    ];

    private static string Ansi16Hex(byte index) => Ansi16Palette[index & 0x0F];

    private static string Ansi256Hex(byte index)
    {
        if (index < 16) return Ansi16Hex(index);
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