using System.Text;

namespace Consolette;

/// <summary>
/// A picture for terminals that know sixels. A sixel is six pixels below each other in one color, so a picture is drawn in
/// stripes of six rows and one color after another. It can have at most 256 colors; a photo gets the ones that fit it best.
/// </summary>
internal static class SixelPicture
{
    public static void Write(Stream to, byte[] pixels, int width, int height)
    {
        // A last stripe that is not full can cover the text below the picture in some terminals.
        if (height > 6) height -= height % 6;
        byte[] numbers = FewColors.Of(pixels.AsSpan(0, width * height * 4), width, out List<(byte R, byte G, byte B)> colors);
        Write(to, numbers, colors, width, height);
    }

    /// <summary>The same for a picture that has the number of a color for every pixel, see <see cref="FewColors"/>.</summary>
    public static void Write(Stream to, byte[] numbers, List<(byte R, byte G, byte B)> colors, int width, int height)
    {
        var text = new StringBuilder(width * height / 8 + 1000);
        // 0;1: pixels without a color stay as they are.
        text.Append("\eP0;1q\"1;1;").Append(width).Append(';').Append(height);
        var isUsed = new bool[FewColors.None + 1]; // a small part of a photo has only a few of them
        foreach (byte number in numbers) isUsed[number] = true;
        for (int i = 0; i < colors.Count; i++)
        {
            if (!isUsed[i]) continue;
            (byte r, byte g, byte b) = colors[i];
            text.Append('#').Append(i).Append(";2;").Append((r * 100 + 127) / 255).Append(';').Append((g * 100 + 127) / 255).Append(';').Append((b * 100 + 127) / 255);
        }

        var stripes = new byte[colors.Count][];
        var used = new List<int>();
        var last = new int[colors.Count]; // the stripe that used a color last, from 1
        for (int top = 0; top < height; top += 6)
        {
            used.Clear();
            for (int y = top; y < Math.Min(top + 6, height); y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int number = numbers[y * width + x];
                    if (number == FewColors.None) continue;
                    byte[] stripe = stripes[number] ??= new byte[width];
                    if (last[number] != top + 1)
                    {
                        last[number] = top + 1;
                        used.Add(number);
                        Array.Clear(stripe);
                    }

                    stripe[x] |= (byte)(1 << (y - top));
                }
            }

            for (int i = 0; i < used.Count; i++)
            {
                if (i > 0) text.Append('$'); // back to the left side of the same stripe
                text.Append('#').Append(used[i]);
                Append(text, stripes[used[i]]);
            }

            text.Append('-');
        }

        text.Append("\e\\");
        to.Write(Encoding.ASCII.GetBytes(text.ToString()));
    }

    /// <summary>One color of a stripe. The same sixel several times is written once with a number.</summary>
    private static void Append(StringBuilder text, byte[] stripe)
    {
        int end = stripe.Length;
        while (end > 0 && stripe[end - 1] == 0) end--;
        for (int x = 0; x < end;)
        {
            int from = x;
            while (x < end && stripe[x] == stripe[from]) x++;
            char sixel = (char)(63 + stripe[from]);
            if (x - from > 3) text.Append('!').Append(x - from).Append(sixel);
            else text.Append(sixel, x - from);
        }
    }
}
