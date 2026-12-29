namespace Consolette;

/// <summary>
/// From the numbers of a color to its light and back. Pixels are mixed as light: the average of black and white in numbers would be too
/// dark, and thin lines would disappear.
/// </summary>
internal static class Gamma
{
    /// <summary>The light of every number, from 0 to 1.</summary>
    public static readonly double[] Light = [.. Enumerable.Range(0, 256).Select(v => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4))];

    // The way back is a table too: it is needed three times for every pixel.
    private static readonly byte[] Numbers = [.. Enumerable.Range(0, 4097).Select(i => Exact(i / 4096.0))];

    /// <summary>The number for this light.</summary>
    public static byte Number(double light) =>
        light < 0.02 ? Exact(light) : Numbers[(int)Math.Round(Math.Clamp(light, 0, 1) * 4096)]; // dark numbers are close together, so they are not rounded in the table

    private static byte Exact(double light) => (byte)Math.Round(255 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
}
