using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Demonstrates all color modes: TrueColor, 256-color, 16-color ANSI, and NO_COLOR.
/// </summary>
public sealed class ColorModePage : ShowcasePage
{
    public override string Name => "colors";
    public override string Title => "Color Modes";
    public override string Description => "TrueColor, 256-color, 16-color ANSI, NO_COLOR fallback";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, "color modes", t.HeadingStyle);
        row++;
        buffer.WriteText(col, row, "Consolette adapts to the terminal's color capabilities.", t.MutedStyle);
        row += 3;

        // TrueColor demo
        if (row + 5 < buffer.Height)
        {
            buffer.WriteText(col, row++, "true color (24-bit)", t.HeadingStyle);
            row++;
            string trueColorDemo = "The quick brown fox";
            buffer.WriteText(col, row, trueColorDemo, UiStyle.Plain.WithForeground(UiColor.FromHex("#FF6B35")));
            row++;
            buffer.WriteText(col, row, "  gradient: ", t.MutedStyle);
            var colors = new[] { "#FF0000", "#FF7700", "#FFFF00", "#00FF00", "#0000FF", "#8B00FF" };
            int cx = col + 12;
            foreach (var hex in colors)
            {
                buffer.WriteText(cx, row, "███", UiStyle.Plain.WithForeground(UiColor.FromHex(hex)));
                cx += 4;
            }
            row += 2;
        }

        // 256-color demo
        if (row + 4 < buffer.Height)
        {
            buffer.WriteText(col, row++, "256-color palette", t.HeadingStyle);
            row++;
            buffer.WriteText(col, row, "Standard bright colors: ", t.MutedStyle);
            buffer.WriteText(col + 22, row, " ███ ███ ███ ███ ███ ███", 
                UiStyle.Plain.WithForeground(UiColor.Ansi256(196)));
            row += 2;
        }

        // 16-color demo
        if (row + 4 < buffer.Height)
        {
            buffer.WriteText(col, row++, "16-color ANSI", t.HeadingStyle);
            row++;
            buffer.WriteText(col, row, "Basic: ", t.MutedStyle);
            buffer.WriteText(col + 8, row, "black red green yellow blue magenta cyan white",
                UiStyle.Plain.WithForeground(UiColor.Ansi16(15)));
            row += 2;
        }

        // NO_COLOR demo
        if (row + 4 < buffer.Height)
        {
            buffer.WriteText(col, row++, "NO_COLOR (plain text)", t.HeadingStyle);
            row++;
            buffer.WriteText(col, row, "When NO_COLOR is set or output is redirected, all styling is stripped.", t.MutedStyle);
            row += 2;
        }

        // Current mode
        if (row + 3 < buffer.Height)
        {
            buffer.WriteText(col, row++, "current detection", t.HeadingStyle);
            row++;
            var mode = TerminalDetection.DetectColorMode(true);
            buffer.WriteText(col, row, $"Detected mode: {mode}", t.TextStyle);
            row++;
        }

        WriteHints(buffer, "q quit  Esc back");
    }
}
