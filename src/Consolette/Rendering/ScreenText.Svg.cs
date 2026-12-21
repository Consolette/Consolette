using System.Globalization;
using System.Net;
using System.Text;

namespace Consolette.Rendering;

// A drawn buffer as an SVG picture. Letters stay text, so they are sharp in every size and can be searched and copied.
// Lines, blocks and dots are drawn as shapes: with them it does not matter which font the reader has.
public static partial class ScreenText
{
    private const int CellWidth = 9, CellHeight = 18, FontSize = 15, Baseline = 13, Edge = 18, Bar = 34;
    private const string Font = "font-family=\"Menlo,Consolas,'DejaVu Sans Mono','Liberation Mono',monospace\"";

    /// <summary>
    /// A picture of a terminal window as SVG. With a title it has a title bar. Links to web pages stay links, and every text
    /// is escaped.
    /// </summary>
    public static string Svg(ScreenBuffer buffer, UiTheme theme, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(theme);
        int rows = buffer.Height;
        while (rows > 0 && End(buffer, rows - 1) == 0) rows--;

        var shapes = new SvgShapes();
        var words = new StringBuilder();
        for (int row = 0; row < rows; row++) SvgRow(buffer, row, theme, shapes, words);

        StringBuilder svg = SvgWindow(buffer.Width, rows, theme, title);
        shapes.AppendTo(svg);
        if (words.Length > 0) svg.Append($"<g {Words(theme)}>\n").Append(words).Append("</g>\n");
        return svg.Append("</g>\n</svg>\n").ToString();
    }

    /// <summary>What all words of a picture have in common.</summary>
    private static string Words(UiTheme theme) => $"{Font} font-size=\"{FontSize}\" fill=\"{Hex(theme.Text, theme)}\" xml:space=\"preserve\"";

    /// <summary>The window around a picture, up to the group that everything in it goes into. <paramref name="look"/> are rules of CSS.</summary>
    private static StringBuilder SvgWindow(int columns, int rows, UiTheme theme, string? title, string look = "")
    {
        int top = title is null ? 0 : Bar, width = columns * CellWidth + 2 * Edge, height = rows * CellHeight + 2 * Edge + top;
        string page = Hex(PageColor(theme), theme), line = Hex(theme.Border, theme);
        var svg = new StringBuilder(4096);
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" role=\"img\">\n");
        svg.Append($"<title>{Xml(string.IsNullOrEmpty(title) ? "Output of a console program" : title)}</title>\n");
        if (look.Length > 0) svg.Append("<style>\n").Append(look).Append("</style>\n");
        svg.Append($"<rect x=\".5\" y=\".5\" width=\"{width - 1}\" height=\"{height - 1}\" rx=\"9\" fill=\"{page}\" stroke=\"{line}\" stroke-opacity=\".6\"/>\n");
        if (title is not null)
        {
            svg.Append($"<path d=\"M1 {Bar - .5:0.#}H{width - 1}\" stroke=\"{line}\" stroke-opacity=\".6\"/>\n".Replace(',', '.'));
            UiColor[] dots = [theme.Accent, theme.Secondary, theme.Success];
            for (int i = 0; i < 3; i++) svg.Append($"<circle cx=\"{Edge + 4 + i * 16}\" cy=\"{Bar / 2}\" r=\"4\" fill=\"{Hex(dots[i], theme)}\"/>");
            string shown = RowKit.Shorten(title, Math.Max(1, (width - 160) / 8));
            svg.Append($"\n<text x=\"{width / 2}\" y=\"{Bar / 2 + 5}\" text-anchor=\"middle\" {Font} font-size=\"13\" fill=\"{Hex(theme.Muted, theme)}\">{Xml(shown)}</text>\n");
        }

        return svg.Append($"<g transform=\"translate({Edge} {Edge + top})\">\n");
    }

    private static void SvgRow(ScreenBuffer buffer, int row, UiTheme theme, SvgShapes shapes, StringBuilder words)
    {
        int end = End(buffer, row);
        for (int column = 0; column < end;)
        {
            UiStyle style = buffer.ReadCell(column, row).Style;
            int stop = column + 1;
            while (stop < end && (buffer.ReadCell(stop, row) is var next && (next.IsContinuation || next.Style == style))) stop++;

            (UiColor front, UiColor back) = Colors(style, theme, words: false);
            string ink = Hex(front, theme), opacity = style.IsDim ? ".65" : "1";
            if (back.Kind != ColorKind.None) shapes.Back(Hex(back, theme), column, row, stop - column);

            // Words with one space between them are one text. Shapes, wide characters and larger gaps end it.
            var text = new StringBuilder();
            int start = column;
            for (int x = column; x <= stop; x++)
            {
                Cell cell = x < stop ? buffer.ReadCell(x, row) : default;
                bool wide = x + 1 < buffer.Width && buffer.ReadCell(x + 1, row).IsContinuation;
                bool blank = x == stop || cell.Rune.Value is 0 or ' ';
                bool shape = !blank && shapes.Add(cell.Rune.Value, ink, opacity, x, row);
                bool gap = blank && (x == stop || text.Length == 0 || text[^1] == ' ');
                if (shape || gap || wide || cell.IsContinuation)
                {
                    SvgText(words, text, start, row, style, theme, back);
                    if (wide && !shape && !blank)
                    {
                        cell.AppendTo(text);
                        SvgText(words, text, x, row, style, theme, back, 2);
                    }

                    start = x + 1;
                    continue;
                }

                if (text.Length == 0) start = x;
                cell.AppendTo(text);
            }

            column = stop;
        }
    }

    /// <summary>Writes one text at its place, exactly as wide as its columns, and empties it.</summary>
    private static void SvgText(StringBuilder words, StringBuilder text, int column, int row, UiStyle style, UiTheme theme, UiColor back, int columns = 0)
    {
        string content = text.ToString().TrimEnd(' ');
        text.Clear();
        if (content.Length == 0) return;
        if (columns == 0) columns = CharacterWidth.Width(content);
        words.Append(CultureInfo.InvariantCulture, $"<text x=\"{column * CellWidth}\" y=\"{row * CellHeight + Baseline}\" textLength=\"{columns * CellWidth}\" lengthAdjust=\"spacingAndGlyphs\"");
        if (!style.WithoutLink.IsEmpty)
        {
            string ink = Hex(Colors(style, theme, content.Any(char.IsLetterOrDigit)).Front, theme);
            if (ink != Hex(theme.Text, theme)) words.Append($" fill=\"{ink}\"");
            if (style.IsBold) words.Append(" font-weight=\"700\"");
            if (style.IsItalic) words.Append(" font-style=\"italic\"");
            if (style.IsDim) words.Append(" opacity=\".65\"");
            if (LinesOf(style) is { Length: > 0 } lines) words.Append($" text-decoration=\"{lines}\"");
        }

        words.Append('>').Append(Xml(content)).Append("</text>\n");
        // The link lies over the text: a program that knows no links still shows the text.
        if (style.LinkAddress is { } address && IsWebAddress(address))
            words.Append($"<a href=\"{Xml(address)}\"><rect x=\"{column * CellWidth}\" y=\"{row * CellHeight}\" width=\"{columns * CellWidth}\" height=\"{CellHeight}\" fill-opacity=\"0\"/></a>\n");
    }

    /// <summary>Text for XML: signs are escaped, and characters that XML does not know are replaced.</summary>
    private static string Xml(string text)
    {
        if (text.AsSpan().ContainsAnyInRange('\0', '\x1f') || text.AsSpan().ContainsAny('\uFFFE', '\uFFFF'))
            text = string.Concat(text.Select(c => c is < ' ' ? ' ' : c is '\uFFFE' or '\uFFFF' ? '\uFFFD' : c));
        return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }

    /// <summary>Collects the shapes of a picture, one path for every color.</summary>
    private sealed class SvgShapes
    {
        private enum Kind { Back, Fill, Light, Medium, Dark, Thin, Thick, Dot }

        private readonly Dictionary<(Kind Kind, string Color, string Opacity), StringBuilder> _paths = [];

        public void AppendTo(StringBuilder svg)
        {
            foreach (((Kind kind, string color, string opacity), StringBuilder path) in _paths.OrderBy(p => p.Key.Kind))
            {
                string look = kind switch
                {
                    Kind.Thin => $"fill=\"none\" stroke=\"{color}\" stroke-width=\"1.3\"",
                    Kind.Thick => $"fill=\"none\" stroke=\"{color}\" stroke-width=\"3\"",
                    Kind.Dot => $"fill=\"none\" stroke=\"{color}\" stroke-width=\"2.7\" stroke-linecap=\"round\"",
                    Kind.Light => $"fill=\"{color}\" fill-opacity=\".25\"",
                    Kind.Medium => $"fill=\"{color}\" fill-opacity=\".5\"",
                    Kind.Dark => $"fill=\"{color}\" fill-opacity=\".75\"",
                    _ => $"fill=\"{color}\" shape-rendering=\"crispEdges\"",
                };
                if (opacity != "1") look += $" opacity=\"{opacity}\"";
                svg.Append($"<path {look} d=\"").Append(path).Append("\"/>\n");
            }
        }

        private StringBuilder Path(Kind kind, string color, string opacity = "1")
        {
            if (!_paths.TryGetValue((kind, color, opacity), out StringBuilder? path)) _paths[(kind, color, opacity)] = path = new StringBuilder();
            return path;
        }

        private static void Box(StringBuilder path, double x, double y, double width, double height) =>
            path.Append(CultureInfo.InvariantCulture, $"M{x:0.##} {y:0.##}h{width:0.##}v{height:0.##}h{-width:0.##}z");

        // The last flat line and where its end stands in the path.
        private (StringBuilder? Path, double X, double Y, int End, int Length) _last;

        private void Stroke(StringBuilder path, double x1, double y1, double x2, double y2)
        {
            bool flat = y1 == y2 && x1 < x2;
            if (flat && _last.Path == path && _last.X == x1 && _last.Y == y1 && _last.Length == path.Length) path.Length = _last.End; // the same line goes on
            else path.Append(CultureInfo.InvariantCulture, $"M{x1:0.##} {y1:0.##}");
            int end = path.Length;
            if (flat) path.Append(CultureInfo.InvariantCulture, $"H{x2:0.##}");
            else path.Append(CultureInfo.InvariantCulture, $"L{x2:0.##} {y2:0.##}");
            _last = flat ? (path, x2, y2, end, path.Length) : default;
        }

        public void Back(string color, int column, int row, int columns) =>
            Box(Path(Kind.Back, color), column * CellWidth, row * CellHeight, columns * CellWidth, CellHeight);

        /// <summary>Draws a line, a block or a dot. False for every other character.</summary>
        public bool Add(int rune, string color, string opacity, int column, int row)
        {
            double x = column * CellWidth, y = row * CellHeight;
            const double W = CellWidth, H = CellHeight;
            if (rune is >= 0x2800 and <= 0x28FF)
            {
                if (rune == 0x2800) return true;
                StringBuilder dots = Path(Kind.Dot, color, opacity);
                ReadOnlySpan<int> bits = [0x01, 0x08, 0x02, 0x10, 0x04, 0x20, 0x40, 0x80];
                for (int i = 0; i < 8; i++)
                {
                    if ((rune & bits[i]) != 0) dots.Append(CultureInfo.InvariantCulture, $"M{x + W / 4 + i % 2 * W / 2:0.##} {y + H / 8 + i / 2 * H / 4:0.##}h0");
                }

                return true;
            }

            if (rune is >= 0x2580 and <= 0x259F)
            {
                Kind kind = rune switch { 0x2591 => Kind.Light, 0x2592 => Kind.Medium, 0x2593 => Kind.Dark, _ => Kind.Fill };
                StringBuilder block = Path(kind, color, opacity);
                switch (rune)
                {
                    case 0x2580: Box(block, x, y, W, H / 2); break;
                    case >= 0x2581 and <= 0x2588: Box(block, x, y + H - (rune - 0x2580) * H / 8, W, (rune - 0x2580) * H / 8); break;
                    case >= 0x2589 and <= 0x258F: Box(block, x, y, (0x2590 - rune) * W / 8, H); break;
                    case 0x2590: Box(block, x + W / 2, y, W / 2, H); break;
                    case 0x2594: Box(block, x, y, W, H / 8); break;
                    case 0x2595: Box(block, x + W * 7 / 8, y, W / 8, H); break;
                    case >= 0x2596:
                        // Upper left, upper right, lower left and lower right quarter.
                        int quarters = "\x04\x08\x01\x0D\x09\x07\x0B\x02\x06\x0E"[rune - 0x2596];
                        for (int i = 0; i < 4; i++)
                        {
                            if ((quarters >> i & 1) != 0) Box(block, x + i % 2 * W / 2, y + i / 2 * H / 2, W / 2, H / 2);
                        }

                        break;
                    default: Box(block, x, y, W, H); break;
                }

                return true;
            }

            return rune is >= 0x2500 and <= 0x257F && Lines((char)rune, color, opacity, x, y);
        }

        private bool Lines(char glyph, string color, string opacity, double x, double y)
        {
            const double W = CellWidth, H = CellHeight, Apart = 2;
            double cx = x + W / 2, cy = y + H / 2;
            StringBuilder Pen(int weight) => Path(weight == 2 ? Kind.Thick : Kind.Thin, color, opacity);

            // Dashes: how many in one character, and if the line stands.
            (int dashes, bool stands, int weight) = glyph switch
            {
                '╌' => (2, false, 1),
                '╍' => (2, false, 2),
                '┄' => (3, false, 1),
                '┅' => (3, false, 2),
                '┈' => (4, false, 1),
                '┉' => (4, false, 2),
                '╎' => (2, true, 1),
                '╏' => (2, true, 2),
                '┆' => (3, true, 1),
                '┇' => (3, true, 2),
                '┊' => (4, true, 1),
                '┋' => (4, true, 2),
                _ => (0, false, 0),
            };
            if (dashes > 0)
            {
                double step = (stands ? H : W) / dashes, length = step * 0.55, gap = (step - length) / 2;
                for (int i = 0; i < dashes; i++)
                {
                    if (stands) Stroke(Pen(weight), cx, y + i * step + gap, cx, y + i * step + gap + length);
                    else Stroke(Pen(weight), x + i * step + gap, cy, x + i * step + gap + length, cy);
                }

                return true;
            }

            if (glyph is '╱' or '╲' or '╳')
            {
                if (glyph != '╲') Stroke(Pen(1), x, y + H, x + W, y);
                if (glyph != '╱') Stroke(Pen(1), x, y, x + W, y + H);
                return true;
            }

            if (glyph is '╭' or '╮' or '╰' or '╯')
            {
                double side = glyph is '╭' or '╰' ? x + W : x, end = glyph is '╭' or '╮' ? y + H : y;
                Pen(1).Append(CultureInfo.InvariantCulture, $"M{side:0.##} {cy:0.##}Q{cx:0.##} {cy:0.##} {cx:0.##} {cy + (end - cy) * .55:0.##}V{end:0.##}");
                return true;
            }

            if (BoxLines.Arms(glyph) is not { } arms) return false;
            (int up, int right, int down, int left) = arms;
            if (up == 0 && down == 0 && left == right && left is 1 or 2)
            {
                Stroke(Pen(left), x, cy, x + W, cy);
                return true;
            }

            // One arm: from the middle to the side. A double arm is two lines that end where the lines across begin.
            void Arm(int own, bool flat, int sign, int before, int after, int opposite)
            {
                if (own == 0) return;
                double far = sign * (flat ? W / 2 : H / 2);
                void Part(double from, double beside)
                {
                    if (flat) Stroke(Pen(own), cx + from, cy + beside, cx + far, cy + beside);
                    else Stroke(Pen(own), cx + beside, cy + from, cx + beside, cy + far);
                }

                if (own != 3)
                {
                    bool stop = before == 3 && after == 3 && opposite == 0;
                    double back = own == 2 || before == 2 || after == 2 ? 1.5 : 0.65; // closes the corner
                    Part(stop ? sign * Apart : opposite != 0 || (before == 0 && after == 0) || before == 3 || after == 3 ? 0 : -sign * back, 0);
                    return;
                }

                double Start(int near, int other) => near == 3 ? sign * Apart : other == 3 ? -sign * (Apart + 0.65) : 0;
                Part(Start(before, after), -Apart);
                Part(Start(after, before), Apart);
            }

            Arm(right, true, 1, up, down, left);
            Arm(left, true, -1, up, down, right);
            Arm(down, false, 1, left, right, up);
            Arm(up, false, -1, left, right, down);
            return true;
        }
    }
}
