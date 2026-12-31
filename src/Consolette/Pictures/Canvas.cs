using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A drawing of pixels, lines and shapes: <c>new Canvas(40, 20).Line(0, 0, 39, 19).Circle(20, 10, 6, "orange")</c>.
/// A pixel is a square; x goes to the right and y goes down, both from 0. The canvas keeps the shapes and not only their
/// pixels, so lines stay thin in a narrow window and get finer in a finer look. A terminal that can draw real pixels gets
/// smooth lines and circles, all others get blocks of the same size. <see cref="Style"/> always uses characters.
/// </summary>
public sealed partial class Canvas : UiBlock<Canvas>
{
    private readonly int _width, _height;
    private readonly List<Action<Shapes>> _shapes = [];
    private readonly List<(int X, int Y, StyledLine Text)> _texts = [];
    private PixelStyle? _style;
    private bool _expand;
    private int _rows;

    /// <summary>An empty canvas of this many pixels.</summary>
    public Canvas(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        (_width, _height) = (width, height);
    }

    /// <summary>Colors one pixel.</summary>
    public Canvas Pixel(int x, int y, Ink ink = default) => Draw(r => r.Area(x, y, 1, 1, ink));

    /// <summary>Makes one pixel empty again.</summary>
    public Canvas Erase(int x, int y) => Erase(x, y, 1, 1);

    /// <summary>Makes a rectangle empty again.</summary>
    public Canvas Erase(int x, int y, int width, int height) => Draw(r => r.Area(x, y, width, height, null));

    /// <summary>Draws a line from one pixel to another.</summary>
    public Canvas Line(int x1, int y1, int x2, int y2, Ink ink = default) => Path(ink, (x1, y1), (x2, y2));

    /// <summary>Draws a line through several points.</summary>
    public Canvas Path(Ink ink, params (int X, int Y)[] points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Length == 0) return this;
        (int left, int top, int right, int bottom) = (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
        return Draw(r =>
        {
            r.Within(left, top, right, bottom);
            for (int i = 1; i < points.Length; i++) r.Line(points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y, ink);
        });
    }

    /// <summary>Draws the edge of a rectangle.</summary>
    public Canvas Rect(int x, int y, int width, int height, Ink ink = default)
    {
        if (width < 1 || height < 1) return this;
        double right = x + width - 1.0, bottom = y + height - 1.0;
        return Draw(r =>
        {
            r.Within(x, y, right, bottom);
            r.Line(x, y, right, y, ink);
            r.Line(x, bottom, right, bottom, ink);
            r.Line(x, y, x, bottom, ink);
            r.Line(right, y, right, bottom, ink);
        });
    }

    /// <summary>Draws the edge of a circle around a pixel.</summary>
    public Canvas Circle(int x, int y, int radius, Ink ink = default) => Draw(r => r.Ellipse(x, y, Math.Abs((double)radius), ink, filled: false));

    /// <summary>Draws a filled circle around a pixel.</summary>
    public Canvas Disc(int x, int y, int radius, Ink ink = default) => Draw(r => r.Ellipse(x, y, Math.Abs((double)radius), ink, filled: true));

    /// <summary>Colors the whole canvas.</summary>
    public Canvas Fill(Ink ink) => Fill(0, 0, _width, _height, ink);

    /// <summary>Colors a rectangle.</summary>
    public Canvas Fill(int x, int y, int width, int height, Ink ink = default) => Draw(r => r.Area(x, y, width, height, ink));

    /// <summary>Draws a curve: the function gives the y of every x.</summary>
    public Canvas Curve(Func<double, double> y, Ink ink = default)
    {
        ArgumentNullException.ThrowIfNull(y);
        return Draw(r => r.Curve(y, ink));
    }

    /// <summary>Asks a function for the color of every pixel. <see cref="UiColor.None"/> leaves a pixel as it is.</summary>
    public Canvas Paint(Func<int, int, UiColor> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        return Draw(r => r.Paint(color));
    }

    /// <summary>Writes a text that begins at a pixel. Its letters are always one character big.</summary>
    public Canvas Text(int x, int y, StyledLine text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _texts.Add((x, y, text.InOneRow()));
        return this;
    }

    /// <summary>Applies a preset from <see cref="PixelStyles"/>.</summary>
    public Canvas Style(PixelStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Uses the whole width, also when the canvas is smaller.</summary>
    public Canvas Expand(bool expand = true)
    {
        _expand = expand;
        return this;
    }

    /// <summary>Sets the largest height in rows. The canvas becomes smaller as a whole.</summary>
    public Canvas MaxHeight(int rows)
    {
        _rows = Math.Max(1, rows);
        return this;
    }

    private Canvas Draw(Action<Shapes> shape)
    {
        _shapes.Add(shape);
        return this;
    }

    private protected override bool IsAscii => _style?.Ascii == true;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        PixelStyle style = theme.Glyphs == ThemeGlyphs.Ascii ? PixelStyles.Ascii : _style ?? PixelStyles.HalfBlocks;
        int rows = height > 0 && _rows > 0 ? Math.Min(height, _rows) : Math.Max(height, _rows);
        (int columns, rows, double across, double down) = PixelMap.Fit(_width, _height, width, rows, _expand, style);
        var map = new PixelMap((int)Math.Ceiling(Math.Round(_width * across, 6)), (int)Math.Ceiling(Math.Round(_height * down, 6)));
        var raster = new Raster(map, _width, _height, across, down, theme);
        foreach (Action<Shapes> shape in _shapes) shape(raster);
        ScreenBuffer buffer = map.Draw(style, theme, columns);
        void WriteTexts(ScreenBuffer to, ScreenBuffer below)
        {
            foreach ((int x, int y, StyledLine text) in _texts) Write(to, below, (int)(x * across * style.Columns / style.Group.Across), (int)(y * down / style.Group.Down), text, theme);
        }

        bool isReal = _style is null && style.Shape == PixelShape.Half;
        byte[] Pixels(int w, int h) => RealPixels(w, h, columns, rows, across, theme);
        if (isReal && PictureSheet.Place(columns, rows, Pixels, to => WriteTexts(to, buffer)) is { } sharp) return sharp;
        WriteTexts(buffer, buffer);
        if (isReal && WindowPictures.IsPossible) buffer = Marked();
        List<Row> all = RowKit.FromBuffer(buffer);
        // An empty canvas keeps its size, so what stands beside it does not jump.
        if (all.Count > 0 && all[^1].Columns() < columns) all[^1].Pad(columns);
        return all;

        ScreenBuffer Marked()
        {
            var notes = new Notes(_width, _height, theme);
            notes.Add(columns);
            notes.Add(rows);
            foreach (Action<Shapes> shape in _shapes) shape(notes);
            ScreenBuffer? texts = null;
            if (_texts.Count > 0) WriteTexts(texts = ScreenBuffer.Create(columns, rows), ScreenBuffer.Create(columns, rows));
            return new PictureMark(buffer, texts, notes.Value, Pixels).Marked;
        }
    }

    /// <summary>
    /// The canvas for its place of <paramref name="width"/> × <paramref name="height"/> real pixels. It is drawn twice as
    /// large and made smaller, so that lines and circles have smooth edges.
    /// </summary>
    private byte[] RealPixels(int width, int height, int columns, int rows, double scale, UiTheme theme)
    {
        const int Fine = 2;
        double size = scale * Math.Min((double)width / columns, height / (2.0 * rows)) * Fine;
        var map = new PixelMap((int)Math.Ceiling(Math.Round(_width * size, 6)), (int)Math.Ceiling(Math.Round(_height * size, 6)));
        // A line is not as thick as a pixel of the canvas, but it must be easy to see.
        var raster = new Raster(map, _width, _height, size, size, theme, pen: Math.Max(3, (int)Math.Round(size * 0.35)));
        foreach (Action<Shapes> shape in _shapes) shape(raster);
        return map.Pixels(width, height, Fine);
    }

    /// <summary>
    /// Writes a text over the pixels. Where all pixels in <paramref name="below"/> behind a letter have one color, it stays behind it.
    /// </summary>
    private static void Write(ScreenBuffer buffer, ScreenBuffer below, int column, int row, StyledLine text, UiTheme theme)
    {
        foreach (TextSegment part in text.Row(theme, theme.TextStyle))
        {
            for (int i = 0; i < part.Text.Length;)
            {
                int length = CharacterWidth.NextCluster(part.Text.AsSpan(i), out int wide);
                Cell behind = below.ReadCell(column, row);
                UiStyle style = behind.Rune.Value == '█' && part.Style.Background.Kind == ColorKind.None ? part.Style.On(behind.Style.Foreground) : part.Style;
                if (column >= 0 && column + wide <= buffer.Width) buffer.WriteText(column, row, part.Text.Substring(i, length), style);
                column += wide;
                i += length;
            }
        }
    }

    /// <summary>Turns shapes into the pixels of a map, which can be smaller or finer than the canvas.</summary>
    private sealed class Raster(PixelMap map, int width, int height, double across, double down, UiTheme theme, int pen = 1) : Shapes
    {
        // The first and the last pixel of the canvas are the first and the last pixel of the map.
        // A thick pen draws through the middle of the pixels instead, so that nothing of it is outside.
        private readonly double _stretchX = pen > 1 ? across : width > 1 ? (map.Width - 1.0) / (width - 1) : 1;
        private readonly double _stretchY = pen > 1 ? down : height > 1 ? (map.Height - 1.0) / (height - 1) : 1;
        private readonly double _middle = pen > 1 ? 0.5 : 0;

        // Whole numbers, but as double: a shape can be much larger than the canvas. Only what is on the map is walked through.
        private double X(double x) => Math.Round((x + _middle) * _stretchX, MidpointRounding.AwayFromZero);

        private double Y(double y) => Math.Round((y + _middle) * _stretchY, MidpointRounding.AwayFromZero);

        // The rectangle around the shape, in pixels of the map: a gradient flows from its upper left to its lower right corner.
        private double _start, _way = 1;

        /// <summary>Says how large the next shape is, for gradients.</summary>
        public override void Within(double left, double top, double right, double bottom) =>
            (_start, _way) = (left * _stretchX + top * _stretchY, Math.Max(1, (right - left) * _stretchX + (bottom - top) * _stretchY));

        private void Put(int x, int y, Ink? ink) =>
            map[x, y] = ink is { } color ? color.At(Math.Clamp((x + y - _start) / _way, 0, 1), theme) : UiColor.None;

        /// <summary>A point of a line: one pixel, or a round dot from a thick pen.</summary>
        private void Dot(double column, double row, Ink ink)
        {
            if (column < -pen || row < -pen || column > map.Width + pen || row > map.Height + pen) return;
            int x = (int)column, y = (int)row;
            if (pen < 2)
            {
                Put(x, y, ink);
                return;
            }

            for (int dy = 0; dy < pen; dy++)
            {
                for (int dx = 0; dx < pen; dx++)
                {
                    double fromX = dx - (pen - 1) / 2.0, fromY = dy - (pen - 1) / 2.0;
                    if (fromX * fromX + fromY * fromY <= pen * pen / 4.0) Put(x + dx - pen / 2, y + dy - pen / 2, ink);
                }
            }
        }

        public override void Area(int x, int y, int wide, int high, Ink? ink)
        {
            if (wide < 1 || high < 1) return;
            Within(x, y, x + wide - 1.0, y + high - 1.0);
            int left = (int)Math.Floor(x * across), right = Math.Max(left, (int)(Math.Ceiling((x + (double)wide) * across - 1e-6) - 1));
            int top = (int)Math.Floor(y * down), bottom = Math.Max(top, (int)(Math.Ceiling((y + (double)high) * down - 1e-6) - 1));
            for (int py = Math.Max(0, top); py <= Math.Min(bottom, map.Height - 1); py++)
            {
                for (int px = Math.Max(0, left); px <= Math.Min(right, map.Width - 1); px++) Put(px, py, ink);
            }
        }

        public override void Line(double x1, double y1, double x2, double y2, Ink ink)
        {
            double x = X(x1), y = Y(y1), wide = X(x2) - x, high = Y(y2) - y, steps = Math.Max(Math.Abs(wide), Math.Abs(high));
            double first = 0, last = steps;
            Clip(x, wide, map.Width);
            Clip(y, high, map.Height);
            for (double i = first; i <= last; i++)
            {
                double way = steps == 0 ? 0 : i / steps;
                Dot(Math.Round(x + wide * way, MidpointRounding.AwayFromZero), Math.Round(y + high * way, MidpointRounding.AwayFromZero), ink);
            }

            // Leaves out the steps that are before the map or behind it.
            void Clip(double start, double way, int size)
            {
                if (way == 0) return;
                double one = (-pen - start) / way * steps, other = (size + pen - start) / way * steps;
                first = Math.Max(first, Math.Floor(Math.Min(one, other)));
                last = Math.Min(last, Math.Ceiling(Math.Max(one, other)));
            }
        }

        public override void Ellipse(double x, double y, double radius, Ink ink, bool filled)
        {
            double cx = X(x), cy = Y(y), rx = radius * _stretchX, ry = radius * _stretchY;
            Within(x - radius * 0.7, y - radius * 0.7, x + radius * 0.7, y + radius * 0.7); // the corners of a circle are not there
            if (filled)
            {
                for (double dy = Math.Max(-Math.Round(ry), -cy); dy <= Math.Min(Math.Round(ry), map.Height - 1 - cy); dy++)
                {
                    double half = Math.Round(rx * Math.Sqrt(Math.Max(0, 1 - dy * dy / Math.Max(0.25, (ry + 0.3) * (ry + 0.3)))));
                    for (double dx = Math.Max(-half, -cx); dx <= Math.Min(half, map.Width - 1 - cx); dx++) Put((int)(cx + dx), (int)(cy + dy), ink);
                }

                return;
            }

            // Column by column where the edge is flat, row by row where it is steep: a thin line without holes.
            double flat = rx <= 0 && ry <= 0 ? 0 : rx * rx / Math.Sqrt(rx * rx + ry * ry), steep = rx <= 0 && ry <= 0 ? 0 : ry * ry / Math.Sqrt(rx * rx + ry * ry);
            (double near, double far) = Distances(cx, map.Width);
            for (double dx = near; dx <= Math.Min(far, Math.Ceiling(flat)); dx++) Four(cx, cy, dx, rx <= 0 ? ry : ry * Math.Sqrt(Math.Max(0, 1 - dx * dx / (rx * rx))), ink);
            (near, far) = Distances(cy, map.Height);
            for (double dy = near; dy <= Math.Min(far, Math.Ceiling(steep) - 1); dy++) Four(cx, cy, ry <= 0 ? rx : rx * Math.Sqrt(Math.Max(0, 1 - dy * dy / (ry * ry))), dy, ink);
        }

        /// <summary>How far the nearest and the farthest pixel of the map are from the middle of a circle.</summary>
        private (double Near, double Far) Distances(double middle, int size) =>
            (Math.Max(0, Math.Max(-pen - middle, middle - size - pen)), Math.Max(middle + pen, size + pen - middle));

        private void Four(double cx, double cy, double dx, double dy, Ink ink)
        {
            double x = Math.Round(dx, MidpointRounding.AwayFromZero), y = Math.Round(dy, MidpointRounding.AwayFromZero);
            Dot(cx + x, cy + y, ink);
            Dot(cx - x, cy + y, ink);
            Dot(cx + x, cy - y, ink);
            Dot(cx - x, cy - y, ink);
        }

        private const double Endless = 100_000;

        public override void Curve(Func<double, double> curve, Ink ink)
        {
            Within(0, 0, width - 1, 0);
            double before = double.NaN;
            for (int px = 0; px < map.Width; px++)
            {
                double y = (curve(px / _stretchX - _middle) + _middle) * _stretchY;
                if (!double.IsFinite(y))
                {
                    before = double.NaN;
                    continue;
                }

                // From far below to far above is no line: the curve has no value between them, as 1 / x at 0.
                if (Math.Abs(y) > Endless && Math.Abs(before) > Endless) before = double.NaN;
                double row = Math.Round(y), last = double.IsNaN(before) ? row : Math.Round(before);
                Dot(px, row, ink);
                // A steep curve has a gap between two columns. Half of it belongs to each of them.
                double end = Math.Min(Math.Max(row, last) - 1, map.Height + pen);
                for (double py = Math.Max(Math.Min(row, last) + 1, -pen); py <= end; py++) Dot(Math.Abs(py - last) <= Math.Abs(row - py) ? px - 1 : px, py, ink);
                before = y;
            }
        }

        public override void Paint(Func<int, int, UiColor> color)
        {
            if (pen > 1)
            {
                // Every pixel of the canvas is asked once, however large the picture is.
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (color(x, y) is { Kind: not ColorKind.None } pixel) Area(x, y, 1, 1, pixel);
                    }
                }

                return;
            }

            for (int py = 0; py < map.Height; py++)
            {
                for (int px = 0; px < map.Width; px++)
                {
                    UiColor pixel = color(Math.Min(width - 1, (int)(px / across)), Math.Min(height - 1, (int)(py / down)));
                    if (pixel.Kind != ColorKind.None) map[px, py] = pixel;
                }
            }
        }
    }
}
