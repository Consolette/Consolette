using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// The logo at the top of README.md, for a dark and for a light page: --pictures draws it too. It is a banner of the library without the window
/// around it. A light passes over it once, as with <c>Play()</c>.
/// </summary>
public static class ReadmeLogo
{
    public const string Text = "Consolette";

    // The size of a character in the pictures of the library.
    private const int CellWidth = 9, CellHeight = 18;

    // White on white takes the letters away, so the light is weaker there.
    public static IReadOnlyList<(string Name, string Svg)> All => [("logo-dark", Draw(UiThemes.Aurora, 0.85)), ("logo-light", Draw(UiThemes.Daybreak, 0.5))];

    private static string Draw(UiTheme theme, double brightness)
    {
        using IDisposable scope = ThemeManager.Use(theme);
        Banner banner = new Banner(Text).Style(BannerStyles.Depth with { Gradient = true });
        (int columns, int rows) = banner.Measure(100);
        int width = columns * CellWidth, height = rows * CellHeight, light = width / 4;

        XElement letters = XDocument.Parse(banner.ToSvg(100)).Root!.Elements().Last(e => e.Name.LocalName == "g");
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" role=\"img\">\n");
        svg.Append($"<title>{Text}</title>\n<style>\n");
        svg.Append(CultureInfo.InvariantCulture, $"#light{{transform:translateX(-{light * 2}px);animation:pass 1.6s .8s ease-in-out both}}\n");
        svg.Append(CultureInfo.InvariantCulture, $"@keyframes pass{{to{{transform:translateX({width + light}px)}}}}\n");
        svg.Append("@media (prefers-reduced-motion:reduce){#light{animation:none}}\n</style>\n");
        svg.Append("<defs>\n<linearGradient id=\"beam\"><stop stop-color=\"#fff\" stop-opacity=\"0\"/>");
        svg.Append(CultureInfo.InvariantCulture, $"<stop offset=\".5\" stop-color=\"#fff\" stop-opacity=\"{brightness}\"/>");
        svg.Append("<stop offset=\"1\" stop-color=\"#fff\" stop-opacity=\"0\"/></linearGradient>\n");
        svg.Append("<mask id=\"only\" style=\"mask-type:alpha\"><use href=\"#letters\"/></mask>\n</defs>\n<g id=\"letters\">\n");
        foreach (XElement shape in letters.Elements()) svg.Append(shape.ToString(SaveOptions.DisableFormatting).Replace(" xmlns=\"http://www.w3.org/2000/svg\"", "")).Append('\n');
        svg.Append("</g>\n");
        svg.Append(CultureInfo.InvariantCulture, $"<g mask=\"url(#only)\"><g transform=\"skewX(-20)\"><path id=\"light\" fill=\"url(#beam)\" d=\"M{height / 2} 0h{light}v{height}h-{light}z\"/></g></g>\n</svg>\n");
        return svg.ToString();
    }
}
