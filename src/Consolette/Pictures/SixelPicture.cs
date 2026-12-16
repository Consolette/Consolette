using System.Text;

namespace Consolette;

/// <summary>
/// A picture for terminals that know sixels. A sixel is six pixels below each other in one color, so a picture is drawn in
/// stripes of six rows and one color after another. It can have at most 256 colors; a photo gets the ones that fit it best.
/// </summary>
internal static class SixelPicture
{
    private const int MostColors = 255;

    public static void Write(Stream to, byte[] pixels, int width, int height)
    {
        // A last stripe that is not full can cover the text below the picture in some terminals.
        if (height > 6) height -= height % 6;
        byte[] numbers = Reduce(pixels, width * height, out List<(byte R, byte G, byte B)> colors);
        var text = new StringBuilder(width * height / 8 + 1000);
        // 0;1: pixels without a color stay as they are.
        text.Append("\eP0;1q\"1;1;").Append(width).Append(';').Append(height);
        for (int i = 0; i < colors.Count; i++)
        {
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
                    if (number == byte.MaxValue) continue;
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

    /// <summary>A part of all colors that becomes one color of the picture.</summary>
    private sealed class Box
    {
        public Box(List<int> bins, long count)
        {
            (Bins, Count) = (bins, count);
            (int length, Shift) = Side(bins);
            Weight = bins.Count < 2 ? 0 : Math.Sqrt(count) * length;
        }

        public List<int> Bins { get; }
        public long Count { get; }
        public int Shift { get; }

        /// <summary>How much it helps to cut this box.</summary>
        public double Weight { get; }
    }

    /// <summary>
    /// The number of a color for every pixel, 255 for an empty one. Similar colors are counted together. Then the box of
    /// colors with the most pixels is cut in two again and again, across its longest side.
    /// </summary>
    internal static byte[] Reduce(byte[] pixels, int count, out List<(byte R, byte G, byte B)> colors)
    {
        const int Bins = 1 << 15;
        var amount = new int[Bins];
        var sums = new long[Bins * 3];
        for (int i = 0; i < count; i++)
        {
            int at = i * 4;
            if (pixels[at + 3] < 128) continue;
            int bin = Bin(pixels, at);
            amount[bin]++;
            sums[bin * 3] += pixels[at];
            sums[bin * 3 + 1] += pixels[at + 1];
            sums[bin * 3 + 2] += pixels[at + 2];
        }

        var filled = new List<int>();
        long all = 0;
        for (int i = 0; i < Bins; i++)
        {
            if (amount[i] == 0) continue;
            filled.Add(i);
            all += amount[i];
        }

        colors = [];
        var boxes = new List<Box>();
        if (filled.Count > 0) boxes.Add(new Box(filled, all));
        while (boxes.Count < MostColors)
        {
            int best = -1;
            double most = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Weight > most) (best, most) = (i, boxes[i].Weight);
            }

            if (best < 0) break;
            Box box = boxes[best];
            int shift = box.Shift;
            box.Bins.Sort((a, b) => (a >> shift & 31) - (b >> shift & 31));
            long half = 0;
            int cut = 0;
            while (cut < box.Bins.Count - 1 && (cut == 0 || half < box.Count / 2)) half += amount[box.Bins[cut++]];
            boxes[best] = new Box(box.Bins[..cut], half);
            boxes.Add(new Box(box.Bins[cut..], box.Count - half));
        }

        var numbers = new byte[Bins];
        foreach (Box box in boxes)
        {
            long r = 0, g = 0, b = 0;
            foreach (int bin in box.Bins)
            {
                numbers[bin] = (byte)colors.Count;
                (r, g, b) = (r + sums[bin * 3], g + sums[bin * 3 + 1], b + sums[bin * 3 + 2]);
            }

            colors.Add(((byte)(r / box.Count), (byte)(g / box.Count), (byte)(b / box.Count)));
        }

        var result = new byte[count];
        for (int i = 0; i < count; i++) result[i] = pixels[i * 4 + 3] < 128 ? byte.MaxValue : numbers[Bin(pixels, i * 4)];
        return result;
    }

    private static int Bin(byte[] pixels, int at) => pixels[at] >> 3 << 10 | pixels[at + 1] >> 3 << 5 | pixels[at + 2] >> 3;

    /// <summary>The longest side of a box: red, green or blue.</summary>
    private static (int Length, int Shift) Side(List<int> bins)
    {
        (int Length, int Shift) longest = (0, 0);
        for (int shift = 0; shift <= 10; shift += 5)
        {
            (int least, int most) = (31, 0);
            foreach (int bin in bins) (least, most) = (Math.Min(least, bin >> shift & 31), Math.Max(most, bin >> shift & 31));
            if (most - least > longest.Length) longest = (most - least, shift);
        }

        return longest;
    }
}
