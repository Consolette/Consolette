using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Colored pixels and the way they become characters. A pixel without a color is empty. Canvas and Picture fill a map that
/// has exactly the pixels that the look can show, so a small window never cuts or smears anything.
/// </summary>
internal sealed class PixelMap
{
    private const string Quarters = " ▘▝▀▖▌▞▛▗▚▐▜▄▙▟█";
    private static readonly int[] Dots = [0x01, 0x08, 0x02, 0x10, 0x04, 0x20, 0x40, 0x80]; // left and right of the four rows

    private readonly UiColor[] _colors;

    public PixelMap(int width, int height)
    {
        (Width, Height) = (Math.Max(1, width), Math.Max(1, height));
        _colors = new UiColor[Width * Height];
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>For pictures: light and dark pixels become many or few dots, and black can stay empty.</summary>
    public bool Photo { get; init; }

    public UiColor this[int x, int y]
    {
        get => (uint)x < (uint)Width && (uint)y < (uint)Height ? _colors[y * Width + x] : UiColor.None;
        set
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height) _colors[y * Width + x] = value;
        }
    }

    /// <summary>
    /// The size of a drawing in characters and in pixels of the look. A pixel of the drawing is a square, one column wide and
    /// half a row high. It becomes smaller when the window is narrow, and larger with <paramref name="grow"/>.
    /// </summary>
    public static (int Columns, int Rows, double Across, double Down) Fit(int width, int height, int columns, int rows, bool grow, PixelStyle style)
    {
        double scale = Math.Min((double)columns / width, rows > 0 ? 2.0 * rows / height : double.MaxValue);
        if (!grow) scale = Math.Min(1, scale);
        (int across, int down) = style.Group;
        int wide = (int)Math.Ceiling(Math.Round(width * scale / style.Columns, 6)), high = (int)Math.Ceiling(Math.Round(height * scale / 2, 6));
        wide = Math.Clamp(wide, 1, Math.Max(1, columns / style.Columns));
        if (rows > 0) high = Math.Min(high, rows);
        return (wide * style.Columns, Math.Max(1, high), scale * across / style.Columns, scale * down / 2);
    }

    /// <summary>
    /// The map as red, green, blue and how solid it is, in the upper left corner of an empty picture. With
    /// <paramref name="fine"/>, each pixel is made of that many ones beside and below each other, so edges become smooth.
    /// </summary>
    public byte[] Pixels(int width, int height, int fine = 1)
    {
        var all = new byte[width * height * 4];
        for (int y = 0; y < Math.Min(height, Height / fine); y++)
        {
            for (int x = 0; x < Math.Min(width, Width / fine); x++)
            {
                int r = 0, g = 0, b = 0, count = 0;
                for (int i = 0; i < fine * fine; i++)
                {
                    UiColor color = _colors[(y * fine + i / fine) * Width + x * fine + i % fine];
                    if (color.Kind == ColorKind.None) continue;
                    var (pr, pg, pb) = color.ToRgb();
                    (r, g, b, count) = (r + pr, g + pg, b + pb, count + 1);
                }

                if (count == 0) continue;
                int at = (y * width + x) * 4;
                (all[at], all[at + 1], all[at + 2], all[at + 3]) = ((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(255 * count / (fine * fine)));
            }
        }

        return all;
    }

    /// <summary>Draws the pixels as characters.</summary>
    public ScreenBuffer Draw(PixelStyle style, UiTheme theme, int columns)
    {
        (int across, int down) = style.Group;
        int rows = (Height + down - 1) / down;
        var buffer = ScreenBuffer.Create(columns, rows);
        bool plain = PlainText.IsActive;
        bool[]? lit = Photo && style.Shape == PixelShape.Braille ? Lit(theme) : null;
        Span<UiColor> group = stackalloc UiColor[8];
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x * across < Width; x++)
            {
                int column = x * style.Columns;
                switch (style.Shape)
                {
                    case PixelShape.Half:
                        Half(buffer, x, y, this[x, 2 * y], this[x, 2 * y + 1], plain);
                        break;
                    case PixelShape.Quarter:
                        for (int i = 0; i < 4; i++) group[i] = this[2 * x + i % 2, 2 * y + i / 2];
                        Quarter(buffer, x, y, group[..4]);
                        break;
                    case PixelShape.Braille:
                        Braille(buffer, x, y, lit, theme);
                        break;
                    case PixelShape.HalfLetter:
                        Letter(buffer, x, y, this[x, 2 * y], this[x, 2 * y + 1], style, theme);
                        break;
                    case PixelShape.Letter:
                        Letter(buffer, x, y, this[x, y], this[x, y], style, theme);
                        break;
                    case PixelShape.Dot when this[x, y].Kind == ColorKind.None:
                        if (style.Unlit is { } unlit) buffer.WriteCell(column, y, unlit, theme.BorderStyle);
                        break;
                    default:
                        if (this[x, y] is { Kind: not ColorKind.None } color) buffer.WriteCell(column, y, style.Shape == PixelShape.Dot ? '●' : '█', color);
                        break;
                }
            }
        }

        return buffer;
    }

    private static void Half(ScreenBuffer buffer, int x, int y, UiColor top, UiColor bottom, bool plain)
    {
        bool above = top.Kind != ColorKind.None, below = bottom.Kind != ColorKind.None;
        if (above && below)
        {
            if (top == bottom || plain) buffer.WriteCell(x, y, '█', top); // without colors two pixels are one block
            else buffer.WriteCell(x, y, '▀', UiStyle.Plain.Color(top).On(bottom));
        }
        else if (above) buffer.WriteCell(x, y, '▀', top);
        else if (below) buffer.WriteCell(x, y, '▄', bottom);
    }

    private static void Quarter(ScreenBuffer buffer, int x, int y, ReadOnlySpan<UiColor> group)
    {
        int full = 0;
        for (int i = 0; i < 4; i++) full |= group[i].Kind != ColorKind.None ? 1 << i : 0;
        if (full == 0) return;
        if (full != 15 || (group[0] == group[1] && group[1] == group[2] && group[2] == group[3]))
        {
            buffer.WriteCell(x, y, Quarters[full], Average(group, full));
            return;
        }

        // Four colors, but a character has only two: the two that differ most collect the others.
        (int a, int b, double far) = (0, 1, -1);
        for (int i = 0; i < 4; i++)
        {
            for (int k = i + 1; k < 4; k++)
            {
                if (Distance(group[i], group[k]) is var d && d > far) (a, b, far) = (i, k, d);
            }
        }

        int front = 0;
        for (int i = 0; i < 4; i++) front |= i == a || (i != b && Distance(group[i], group[a]) <= Distance(group[i], group[b])) ? 1 << i : 0;
        buffer.WriteCell(x, y, Quarters[front], UiStyle.Plain.Color(Average(group, front)).On(Average(group, 15 & ~front)));
    }

    private void Braille(ScreenBuffer buffer, int x, int y, bool[]? lit, UiTheme theme)
    {
        int dots = 0, count = 0;
        Span<UiColor> group = stackalloc UiColor[8];
        for (int i = 0; i < 8; i++)
        {
            int px = 2 * x + i % 2, py = 4 * y + i / 2;
            group[i] = this[px, py];
            if (group[i].Kind == ColorKind.None || (lit is not null && !lit[py * Width + px])) continue;
            dots |= 1 << i;
            count++;
        }

        if (dots == 0) return;
        int glyph = 0x2800;
        for (int i = 0; i < 8; i++) glyph |= (dots >> i & 1) != 0 ? Dots[i] : 0;
        UiColor color = lit is null ? Main(group, dots) : Bright(Average(group, dots), count / 8.0, theme);
        buffer.WriteCell(x, y, new Rune(glyph), color);
    }

    private void Letter(ScreenBuffer buffer, int x, int y, UiColor top, UiColor bottom, PixelStyle style, UiTheme theme)
    {
        bool above = top.Kind != ColorKind.None, below = bottom.Kind != ColorKind.None;
        if (!above && !below) return;
        if (above != below)
        {
            buffer.WriteCell(x, y, above ? '\'' : '.', above ? top : bottom);
            return;
        }

        UiColor color = top == bottom ? top : Average([top, bottom], 3);
        string letters = style.Letters.Length > 1 ? style.Letters : " #";
        double light = Light(color);
        if (theme.IsLight) light = 1 - light; // on paper the ink is dark
        int index = (int)Math.Round(light * (letters.Length - 1));
        if (!Photo) index = Math.Max(index, letters.Length / 2); // a drawn line must be seen
        if (letters[index] != ' ') buffer.WriteCell(x, y, letters[index], Photo ? Bright(color, (index + 1.0) / letters.Length, theme) : color);
    }

    // ------------------------------------------------------------------ colors

    /// <summary>How light a color looks, from 0 to 1.</summary>
    public static double Light(UiColor color)
    {
        var (r, g, b) = color.ToRgb();
        return Math.Sqrt(0.299 * r * r + 0.587 * g * g + 0.114 * b * b) / 255;
    }

    /// <summary>
    /// A character with little ink looks darker than its color. The color gets lighter for that, so the ink gives the light and
    /// the color only the hue.
    /// </summary>
    private static UiColor Bright(UiColor color, double ink, UiTheme theme)
    {
        if (theme.IsLight || color.Kind != ColorKind.Rgb) return color;
        double most = Math.Max(1, (int)Math.Max(color.R, Math.Max(color.G, color.B)));
        double factor = Math.Min(255 / most, 1 / Math.Sqrt(Math.Max(0.1, ink)));
        return UiColor.Rgb((byte)(color.R * factor), (byte)(color.G * factor), (byte)(color.B * factor));
    }

    private static double Distance(UiColor a, UiColor b)
    {
        var (r1, g1, b1) = a.ToRgb();
        var (r2, g2, b2) = b.ToRgb();
        return 0.3 * (r1 - r2) * (r1 - r2) + 0.59 * (g1 - g2) * (g1 - g2) + 0.11 * (b1 - b2) * (b1 - b2);
    }

    private static UiColor Average(ReadOnlySpan<UiColor> colors, int which)
    {
        int r = 0, g = 0, b = 0, count = 0;
        UiColor first = UiColor.None;
        bool same = true;
        for (int i = 0; i < colors.Length; i++)
        {
            if ((which >> i & 1) == 0) continue;
            if (count == 0) first = colors[i];
            else same &= colors[i] == first;
            var (pr, pg, pb) = colors[i].ToRgb();
            (r, g, b, count) = (r + pr, g + pg, b + pb, count + 1);
        }

        return same || count == 0 ? first : UiColor.Rgb((byte)(r / count), (byte)(g / count), (byte)(b / count));
    }

    /// <summary>The color that most of the pixels have.</summary>
    private static UiColor Main(ReadOnlySpan<UiColor> colors, int which)
    {
        UiColor best = UiColor.None;
        int most = 0;
        for (int i = 0; i < colors.Length; i++)
        {
            if ((which >> i & 1) == 0) continue;
            int count = 0;
            for (int k = 0; k < colors.Length; k++) count += (which >> k & 1) != 0 && colors[k] == colors[i] ? 1 : 0;
            if (count > most) (best, most) = (colors[i], count);
        }

        return best;
    }

    /// <summary>Which dots of a picture shine: what a dot gets wrong goes on to its neighbours, so grays become patterns.</summary>
    private bool[] Lit(UiTheme theme)
    {
        var light = new double[Width * Height];
        double darkest = 1, lightest = 0;
        for (int i = 0; i < light.Length; i++)
        {
            if (_colors[i].Kind == ColorKind.None) continue;
            light[i] = Light(_colors[i]);
            (darkest, lightest) = (Math.Min(darkest, light[i]), Math.Max(lightest, light[i]));
        }

        double range = Math.Max(0.25, lightest - darkest);
        for (int i = 0; i < light.Length; i++)
        {
            light[i] = Math.Clamp((light[i] - darkest) / range, 0, 1);
            if (theme.IsLight) light[i] = 1 - light[i];
        }

        var lit = new bool[light.Length];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                if (_colors[i].Kind == ColorKind.None) continue;
                lit[i] = light[i] >= 0.5;
                double rest = light[i] - (lit[i] ? 1 : 0);
                if (x + 1 < Width) light[i + 1] += rest * 7 / 16;
                if (y + 1 >= Height) continue;
                if (x > 0) light[i + Width - 1] += rest * 3 / 16;
                light[i + Width] += rest * 5 / 16;
                if (x + 1 < Width) light[i + Width + 1] += rest / 16;
            }
        }

        return lit;
    }

    /// <summary>Uses only these colors. What a pixel gets wrong goes on to its neighbours, so mixed colors become patterns.</summary>
    public void Reduce(IReadOnlyList<UiColor> palette)
    {
        if (palette.Count == 0) return;
        (int R, int G, int B)[] colors = [.. palette.Select(c => { var (r, g, b) = c.ToRgb(); return ((int)r, (int)g, (int)b); })];
        var wrong = new (double R, double G, double B)[(Height + 1) * (Width + 2)];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x, at = y * (Width + 2) + x + 1;
                if (_colors[i].Kind == ColorKind.None) continue;
                var (r, g, b) = _colors[i].ToRgb();
                double red = Math.Clamp(r + wrong[at].R, 0, 255), green = Math.Clamp(g + wrong[at].G, 0, 255), blue = Math.Clamp(b + wrong[at].B, 0, 255);
                int best = 0;
                double least = double.MaxValue;
                for (int k = 0; k < colors.Length; k++)
                {
                    // Light counts, and the hue counts more than that: a gray instead of a color looks wrong at once.
                    double dr = red - colors[k].R, dg = green - colors[k].G, db = blue - colors[k].B;
                    double light = 0.3 * dr + 0.59 * dg + 0.11 * db;
                    double distance = light * light + 0.25 * ((dr - light) * (dr - light) + (db - light) * (db - light));
                    if (distance < least) (best, least) = (k, distance);
                }

                _colors[i] = palette[best];
                const double Keep = 0.85; // all of it would make far corners noisy
                (double R, double G, double B) rest = (Keep * (red - colors[best].R), Keep * (green - colors[best].G), Keep * (blue - colors[best].B));
                void Add(int place, double part) => wrong[place] = (wrong[place].R + rest.R * part, wrong[place].G + rest.G * part, wrong[place].B + rest.B * part);
                Add(at + 1, 7 / 16.0);
                Add(at + Width + 1, 3 / 16.0);
                Add(at + Width + 2, 5 / 16.0);
                if (at + Width + 3 < wrong.Length) Add(at + Width + 3, 1 / 16.0);
            }
        }
    }
}

/// <summary>
/// True while a component is drawn for an output without colors. Pixels that are only different in their color
/// would all look the same there.
/// </summary>
internal static class PlainText
{
    [ThreadStatic] private static bool _active;

    public static bool IsActive => _active;

    public static T Draw<T>(bool plain, Func<T> draw)
    {
        bool before = _active;
        _active = plain;
        try
        {
            return draw();
        }
        finally
        {
            _active = before;
        }
    }
}
