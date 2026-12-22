namespace Consolette;

/// <summary>Mixes colors in the OKLab color space, in which equal steps look equal.</summary>
internal static class OkLab
{
    public static UiColor Mix((byte R, byte G, byte B) from, (byte R, byte G, byte B) to, double amount)
    {
        var (l1, a1, b1) = Of(from);
        var (l2, a2, b2) = Of(to);
        double l = l1 + (l2 - l1) * amount, a = a1 + (a2 - a1) * amount, b = b1 + (b2 - b1) * amount;
        double x = Cube(l + 0.3963377774 * a + 0.2158037573 * b);
        double y = Cube(l - 0.1055613458 * a - 0.0638541728 * b);
        double z = Cube(l - 0.0894841775 * a - 1.2914855480 * b);
        return UiColor.Rgb(
            Byte(4.0767416621 * x - 3.3077115913 * y + 0.2309699292 * z),
            Byte(-1.2684380046 * x + 2.6097574011 * y - 0.3413193965 * z),
            Byte(-0.0041960863 * x - 0.7034186147 * y + 1.7076147010 * z));
    }

    /// <summary>How different two colors look. The hue counts more than the light, so a dark teal is near teal and not near navy.</summary>
    public static double Distance((byte R, byte G, byte B) one, (byte R, byte G, byte B) other)
    {
        var (l1, a1, b1) = Of(one);
        var (l2, a2, b2) = Of(other);
        return 0.3 * (l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2);
    }

    private static (double L, double A, double B) Of((byte R, byte G, byte B) color)
    {
        double r = Linear(color.R), g = Linear(color.G), b = Linear(color.B);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    private static double Cube(double v) => v * v * v;

    private static double Linear(byte value)
    {
        double v = value / 255.0;
        return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    private static byte Byte(double linear)
    {
        double v = linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
    }
}
