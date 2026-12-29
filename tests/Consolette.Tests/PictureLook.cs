using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>
/// Measures how much a picture in the terminal looks like the original: the characters become pixels again, 8 × 16 for each one, and are
/// compared with the picture in the same size.
/// </summary>
internal static class PictureLook
{
    public const int Wide = 8, High = 16;

    /// <summary>A picture from a formula.</summary>
    public sealed record Sample(string Name, int Width, int Height, Func<int, int, (int R, int G, int B)> Pixel)
    {
        public Picture Picture() => Consolette.Picture.From(Width, Height, (x, y) => UiColor.Rgb((byte)Pixel(x, y).R, (byte)Pixel(x, y).G, (byte)Pixel(x, y).B));

        public override string ToString() => Name;
    }

    public static Sample Sky { get; } = new("sky", 480, 320, (x, y) => (40 + x * 60 / 480, 90 + y * 90 / 320, 200 - y * 60 / 320));

    public static Sample Rings { get; } = new("rings", 480, 320, (x, y) =>
    {
        int v = (int)(128 + 110 * Math.Sin(Math.Sqrt((x - 240) * (x - 240) + (y - 160) * (y - 160)) / 14));
        return (v, 255 - v, 120);
    });

    public static Sample Photo { get; } = new("photo", 480, 320, (x, y) =>
    {
        double n = Math.Sin(x * .05 + 3 * Math.Sin(y * .021)) + Math.Sin(y * .043 + 2 * Math.Sin(x * .017)) + .6 * Math.Sin((x + y) * .11);
        int v = (int)Math.Clamp(128 + n * 45, 0, 255);
        return (v, (v * 3 + x / 3) / 4, 255 - y / 2);
    });

    public static Sample Edges { get; } = new("edges", 480, 320, (x, y) => (x + y / 2) / 37 % 2 == 0 ? (230, 180, 60) : (20, 40, 110));

    public static Sample Words { get; } = new("words", 480, 320, (x, y) => (x / 6 + y / 11 * 7) % 5 < 2 && y % 22 < 15 ? (240, 240, 240) : (30, 30, 46));

    /// <summary>The picture itself with so many pixels, each one the average of the light in it.</summary>
    public static double[] Original(Sample sample, int columns, int rows)
    {
        (int width, int height) = (columns * Wide, rows * High);
        var all = new double[width * height * 3];
        for (int i = 0; i < width * height; i++)
        {
            double r = 0, g = 0, b = 0;
            for (int k = 0; k < 9; k++)
            {
                int x = (int)((i % width + (k % 3 + 0.5) / 3) * sample.Width / width), y = (int)((i / width + (k / 3 + 0.5) / 3) * sample.Height / height);
                var color = sample.Pixel(Math.Min(x, sample.Width - 1), Math.Min(y, sample.Height - 1));
                (r, g, b) = (r + Light(color.R), g + Light(color.G), b + Light(color.B));
            }

            (all[i * 3], all[i * 3 + 1], all[i * 3 + 2]) = (Number(r / 9), Number(g / 9), Number(b / 9));
        }

        return all;
    }

    public static double Light(double number) => number <= 10.31 ? number / 255 / 12.92 : Math.Pow((number / 255 + 0.055) / 1.055, 2.4);

    private static double Number(double light) => 255 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055);

    /// <summary>The characters for an output with these colors.</summary>
    public static ScreenBuffer Draw(UiComponent component, int columns, ColorMode colors = ColorMode.TrueColor) => PlainText.Draw(colors, () => component.Draw(columns));

    /// <summary>What a person sees. <paramref name="colors"/> are the ones of the terminal; what is empty is black.</summary>
    public static double[] Seen(ScreenBuffer buffer, ColorMode colors = ColorMode.TrueColor)
    {
        (int width, int height) = (buffer.Width * Wide, buffer.Height * High);
        var all = new double[width * height * 3];
        for (int i = 0; i < width * height; i++)
        {
            Cell cell = buffer.ReadCell(i % width / Wide, i / width / High);
            UiColor color = (IsInk(cell.Rune.Value, i % width % Wide, i / width % High) ? cell.Style.Foreground : cell.Style.Background).Adapt(colors);
            var (r, g, b) = color.Kind == ColorKind.None ? default : color.ToRgb();
            (all[i * 3], all[i * 3 + 1], all[i * 3 + 2]) = (r, g, b);
        }

        return all;
    }

    /// <summary>Whether a block sign covers this pixel of its 8 × 16.</summary>
    public static bool IsInk(int sign, int x, int y)
    {
        int quarter = 1 << (x / 4 + y / 8 * 2);
        return sign switch
        {
            0 or ' ' => false,
            '█' => true,
            '▀' => y < 8,
            '▐' => x >= 4,
            '▔' => y < 2,
            '▕' => x >= 7,
            >= '▁' and <= '▇' => y >= 16 - 2 * (sign - '▁' + 1),
            >= '▉' and <= '▏' => x < 8 - (sign - '▉' + 1),
            '▘' => (quarter & 1) != 0,
            '▝' => (quarter & 2) != 0,
            '▖' => (quarter & 4) != 0,
            '▗' => (quarter & 8) != 0,
            '▚' => (quarter & 9) != 0,
            '▞' => (quarter & 6) != 0,
            '▛' => quarter != 8,
            '▜' => quarter != 4,
            '▙' => quarter != 2,
            '▟' => quarter != 1,
            _ => throw new ArgumentException($"The sign {(char)sign} is not a block."),
        };
    }

    /// <summary>
    /// The average of the pixels around each one: what the eye makes of dots. 12 pixels to each side are three characters in a row, as seen
    /// from a usual distance. Fewer are a closer look.
    /// </summary>
    public static double[] Blur(double[] pixels, int width, int far = 12)
    {
        int height = pixels.Length / 3 / width;
        foreach ((int right, int down) in new[] { (1, 0), (0, 1) })
        {
            var soft = new double[pixels.Length];
            for (int i = 0; i < soft.Length; i++)
            {
                (int x, int y, double sum, int count) = (i / 3 % width, i / 3 / width, 0, 0);
                for (int k = -far; k <= far; k++)
                {
                    (int px, int py) = (x + k * right, y + k * down);
                    if (px < 0 || py < 0 || px >= width || py >= height) continue;
                    (sum, count) = (sum + pixels[(py * width + px) * 3 + i % 3], count + 1);
                }

                soft[i] = sum / count;
            }

            pixels = soft;
        }

        return pixels;
    }

    /// <summary>The average difference, from 0 to 255. Large ones count more (root of the mean square).</summary>
    public static double Error(double[] shown, double[] original)
    {
        Assert.Equal(original.Length, shown.Length);
        double sum = 0;
        for (int i = 0; i < shown.Length; i++) sum += (shown[i] - original[i]) * (shown[i] - original[i]);
        return Math.Sqrt(sum / shown.Length);
    }
}
