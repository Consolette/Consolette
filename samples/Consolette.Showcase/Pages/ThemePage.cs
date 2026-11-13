using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Theme switcher page — shows all available themes and their color palettes.
/// </summary>
public sealed class ThemePage : ShowcasePage
{
    public override string Name => "theme";
    public override string Title => "Themes";
    public override string Description => "Switch between Aurora, Ember, Lagoon and Classic";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, "themes", t.HeadingStyle);
        row++;
        buffer.WriteText(col, row, "Switch themes with ThemeManager.Use(UiThemes.X) or from the menu.", t.MutedStyle);
        row += 3;

        var themes = new (string Name, UiTheme Theme)[]
        {
            ("Aurora", UiThemes.Aurora),
            ("Ember", UiThemes.Ember),
            ("Lagoon", UiThemes.Lagoon),
            ("Classic", UiThemes.Classic),
        };

        foreach (var (name, theme) in themes)
        {
            if (row + 3 >= buffer.Height) break;

            bool isCurrent = ReferenceEquals(theme, ThemeManager.Current);
            string label = isCurrent ? $"> {name}" : $"  {name}";
            buffer.WriteText(col, row, label, isCurrent ? t.AccentStyle : t.TextStyle);
            row++;

            // Color palette preview
            buffer.WriteText(col + 2, row, "Accent: ", t.MutedStyle);
            buffer.WriteText(col + 10, row, "█████", UiStyle.Plain.WithForeground(theme.Accent));

            buffer.WriteText(col + 18, row, "Success: ", t.MutedStyle);
            buffer.WriteText(col + 27, row, "█████", UiStyle.Plain.WithForeground(theme.Success));

            buffer.WriteText(col + 35, row, "Warning: ", t.MutedStyle);
            buffer.WriteText(col + 44, row, "█████", UiStyle.Plain.WithForeground(theme.Warning));

            buffer.WriteText(col + 52, row, "Error: ", t.MutedStyle);
            buffer.WriteText(col + 59, row, "█████", UiStyle.Plain.WithForeground(theme.Error));
            row += 2;
        }

        // Show current theme details
        if (row + 6 < buffer.Height)
        {
            buffer.WriteText(col, row++, "current theme details", t.HeadingStyle);
            row++;
            buffer.WriteText(col, row, $"Glyphs: {(t.Glyphs == ThemeGlyphs.Unicode ? "Unicode" : "ASCII")}", t.TextStyle); row++;
            buffer.WriteText(col, row, $"Mode: {(t.IsLight ? "Light" : "Dark")}", t.TextStyle); row++;
        }
    }
}
