using System.Globalization;
using System.Text;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// The square logo for the website and the packages: the C of the banner in README.md, and a cursor that waits behind it.
/// --pictures draws it as icon.svg, and icon.png is a picture of that file with 256 × 256 pixels.
/// </summary>
public static class SquareLogo
{
    // One cell of the letter, where it begins, and how far the shadow stands behind it.
    private const int Cell = 44, Left = 40, Top = 67, Depth = 14;
    private const string Night = "#0b0f1a";

    /// <summary>The six columns of the letter with the colors of the banner, and the cursor. A box is x, y, width and height in cells.</summary>
    private static (string Color, double[][] Boxes)[] Parts =>
    [
        ("#5ee7d6", [[0, 1, 1, 6]]),
        ("#5fc5e9", [[1, 0, 1, 8]]),
        ("#64a4fa", [[2, 0, 1, 2], [2, 6, 1, 2]]),
        ("#9193fa", [[3, 0, 1, 2], [3, 6, 1, 2]]),
        ("#c183e3", [[4, 0, 1, 2], [4, 6, 1, 2]]),
        ("#f472b6", [[5, 0, 1, 2], [5, 6, 1, 2]]),
        ("#fbbf24", [[6.75, 6, 2.5, 2]]),
    ];

    public static string Svg
    {
        get
        {
            var svg = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 500 500\" role=\"img\">\n<title>Consolette</title>\n");
            svg.Append($"<rect width=\"500\" height=\"500\" rx=\"88\" fill=\"{Night}\"/>\n");
            foreach ((string color, double[][] boxes) in Parts) svg.Append($"<path fill=\"{color}\" fill-opacity=\".34\" d=\"{Path(boxes, Depth)}\"/>\n");
            // A thin line of the night stands between the letter and its shadow.
            svg.Append($"<path fill=\"{Night}\" stroke=\"{Night}\" stroke-width=\"8\" d=\"{Path(Parts.SelectMany(part => part.Boxes), 0)}\"/>\n");
            foreach ((string color, double[][] boxes) in Parts) svg.Append($"<path fill=\"{color}\" shape-rendering=\"crispEdges\" d=\"{Path(boxes, 0)}\"/>\n");
            return svg.Append("</svg>\n").ToString();
        }
    }

    private static string Path(IEnumerable<double[]> boxes, int moved) => string.Concat(boxes.Select(box =>
        string.Create(CultureInfo.InvariantCulture, $"M{Left + box[0] * Cell + moved} {Top + box[1] * Cell + moved}h{box[2] * Cell}v{box[3] * Cell}h-{box[2] * Cell}z")));
}
