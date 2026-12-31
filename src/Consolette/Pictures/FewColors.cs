namespace Consolette;

/// <summary>
/// Chooses the colors for a terminal that can show only some of them at the same time. A drawing or a soft sky keeps every shade. A photo with too many gets the
/// ones that fit it best, and what is wrong in one pixel is made up for in the next ones. So a color that flows has no hard lines.
/// </summary>
internal sealed class FewColors
{
    /// <summary>The number of a pixel without a color. So there can be as many colors.</summary>
    public const byte None = byte.MaxValue;

    private const int Room = 1 << 16, MostCounted = Room / 2; // with five bits for red, green and blue there cannot be more

    private readonly int[] _places = new int[Room]; // where a color stands in the list, from 1. A color whose place is taken has the next free one
    private (int Color, int Amount)[] _counted = new (int, int)[1024]; // in every color green comes first, then red and blue
    private int _count, _mask = 0xFFFFFF; // when there are too many colors, similar ones are counted together, and the last bits are gone
    private int[] _colors = [];
    private readonly int[] _first = new int[256]; // where the chosen colors begin that have so much green

    /// <summary>Some of the counted colors. It helps so much to cut them in two behind a value of green, red or blue.</summary>
    private readonly record struct Box(int From, int To, double Worth, int Shift, int Last);

    private FewColors()
    {
    }

    /// <summary>The number of a color for every pixel. A pixel has four bytes: red, green, blue and how solid it is.</summary>
    public static byte[] Of(ReadOnlySpan<byte> pixels, int width, out List<(byte R, byte G, byte B)> colors)
    {
        var few = new FewColors();
        for (int at = 0; at < pixels.Length; at += 4)
        {
            if (pixels[at + 3] >= 128) few.Count(pixels[at + 1] << 16 | pixels[at] << 8 | pixels[at + 2], 1);
        }

        bool hasAll = few._count <= None;
        byte[] numbers = hasAll ? few.TakeAll(pixels) : few.Mix(pixels, width);
        colors = [];
        foreach (int color in few._colors) colors.Add(((byte)(color >> 8), (byte)(color >> 16), (byte)color));
        return numbers;
    }

    private void Count(int color, int amount)
    {
        while (true)
        {
            int own = color & _mask, place = PlaceOf(own);
            if (_places[place] is > 0 and var number)
            {
                _counted[number - 1].Amount += amount;
                return;
            }

            if (_count < MostCounted)
            {
                if (_count == _counted.Length) Array.Resize(ref _counted, _count * 2);
                _counted[_count++] = (own, amount);
                _places[place] = _count;
                return;
            }

            // There are too many colors, so from now on each one is a little less exact.
            _mask &= _mask << 1 & 0xFEFEFE;
            (int Color, int Amount)[] all = _counted[.._count];
            Array.Clear(_places);
            _count = 0;
            foreach ((int one, int many) in all) Count(one, many);
        }
    }

    private int PlaceOf(int color)
    {
        int place = (int)((uint)color * 2654435769 >> 16);
        while (_places[place] is > 0 and var number && _counted[number - 1].Color != color) place = (place + 1) % Room;
        return place;
    }

    /// <summary>There is room for every color.</summary>
    private byte[] TakeAll(ReadOnlySpan<byte> pixels)
    {
        _colors = new int[_count];
        for (int i = 0; i < _count; i++) _colors[i] = _counted[i].Color;
        var numbers = new byte[pixels.Length / 4];
        (int last, byte number) = (-1, None);
        for (int i = 0; i < numbers.Length; i++)
        {
            ReadOnlySpan<byte> pixel = pixels.Slice(i * 4, 4);
            int color = pixel[3] < 128 ? -1 : pixel[1] << 16 | pixel[0] << 8 | pixel[2];
            if (color != last) (last, number) = (color, color < 0 ? None : (byte)(_places[PlaceOf(color)] - 1));
            numbers[i] = number;
        }

        return numbers;
    }

    /// <summary>The box that is worth the most is cut in two again and again. Then each one becomes a color.</summary>
    private void Choose()
    {
        var order = new int[_count];
        for (int i = 0; i < _count; i++) order[i] = i;
        var boxes = new List<Box> { BoxOf(order, 0, _count) };
        while (boxes.Count < None)
        {
            int best = 0;
            for (int i = 1; i < boxes.Count; i++)
            {
                if (boxes[i].Worth > boxes[best].Worth) best = i;
            }

            Box box = boxes[best];
            int middle = box.From;
            for (int i = box.From; i < box.To; i++)
            {
                if ((_counted[order[i]].Color >> box.Shift & 0xFF) > box.Last) continue;
                (order[middle], order[i]) = (order[i], order[middle]);
                middle++;
            }

            boxes[best] = BoxOf(order, box.From, middle);
            boxes.Add(BoxOf(order, middle, box.To));
        }

        var numbers = new byte[_count];
        for (int i = 0; i < boxes.Count; i++)
        {
            foreach (int index in order.AsSpan(boxes[i].From, boxes[i].To - boxes[i].From)) numbers[index] = (byte)i;
        }

        _colors = new int[None];
        TakeMiddle(numbers);
        for (int i = 0; i < _count; i++) numbers[i] = Nearest(_counted[i].Color, numbers[Math.Max(i - 1, 0)]); // some are nearer to the color of another box
        TakeMiddle(numbers);
    }

    private Box BoxOf(int[] order, int from, int to)
    {
        var box = new Box(from, to, 0, 0, 0);
        Span<long> amounts = stackalloc long[256];
        for (int shift = 0; shift <= 16; shift += 8)
        {
            amounts.Clear();
            (long all, long sum) = (0, 0);
            foreach (int index in order.AsSpan(from, to - from))
            {
                (int color, int amount) = _counted[index];
                int value = color >> shift & 0xFF;
                amounts[value] += amount;
                (all, sum) = (all + amount, sum + (long)amount * value);
            }

            (long before, long less) = (0, 0);
            for (int value = 0; before + amounts[value] < all; value++)
            {
                if (amounts[value] == 0) continue;
                (before, less) = (before + amounts[value], less + amounts[value] * value);
                double apart = (double)(sum - less) / (all - before) - (double)less / before; // so far are the middles of both halves from each other
                if (apart * apart * before * (all - before) / all is var worth && worth > box.Worth) box = new Box(from, to, worth, shift, value);
            }
        }

        return box;
    }

    /// <summary>Every color becomes the middle of all that have its number. Then they get new numbers: the ones with a similar green stand together.</summary>
    private void TakeMiddle(byte[] numbers)
    {
        var sums = new long[_colors.Length * 4];
        for (int i = 0; i < _count; i++)
        {
            (int color, int amount) = _counted[i];
            int at = numbers[i] * 4;
            sums[at + 3] += amount;
            for (int part = 0; part < 3; part++) sums[at + part] += (long)amount * (color >> part * 8 & 0xFF);
        }

        for (int i = 0; i < _colors.Length; i++)
        {
            long all = sums[i * 4 + 3];
            if (all == 0) continue;
            _colors[i] = 0;
            for (int part = 0; part < 3; part++)
            {
                int middle = (int)((sums[i * 4 + part] + all / 2) / all), half = (~_mask >> part * 8 & 0xFF) / 2; // of the bits that are gone
                _colors[i] |= middle + half << part * 8;
            }
        }

        Array.Sort(_colors);
        for (int green = 0, at = 0; green < 256; green++)
        {
            while (at < _colors.Length && _colors[at] >> 16 < green) at++;
            _first[green] = at;
        }
    }

    /// <summary>
    /// The color that differs the least. It is looked for in both directions from the right green, until the green alone differs more. The better the guess, the
    /// sooner that is.
    /// </summary>
    private byte Nearest(int color, int guess)
    {
        (int best, int least) = (guess, Difference(color, _colors[guess]));
        for (int at = _first[color >> 16]; at < _colors.Length && IsNear(at); at++) Look(at);
        for (int at = _first[color >> 16] - 1; at >= 0 && IsNear(at); at--) Look(at);
        return (byte)best;

        bool IsNear(int at) => (_colors[at] >> 16) - (color >> 16) is var green && green * green < least;

        void Look(int at)
        {
            if (Difference(color, _colors[at]) is var wrong && wrong < least) (least, best) = (wrong, at);
        }
    }

    private static int Difference(int one, int other)
    {
        int green = (one >> 16) - (other >> 16), red = (one >> 8 & 0xFF) - (other >> 8 & 0xFF), blue = (one & 0xFF) - (other & 0xFF);
        return green * green + red * red + blue * blue;
    }

    /// <summary>
    /// Half of what is wrong in a pixel goes on to the next one and to the three below. All of it would hide the lines just as well, but then the picture looks
    /// rough and is much longer.
    /// </summary>
    private byte[] Mix(ReadOnlySpan<byte> pixels, int width)
    {
        Choose();
        var numbers = new byte[pixels.Length / 4];
        var known = new byte[1 << 18]; // the number for a color from 1. Ones that differ only in the last two bits have the same
        int[] wrong = new int[width * 3 + 6], below = new int[wrong.Length]; // for blue, red and green, in parts of 32, with a free place at both ends
        byte last = 0;
        for (int i = 0, x = 0; i < numbers.Length; i++, x++)
        {
            if (x == width)
            {
                (x, wrong, below) = (0, below, wrong);
                Array.Clear(below);
            }

            ReadOnlySpan<byte> pixel = pixels.Slice(i * 4, 4);
            numbers[i] = None;
            if (pixel[3] < 128) continue;
            Span<int> here = wrong.AsSpan(x * 3, 9), next = below.AsSpan(x * 3, 9);
            int blue = Right(pixel[2], here[3]), red = Right(pixel[0], here[4]), green = Right(pixel[1], here[5]);
            ref byte found = ref known[green >> 2 << 12 | red >> 2 << 6 | blue >> 2];
            if (found == 0) found = (byte)(Nearest((green << 16 | red << 8 | blue) & 0xFCFCFC | 0x020202, last) + 1);
            numbers[i] = last = (byte)(found - 1);
            int shown = _colors[last];
            (blue, red, green) = (blue - (shown & 0xFF), red - (shown >> 8 & 0xFF), green - (shown >> 16));
            (here[6], here[7], here[8]) = (here[6] + blue * 7, here[7] + red * 7, here[8] + green * 7);
            (next[0], next[1], next[2]) = (next[0] + blue * 3, next[1] + red * 3, next[2] + green * 3);
            (next[3], next[4], next[5]) = (next[3] + blue * 5, next[4] + red * 5, next[5] + green * 5);
            (next[6], next[7], next[8]) = (next[6] + blue, next[7] + red, next[8] + green);
        }

        return numbers;

        static int Right(int value, int more) => Math.Clamp(value + (more + 16 >> 5), 0, 255);
    }
}
